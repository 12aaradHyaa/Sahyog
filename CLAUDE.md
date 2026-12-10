# CLAUDE.md: instructions for Claude Code on Sahyog

Sahyog is a community resource sharing web app: members **give** items (Give Help), others **find** and **request** them (Find Help), the giver approves, hands over, and the receiver confirms. Admins verify organisations and handle problems.
Solo student hackathon project, **deadline 2026-12-09**, must be deployed with Docker. Docker Compose (web = nginx + Angular, api, db = SQL Server 2025 Express) is built and tested locally (2026-12-10). Public access: Cloudflare Quick Tunnel from the laptop (user's choice); the user decides when to start it.

## Read before changing things
- Requirements, roles, business rules: `docs/requirements.md`
- Architecture and folder layout: `docs/architecture.md`
- Tables and migrations: `docs/database.md`
- Endpoints: `docs/api.md`
- Tests and known issues: `docs/testing.md`
- What is done / next: `docs/progress.md`
- How the whole project works, for the user's viva: `docs/learning-guide.md`
- Evaluator demo (accounts, steps, local demo data): `docs/demo-guide.md`
- Docker demo dataset and its seed script: `docs/demo-data.md` (`scripts/seed-demo-data.mjs`, through the API only; credentials only in `.env` and the git-ignored `demo-accounts.local.md`)
- Docker setup, commands, hosting options: `docs/deployment.md`

## Stack (do not change without asking the user)
Angular + TypeScript + Bootstrap 5 · ASP.NET Core Web API (.NET 10, C#) · EF Core 10 · SQL Server (local: `.\SQLEXPRESS`, database `Sahyog`) · Docker + Docker Compose.

## Hard rules
- **Never drop, recreate or reset the local `Sahyog` database.** No destructive SQL or `ef database drop` without explicit user approval. Before applying a migration, generate the script (`dotnet tool run dotnet-ef migrations script --idempotent`) and check it for DROP/ALTER of existing data.
- Integration tests use a separate database whose name must end with `_Tests` (guarded in `SahyogApiFactory`).
- No paid services. No secrets in git (`.env`, user-secrets only).
- Do not choose or configure a hosting provider until the user gives deployment instructions.
- Ask the user only for: requirement changes, costs, data loss / irreversible actions, security-sensitive choices.

## Code style (the user must explain any file to judges)
- Simple, readable code; no unneeded patterns, libraries or abstractions; avoid clever LINQ and deep nesting.
- Short natural comments on workflows, DB operations, auth and business rules. No emojis anywhere.
- Business rules live in `Domain/` (e.g. `ResourceRequest` status changes); services in `Features/*` check *who* may act; controllers stay thin.
- Validate input on the server (DataAnnotations on request classes + business checks in services). Authorize on the server.
- User-facing messages: plain, friendly English.
- Interface text in the frontend goes through the translation file (Hindi later).

## Commands (run from the repo root, no `cd` needed)
- Build: `dotnet build backend/Sahyog.slnx`
- Test: `dotnet test backend/Sahyog.slnx` (needs `.\SQLEXPRESS`; creates `Sahyog_Tests`)
- Run API: `dotnet run --project backend/Sahyog.Api --launch-profile http`, then http://localhost:5213/scalar
- New migration: `dotnet tool run dotnet-ef migrations add <Name> --project backend/Sahyog.Api --output-dir Infrastructure/Data/Migrations`
- Docker (needs `.env`, see `.env.example`): `docker compose up -d --build`, then http://localhost:8080; public via Cloudflare Quick Tunnel only when the user asks: `docker compose --profile tunnel up -d` (address in `docker compose logs tunnel`), private again with `docker compose stop tunnel`; stop with `docker compose --profile tunnel down` (never `down -v` on a database with real data)
- Frontend (inside `frontend/`): `npm start` (dev server on http://localhost:4200, `/api` forwarded to the API), `npm test -- --watch=false`, `npm run build` (must stay under the 800 kB first-download budget)

## Definition of done for a feature
Builds, relevant tests pass, docs updated (`docs/progress.md` at least), ready for the user to commit (the user makes all commits and pushes). After each major feature tell the user which files changed, what they do, the key functions, and the logic a judge might ask about.
