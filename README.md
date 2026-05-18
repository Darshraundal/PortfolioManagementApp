# FolioTrack — Investment Portfolio Management

A full-stack SaaS application for tracking and analyzing investment portfolios, with support for mutual fund CAS import, AI-powered insights, and portfolio overlap analysis.

## Tech Stack

| Layer | Technology |
|---|---|
| Frontend | Angular 19, Angular Material, ng-apexcharts |
| Backend | ASP.NET Core 10, Entity Framework Core, MySQL 8 |
| CAS Parser | FastAPI (Python), casparser |
| Auth | JWT (HS256), BCrypt |
| Payments | Razorpay |
| AI | Google Gemini API |

## Features

- **Portfolio Tracking** — Add and manage stocks, mutual funds, and ETFs
- **CAS Import** — Upload mutual fund CAS PDFs to auto-import holdings
- **Dashboard** — Allocation charts and portfolio value trends
- **Overlap Analysis** — Detect stock overlap across mutual funds *(Pro)*
- **AI Insights** — Gemini-powered portfolio analysis and recommendations *(Pro)*
- **Subscriptions** — Free and Pro tiers via Razorpay payments

## Getting Started

### Prerequisites

- Node.js 18+
- .NET 10 SDK
- Python 3.12+
- MySQL 8

### Setup

1. **Clone the repo**
   ```bash
   git clone https://github.com/Darshraundal/PortfolioManagementApp.git
   cd PortfolioManagementApp
   ```

2. **Initialize the database**
   ```bash
   setup-mysql.bat
   ```

3. **Configure the backend** — edit `backend/PortfolioApp.API/appsettings.json`:
   ```json
   {
     "ConnectionStrings": { "DefaultConnection": "server=localhost;database=portfolio_db;user=root;password=root" },
     "Jwt": { "Secret": "your-secret", "Issuer": "PortfolioApp", "Audience": "PortfolioApp" },
     "Gemini": { "ApiKey": "your-gemini-key" },
     "Razorpay": { "KeyId": "...", "KeySecret": "...", "WebhookSecret": "..." },
     "CasParserService": { "BaseUrl": "http://localhost:8001" }
   }
   ```

4. **Install frontend dependencies**
   ```bash
   cd frontend && npm install
   ```

5. **Install Python dependencies**
   ```bash
   cd cas-parser-service && pip install -r requirements.txt
   ```

6. **Apply database migrations**
   ```bash
   cd backend/PortfolioApp.API && dotnet ef database update
   ```

### Run All Services

```bash
start-dev.bat
```

Or start individually:

```bash
# Frontend (port 4200)
cd frontend && npm start

# Backend (port 5031)
cd backend/PortfolioApp.API && dotnet run

# CAS Parser (port 8001)
cd cas-parser-service && python -m uvicorn main:app --host 0.0.0.0 --port 8001 --reload
```

## API Docs

Swagger UI available at `http://localhost:5031/swagger` when the backend is running.

## Project Structure

```
frontend/                  # Angular 19 SPA
backend/PortfolioApp.API/  # ASP.NET Core REST API
cas-parser-service/        # FastAPI PDF parsing microservice
```
