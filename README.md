# Sahyog: community resource sharing

**Sahyog** (Hindi for "cooperation") connects people and organisations who have essential items to spare (food, medicines, clothes, blankets, medical equipment) with people who need them, and records every hand-over so the process is transparent.

*If someone can use WhatsApp, they should be able to use Sahyog.*

## The problem
People who want to help often don't know who needs what, and people in need don't know where help is available. NGOs and hospitals have no simple shared place to list what they can give, and there is rarely a record of whether help actually reached the person.

## Features (Version 1)
- **Find Help**: anyone, without logging in, can browse items, search by name and category, and choose a place by exact PIN code or by state and district (one or the other). It starts with all locations; nobody's profile location is used as a filter.
- **Give Help**: list items with quantity; edit or close listings.
- **Requests**: ask for an item; the giver approves or rejects; the giver confirms "I have given it"; the receiver confirms "I have received it".
- **Fair quantities**: quantity is reserved on approval and returned if cancelled; no double-booking; one open request per item per person.
- **Privacy**: visitors see the item, its locality, district, state and PIN, but never a phone number or full address; the API leaves these out of its answers, so they never reach the browser. Logged-in members who can take part see the giver's phone (Call / WhatsApp) and, where the giver allows it, the pickup address. The requester's number is shared with the giver only after approval.
- **Login only to ask**: asking for an item needs a login (the API answers 401 otherwise). "Log in" and "Join Sahyog" on an item bring the person back to that item.
- **Verified organisations**: NGOs and hospitals are checked by an admin and get a badge.
- **Admin**: verify or reject organisations, block and unblock users, resolve "I did not receive it" disputes. Resetting a password, hiding a listing and cancelling a request are available in the API only (no screen yet).
- **Transparency**: full history of every request.
- **Sahyog Sehat**: one featured article from the Sahyog team (Homemade Recipes, Health Facts & News, Inspiring Stories or Wellness Tips), shown on its own page and as a small card in the corner. Admins write, edit and publish it.

## Current status (2026-12-10)
| Area | Status |
|---|---|
| All features above, frontend + backend | Done and tested: 87 backend tests and 82 frontend tests pass, production build succeeds (about 792 kB first download); see `docs/testing.md` |
| Admin password reset, hide listing, admin cancel, list of all requests | API and tests only, no screen |
| Docker: API image, frontend image (nginx), `docker-compose.yml`, `.env.example` | Done and tested locally on 2026-12-10; see `docs/deployment.md` |
| Public deployment / URL | Ready to launch from this laptop with a free Cloudflare Quick Tunnel (random `trycloudflare.com` address while the tunnel runs); not started yet. Steps in `docs/deployment.md` |
| Hindi, SMS OTP, maps, photos, self-service password reset | Not implemented (future) |

Known limitations and security points that need a decision: `docs/architecture.md` ("Known limitations and security points").

## Technology
| Part | Technology |
|---|---|
| Frontend | Angular 22, TypeScript, Bootstrap 5 |
| Backend | ASP.NET Core Web API, C#, .NET 10 |
| Database | SQL Server 2025 Express, Entity Framework Core 10 |
| Auth | ASP.NET Core Identity (password hashing) + JWT |
| Tests | xUnit (backend unit + integration), Vitest (frontend) |
| Deployment | Docker + Docker Compose (web = nginx, api, db = SQL Server 2025 Express), made public with a Cloudflare Quick Tunnel |

## Project structure
```
Sahyog_hackathon/
  backend/
    Sahyog.slnx              solution file
    Sahyog.Api/              the Web API (see docs/architecture.md)
    Sahyog.Api.Tests/        unit + integration tests
  frontend/                  Angular app (see docs/architecture.md)
  docs/                      requirements, architecture, database, API, testing, progress,
                             learning guide, demo guide
  docker-compose.yml         runs web + api + db together (see docs/deployment.md)
  .env.example               names of the Docker secrets, placeholder values only
  dotnet-tools.json          pins the EF Core command-line tool
  CLAUDE.md                  instructions for Claude Code
```

## Running locally

### Prerequisites
- .NET SDK 10
- SQL Server (Express is fine). The `Sahyog` database is created by step 2.
- Node.js + npm (for the frontend)

