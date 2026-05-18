import casparser

with open(r'C:\Users\Darsh\Downloads\9973778170520261210225492354544140.pdf', 'rb') as f:
    data = casparser.read_cas_pdf(f, password='Darshan@123')

folio = data.folios[0]
scheme = folio.schemes[0]
txn = scheme.transactions[0]

print("txn.type        :", txn.type)
print("str(txn.type)   :", str(txn.type))
print("type(txn.type)  :", type(txn.type))
print("has .value      :", hasattr(txn.type, 'value'))
if hasattr(txn.type, 'value'):
    print("txn.type.value  :", txn.type.value)

# Check all purchase transactions count
PURCHASE_TYPES = {"PURCHASE", "PURCHASE_SIP"}
print("\n--- Testing filter on Bandhan ELSS ---")
total = 0
for t in scheme.transactions:
    raw = str(t.type)
    matched = raw in PURCHASE_TYPES or (hasattr(t.type, 'value') and t.type.value in PURCHASE_TYPES)
    if t.amount and float(t.amount) > 0:
        print(f"  date={t.date}  type={t.type}  str={raw}  matched={matched}  amount={t.amount}")
        total += 1
    if total >= 6:
        print("  ...")
        break
