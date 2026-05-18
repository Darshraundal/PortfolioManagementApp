import io
import casparser
from fastapi import FastAPI, File, Form, UploadFile, HTTPException
from pydantic import BaseModel
from typing import Optional

app = FastAPI(title="CAS Parser Service")


class Transaction(BaseModel):
    date: str
    amount: float


class Folio(BaseModel):
    scheme_code: Optional[str] = None
    scheme_name: str
    isin: Optional[str] = None
    units: float
    nav: float
    value: float
    purchase_date: Optional[str] = None
    transactions: list[Transaction] = []


class ParseResult(BaseModel):
    pan_masked: Optional[str] = None
    investor_name: Optional[str] = None
    folios: list[Folio]


@app.post("/parse", response_model=ParseResult)
async def parse_cas(file: UploadFile = File(...), password: str = Form("")):
    if not file.filename or not file.filename.lower().endswith(".pdf"):
        raise HTTPException(status_code=400, detail="Only PDF files are supported.")

    content = await file.read()

    passwords_to_try: list[str] = []
    if password:
        passwords_to_try.append(password)
    for fallback in ("", " "):
        if fallback not in passwords_to_try:
            passwords_to_try.append(fallback)

    data = None
    for pwd in passwords_to_try:
        try:
            data = casparser.read_cas_pdf(io.BytesIO(content), password=pwd, output="dict")
            break
        except Exception:
            continue

    if data is None:
        raise HTTPException(
            status_code=422,
            detail="Could not parse the CAS PDF. Please check the password and try again. "
                   "The password is usually your PAN number or date of birth (DDMMYYYY)."
        )

    folios: list[Folio] = []

    for folio in (data.folios or []):
        for scheme in (folio.schemes or []):
            valuation = scheme.valuation
            transactions = scheme.transactions or []

            # Extract purchases (positive) and redemptions (negative) so net invested is correct
            PURCHASE_TYPES = {"PURCHASE", "PURCHASE_SIP"}
            REDEMPTION_TYPES = {"REDEMPTION", "REDEMPTION_SIP"}
            parsed_transactions: list[Transaction] = []
            for txn in transactions:
                try:
                    txn_type = (txn.type.value if hasattr(txn.type, "value") else str(txn.type)).upper()
                    amt = float(txn.amount) if txn.amount is not None else 0.0
                    if txn_type in PURCHASE_TYPES and amt > 0:
                        parsed_transactions.append(Transaction(date=str(txn.date), amount=amt))
                    elif txn_type in REDEMPTION_TYPES and amt > 0:
                        parsed_transactions.append(Transaction(date=str(txn.date), amount=-amt))
                except Exception:
                    pass

            purchase_date = parsed_transactions[0].date if parsed_transactions else None

            nav_val = float(valuation.nav) if valuation and valuation.nav is not None else 0.0
            value_val = float(valuation.value) if valuation and valuation.value is not None else 0.0

            folios.append(Folio(
                scheme_code=scheme.amfi,
                scheme_name=scheme.scheme or "Unknown Scheme",
                isin=scheme.isin,
                units=float(scheme.close or 0),
                nav=nav_val,
                value=value_val,
                purchase_date=purchase_date,
                transactions=parsed_transactions,
            ))

    investor = data.investor_info
    return ParseResult(
        pan_masked=None,
        investor_name=investor.name if investor else None,
        folios=folios,
    )


@app.get("/health")
def health():
    return {"status": "ok"}
