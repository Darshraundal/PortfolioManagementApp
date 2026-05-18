# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

FolioTrack is a full-stack investment portfolio management SaaS with three services:

- **frontend/** — Angular 19 SPA (port 4200)
- **backend/PortfolioApp.API/** — ASP.NET Core 10 REST API (port 5031)
- **cas-parser-service/** — FastAPI microservice for mutual fund CAS PDF parsing (port 8001)

## Development Commands

### Start All Services
```bat
start-dev.bat
```
Run `setup-mysql.bat` once before first launch to initialize the database.

### Frontend (Angular)
```bash
cd frontend
npm start          # ng serve — hot reload on port 4200
npm run build      # production build
npm test           # Karma/Jasmine unit tests (runs all spec files)
```
There is no ESLint config; TypeScript strict mode (`tsconfig.json`) is the primary static check.

### Backend (.NET)
```bash
cd backend/PortfolioApp.API
dotnet run                          # starts API on port 5031
dotnet ef migrations add <Name>     # create a new EF Core migration
dotnet ef database update           # apply pending migrations
```
There is no backend test project. Swagger UI is available at `http://localhost:5031/swagger`.

### CAS Parser (Python/FastAPI)
```bash
cd cas-parser-service
python -m uvicorn main:app --host 0.0.0.0 --port 8001 --reload
```
Or via Docker:
```bash
docker build -t cas-parser . && docker run -p 8001:8001 cas-parser
```

## Architecture

### Frontend — Feature-based Angular Modules

Uses NgModules (not standalone components). All 7 feature modules are lazy-loaded via `app-routing.module.ts`. The `ShellComponent` wraps authenticated routes.

```
src/app/
  core/          # Guards, JWT interceptor, models, services
  features/      # auth, dashboard, portfolio, ai-insights, overlap-analysis, calculators, subscription
  layout/        # ShellComponent, sidebar navigation
  shared/        # Reusable components (page-header, stat-card, empty-state) and pipes
```

- **Auth flow**: `auth.interceptor.ts` automatically attaches JWT to all outbound HTTP requests.
- **Route gating**: `AuthGuard` protects authenticated routes; `ProPlanGuard` blocks Pro-only routes (overlap analysis, AI insights) for free-tier users.
- **Charts**: `ng-apexcharts` for allocation and trend charts in the dashboard.
- **Currency pipe**: `indian-currency.pipe.ts` in `shared/pipes/` formats values in INR (lakhs/crores notation).

### Backend — Layered .NET API

```
Controllers/    # Auth, Investment, Dashboard, MfScheme, Overlap, AiInsight, Subscription, Webhook (Razorpay)
Services/       # 12 services — one per domain concern
Models/
  Entities/     # User, Investment, MutualFundScheme, FundHolding, AiUsageLog, Subscription, PaymentTransaction
  DTOs/         # Organized by feature (Auth/, Dashboard/, Investment/, etc.)
Data/
  AppDbContext.cs
Helpers/        # JwtHelper (HS256), PasswordHelper (BCrypt)
Middleware/     # ExceptionMiddleware — global error handler
Migrations/     # EF Core migration files
```

`Program.cs` wires DI, JWT auth, CORS (localhost:4200 only — must update for production), Swagger, and EF Core with MySQL.

**Service notes:**
- `FundHoldingsService` is registered as a singleton (fund data cached in memory).
- `OverlapService` performs compute-heavy set-intersection logic across fund holdings.
- `AiInsightService` + `GeminiService` call Google Gemini; monthly usage is tracked per user in `AiUsageLog` (unique index on `UserId + YearMonth`) and rate-limited by subscription tier.

### CAS Parser Microservice

Single `main.py` FastAPI app with two endpoints: `POST /parse` (upload PDF, returns parsed holdings) and `GET /health`.

Handles PDF password variants (user-supplied, empty string, space). Returns PAN, investor name, and per-fund data including units, NAV, value, and full transaction history with purchases as positive and redemptions as negative amounts.

### Data Flow for Key Features

- **CAS Import (dual path)**: Frontend uploads PDF → .NET backend chooses either `CasPdfParser` (PdfPig library, in-process) or `CasParserClient` (HTTP call to FastAPI microservice) → parsed holdings written to `FundHolding` table.
- **Dashboard**: `DashboardService` aggregates `Investment` rows and fetches live NAV via `MfApiService`.
- **Overlap Analysis**: `OverlapService` loads `FundHolding` records and computes fund intersection percentages.
- **AI Insights**: `AiInsightService` checks `AiUsageLog` against the user's subscription tier before calling Gemini.
- **Subscriptions/Payments**: `RazorpayService` verifies webhook signatures; `SubscriptionService` upgrades user tier; `ProPlanGuard` enforces access on the frontend.

## Database

MySQL 8, database name `portfolio_db`. Default local credentials: `root / root`.

Connection string lives in `backend/PortfolioApp.API/appsettings.json`; use `appsettings.Development.json` for local overrides. Run migrations after any entity change:

```bash
dotnet ef migrations add <DescriptiveName>
dotnet ef database update
```

Key schema notes:
- `User.Email` and `MutualFundScheme.SchemeCode` have unique indices.
- `AiUsageLog` has a composite unique index on `(UserId, YearMonth)` for monthly rate limiting.
- `Investment` has a `WithdrawalDate` column (added in the second migration) for tracking exits.

## External Services

| Service | Purpose | Config location |
|---|---|---|
| Google Gemini API | AI portfolio insights | `appsettings.json` → `Gemini:ApiKey` |
| Razorpay | Payments & webhooks | `appsettings.json` → `Razorpay` section |
| Mutual Fund Data API | Scheme metadata & live NAV | Called from `MfApiService` |
| CAS Parser | PDF parsing (when using microservice path) | `appsettings.json` → `CasParserService:BaseUrl` |