### 1. Configure secrets (once)
Secrets are kept in .NET user-secrets, outside the repository:
```
dotnet user-secrets set "Jwt:Key" "<any random text of 32+ characters>" --project backend/Sahyog.Api
dotnet user-secrets set "Seed:AdminPhone" "<10-digit mobile number for the admin>" --project backend/Sahyog.Api
dotnet user-secrets set "Seed:AdminPassword" "<choose a password>" --project backend/Sahyog.Api
```
The connection string for `.\SQLEXPRESS` with Windows Authentication (no password in it) is in `appsettings.Development.json`. Change it if your server is different. Never put real passwords or keys in `appsettings*.json`: they are committed to git.

### 2. Create the database and tables (EF Core migrations)
```
dotnet tool restore
dotnet tool run dotnet-ef database update --project backend/Sahyog.Api
```
`dotnet tool restore` installs the pinned `dotnet-ef` tool from `dotnet-tools.json`. `database update` creates the `Sahyog` database if needed and applies the migrations in `backend/Sahyog.Api/Infrastructure/Data/Migrations`. On an existing database, first review the SQL (see "Safe workflow" in `docs/database.md`).

### 3. Run the API
```
dotnet run --project backend/Sahyog.Api --launch-profile http
```
- API: http://localhost:5213
- Interactive API explorer: http://localhost:5213/scalar
- Health check: http://localhost:5213/api/ping

On first start the API adds states, districts, categories and the admin account.

### 4. Run the backend tests
```
dotnet test backend/Sahyog.slnx
```
The integration tests create and reset a separate `Sahyog_Tests` database; they refuse to reset any database whose name does not end in `_Tests`, so `Sahyog` is never touched.

### 5. Run the frontend
With the API running (step 3), in a second terminal:
```
cd frontend
npm install
npm start
```
Open http://localhost:4200. Calls to `/api` are forwarded to the API by `frontend/proxy.conf.json`.

Inside `frontend/`:
- Frontend tests: `npm test -- --watch=false` (Vitest; every API call is faked)
- Production build: `npm run build` (output in `frontend/dist/frontend`)

## Running with Docker
This runs the whole app (web, API, SQL Server) in containers, with its own empty database. It does not use or change the local `.\SQLEXPRESS` database. Details, architecture and test results: [docs/deployment.md](docs/deployment.md).

1. Start Docker Desktop.
2. Create the secrets file once: `copy .env.example .env`, then fill in every value (Compose refuses to start while any is empty).
3. Build and start: `docker compose up -d --build` (the first run downloads about 4 GB of images).
4. Open http://localhost:8080 and log in with `ADMIN_PHONE` / `ADMIN_PASSWORD` from `.env`.
5. Make it public: `docker compose --profile tunnel up -d`, then `docker compose logs tunnel` shows the `https://....trycloudflare.com` address. Make it private again: `docker compose stop tunnel`.
6. Optional demo data (accounts, listings, waiting organisations, problems): `node scripts/seed-demo-data.mjs`, see [docs/demo-data.md](docs/demo-data.md).
7. Stop with `docker compose --profile tunnel down` (data is kept in the `sahyog_sqldata` volume). `docker compose down -v` also deletes the Docker database.

## Database configuration
| Setting | Where | Example |
|---|---|---|
| `ConnectionStrings:Sahyog` | `appsettings.Development.json` locally, built by `docker-compose.yml` from `.env` in Docker | `Server=.\SQLEXPRESS;Database=Sahyog;Trusted_Connection=True;TrustServerCertificate=True` |
| `Jwt:Key` | user-secrets / `JWT_KEY` in `.env` | 32+ random characters |
| `Seed:AdminPhone`, `Seed:AdminPassword` | user-secrets / `ADMIN_PHONE`, `ADMIN_PASSWORD` in `.env` | first admin login |
| `Database:ApplyMigrationsOnStartup` | set to `true` by `docker-compose.yml` only (default `false`) | `true` |

`TrustServerCertificate=True` is needed for local SQL Server Express, which uses a self-signed certificate.

## Documentation
- [Learning guide](docs/learning-guide.md): how Sahyog works, file by file, with viva questions
- [Demo guide](docs/demo-guide.md): accounts, order and expected results for the evaluator demo (Lucknow)
- [Requirements and roles](docs/requirements.md)
- [Architecture](docs/architecture.md)
- [Database](docs/database.md)
- [API](docs/api.md)
- [Deployment (Docker)](docs/deployment.md)
- [Demo data for the Docker database](docs/demo-data.md)
- [Testing](docs/testing.md)
- [Progress](docs/progress.md)
