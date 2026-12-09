# Sahyog: community resource sharing

**Sahyog** (Hindi for "cooperation") connects people and organisations who have essential items to spare (food, medicines, clothes, blankets, medical equipment) with people who need them, and records every hand-over so the process is transparent.

*If someone can use WhatsApp, they should be able to use Sahyog.*

## The problem
People who want to help often don't know who needs what, and people in need don't know where help is available. NGOs and hospitals have no simple shared place to list what they can give, and there is rarely a record of whether help actually reached the person.

## Features (Version 1)
- **Find Help**: search items by name, filter by state, district, PIN code and category.
- **Give Help**: list items with quantity; edit or close listings.
- **Requests**: ask for an item; the giver approves or rejects; the giver confirms "I have given it"; the receiver confirms "I have received it".
- **Fair quantities**: quantity is reserved on approval and returned if cancelled; no double-booking; one open request per item per person.
- **Privacy**: phone numbers only for logged-in members; the requester's number is shared with the giver only after approval.
- **Verified organisations**: NGOs and hospitals are checked by an admin and get a badge.
- **Admin**: verify organisations, block users, reset passwords, hide listings, resolve "I did not receive it" disputes.
- **Transparency**: full history of every request.
- **Sahyog Sehat**: one featured article from the Sahyog team (Homemade Recipes, Health Facts & News, Inspiring Stories or Wellness Tips), shown on its own page and as a small card in the corner. Admins write, edit and publish it.

## Technology
| Part | Technology |
|---|---|
| Frontend | Angular 22, TypeScript, Bootstrap 5 *(in progress)* |
| Backend | ASP.NET Core Web API, C#, .NET 10 |
| Database | SQL Server 2025 Express, Entity Framework Core 10 |
| Auth | ASP.NET Core Identity (password hashing) + JWT |
| Deployment | Docker, Docker Compose |

## Project structure
```
Sahyog_hackathon/
  backend/
    Sahyog.slnx              solution file
    Sahyog.Api/              the Web API (see docs/architecture.md)
    Sahyog.Api.Tests/        unit + integration tests
  frontend/                  Angular app (see docs/architecture.md)
  docs/                      requirements, architecture, database, API, testing, progress
  dotnet-tools.json          pins the EF Core command-line tool
  CLAUDE.md                  instructions for Claude Code
```

## Running locally

### Prerequisites
- .NET SDK 10
- SQL Server (Express is fine) with a database named `Sahyog`
- Node.js + npm (for the frontend)

### 1. Configure secrets (once)
Secrets are kept in .NET user-secrets, outside the repository:
```
dotnet user-secrets set "Jwt:Key" "<any random text of 32+ characters>" --project backend/Sahyog.Api
dotnet user-secrets set "Seed:AdminPhone" "9000000001" --project backend/Sahyog.Api
dotnet user-secrets set "Seed:AdminPassword" "<choose a password>" --project backend/Sahyog.Api
```
The connection string for `.\SQLEXPRESS` with Windows Authentication is in `appsettings.Development.json`. Change it if your server is different.

### 2. Create the tables
```
dotnet tool restore
dotnet tool run dotnet-ef database update --project backend/Sahyog.Api
```

### 3. Run the API
```
dotnet run --project backend/Sahyog.Api --launch-profile http
```
- API: http://localhost:5213
- Interactive API explorer: http://localhost:5213/scalar
- Health check: http://localhost:5213/api/ping

On first start the API adds states, districts, categories and the admin account.

### 4. Run the tests
```
dotnet test backend/Sahyog.slnx
```
(creates a separate `Sahyog_Tests` database)

### 5. Run the frontend
With the API running (step 3), in a second terminal:
```
cd frontend
npm install
npm start
```
Open http://localhost:4200. Calls to `/api` are forwarded to the API by `frontend/proxy.conf.json`.

Frontend tests: `npm test -- --watch=false` (inside `frontend/`).

## Database configuration
| Setting | Where | Example |
|---|---|---|
| `ConnectionStrings:Sahyog` | `appsettings.Development.json` locally, env var `ConnectionStrings__Sahyog` in Docker | `Server=.\SQLEXPRESS;Database=Sahyog;Trusted_Connection=True;TrustServerCertificate=True` |
| `Jwt:Key` | user-secrets / env `Jwt__Key` | 32+ random characters |
| `Seed:AdminPhone`, `Seed:AdminPassword` | user-secrets / env | first admin login |
| `Database:ApplyMigrationsOnStartup` | env (Docker only) | `true` |

`TrustServerCertificate=True` is needed for local SQL Server Express, which uses a self-signed certificate.

## Documentation
- [Requirements and roles](docs/requirements.md)
- [Architecture](docs/architecture.md)
- [Database](docs/database.md)
- [API](docs/api.md)
- [Testing](docs/testing.md)
- [Progress](docs/progress.md)
