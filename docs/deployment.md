# Deployment (Docker + Cloudflare Quick Tunnel)

Sahyog runs as containers started together by Docker Compose on this laptop. For the demonstration it is made public with a **Cloudflare Quick Tunnel** (the user's choice, 2026-12-10: free, no account, no domain). This page explains the setup, the commands, the secrets, the security review, how it was tested and how to launch it.

## The containers

```
 internet                                   this laptop (Docker)
 visitor --https--> Cloudflare  <==== outgoing connection ====  tunnel (cloudflared, optional)
                                                                    |  http://web:8081
 browser on this laptop --http://localhost:8080-----------------> web  (nginx)
                                                                    |  /api/...  http://api:8080
                                                                    v
                                                                   api  (ASP.NET Core, NOT published)
                                                                    |  Server=db,1433
                                                                    v
                                                                   db   (SQL Server 2025 Express, NOT published)
                                                                    |
                                                              volume "sqldata" (database files; survives restarts)
```

| Service | Image | Built from | What it does |
|---|---|---|---|
| `web` | `nginx-unprivileged` (Alpine) | `frontend/Dockerfile`, `frontend/nginx.conf` | Stage 1 builds the Angular app with Node (`npm ci`, `npm run build`). Stage 2 copies the finished files into nginx. nginx serves them, sends `index.html` for app pages (so refreshing `/find/12` works) and forwards every `/api/...` call to `http://api:8080`. Listens on 8080 (local visitors) and 8081 (tunnel only). |
| `api` | `dotnet/aspnet:10.0` (runtime 10.0.16) | `backend/Sahyog.Api/Dockerfile` | Stage 1 builds the API with the .NET SDK. Stage 2 runs it with the smaller runtime image, as a non-root user, on port 8080. |
| `db` | `mssql/server:2025-latest` (Express edition) | official Microsoft image | SQL Server. Its data folder `/var/opt/mssql` is the named volume `sqldata` (Docker calls it `sahyog_sqldata`). |
| `tunnel` (optional) | `cloudflare/cloudflared:2026.12.0` | official Cloudflare image | Opens an outgoing connection to Cloudflare and gets a random public `https://<words>.trycloudflare.com` address. Visitors' requests come back through that connection to `web` on port 8081. Starts only with `--profile tunnel` and never restarts by itself. |

**How they talk to each other.** Compose puts the containers on one private network. Inside it, each container's service name works as a host name: nginx calls `http://api:8080`, the API connects to `Server=db,1433`, the tunnel calls `http://web:8081`. Only `web` port 8080 is published, and only on `127.0.0.1` (this laptop; not other devices on the Wi-Fi). The API and the database cannot be reached from outside Docker at all.

**Why the tunnel is safe for the laptop.** `cloudflared` makes an *outgoing* connection to Cloudflare; no port is opened on the router or the Windows firewall. Cloudflare provides HTTPS. Visitors can only reach what nginx serves (the app and `/api`).

**Why one address for app and API.** The Angular app always calls relative addresses (`/api/...`). In development `ng serve` forwards them to `localhost:5213` (`proxy.conf.json`); in Docker nginx forwards them to the `api` container. So the frontend needs no environment files, and no CORS rules are needed.

**Start-up order.** `db` has a health check (it runs `SELECT 1` with `sqlcmd`). `api` waits until `db` is healthy, then applies the EF Core migrations to the empty database (`Database__ApplyMigrationsOnStartup=true`) and seeds states, districts, categories, roles and the first admin. `web` starts after `api`, `tunnel` after `web`.

## The visitor's IP address and the login limit

Register and login allow 100 calls per minute **per visitor IP** (slows down password guessing). Every call reaches the API from nginx, so the API must be told who the real visitor is, in a way nobody can fake.

1. **Cloudflare** writes the visitor's real IP into the `CF-Connecting-IP` header. It always replaces any value the visitor sent, so it cannot be faked through the tunnel.
2. **nginx** (`frontend/nginx.conf`) writes `X-Forwarded-For` for the API and throws away whatever the caller sent:
   - on port **8081** (only the tunnel container can reach it) it uses `CF-Connecting-IP`;
   - on port **8080** (this laptop) it uses the address that connected, and ignores `CF-Connecting-IP` (there it could be faked).
3. **The API** (`Program.cs`, `ForwardedHeadersOptions`) believes `X-Forwarded-For` only when the call comes from a private network address (Docker's network, where nginx is, or this computer). From any other address the header is ignored. Only the last value is used (the one nginx wrote).

Tested: see "Test results", items 13-15.

## Files

| File | Purpose |
|---|---|
| `docker-compose.yml` (repo root) | Defines the services, the private network, the published port (127.0.0.1 only), the volume, health check, restart policies and the optional tunnel. Reads secrets from `.env` and stops with a clear message if one is missing. |
| `.env.example` (repo root) | Names of the settings, with **empty** values on purpose, plus the rules for each. Copy to `.env` and fill in. `.env` is in `.gitignore`. |
| `backend/Sahyog.Api/Dockerfile` | API image (multi-stage). |
| `backend/Sahyog.Api/.dockerignore` | Keeps `bin/`, `obj/`, `launchSettings.json` and `appsettings.Development.json` out of the image. |
| `frontend/Dockerfile` | Web image (multi-stage: Node build, nginx serve). |
| `frontend/nginx.conf` | nginx settings: static files, `/api` forwarding with the visitor IP rules above, app-page fallback, caching, gzip, safety headers, 1 MB body limit. |
| `frontend/.dockerignore` | Keeps `node_modules/`, `dist/`, `.angular/` out of the build context. |

## Settings and secrets

All secrets are environment variables taken from `.env`. Nothing secret is in git or inside an image.

| `.env` name | Becomes (in the API) | Rules |
|---|---|---|
| `SQL_SA_PASSWORD` | SQL Server `sa` password, and part of `ConnectionStrings__Sahyog` | 8+ characters, 3 of: upper case, lower case, digits, symbols (otherwise SQL Server does not start). Avoid `;` `'` `"` `$` and spaces. |
| `JWT_KEY` | `Jwt__Key` | 32+ random characters (otherwise the API refuses to start). Changing it logs everyone out. |
| `ADMIN_PHONE`, `ADMIN_PASSWORD` | `Seed__AdminPhone`, `Seed__AdminPassword` | First admin, created on the **first** start only. Changing them later does not change the existing admin; change the password in the app (Profile). |
| `SQL_DATABASE` (optional) | database name in the connection string | Default `Sahyog`. |
| `WEB_PORT` (optional) | port of `web` on this laptop | Default `8080`. |

A double underscore in an environment variable name means `:` in .NET settings, so `Jwt__Key` overrides `Jwt:Key` from `appsettings.json`.

The connection string uses SQL authentication (`User Id=sa`), because a Linux container cannot use Windows login (`Trusted_Connection`). `TrustServerCertificate=True` is needed because SQL Server in the container uses a self-signed certificate. The traffic never leaves the private Compose network.

**The `.env` on this laptop** was created on 2026-12-10 with long random values (SQL password, JWT key, admin password) and `ADMIN_PHONE=9000000000`. Open `.env` to see the admin password. The demo database (`sahyog_sqldata`) was started once with it, so that admin account now exists.

**What happens when a value is missing.** `docker compose` stops before starting anything and names each missing value, for example:
```
required variable JWT_KEY is missing a value: Set JWT_KEY in .env
```
This is the intended safety check, not a fault. Because `.env.example` has empty values, copying it without filling it in also stops with these messages, so Sahyog can never run with example passwords.

## Commands

Run from the repo root (the folder with `docker-compose.yml`). Docker Desktop must be running. If a terminal says `docker` is not recognised, open a new terminal (Docker was installed after it was opened).

| Task | Command |
|---|---|
| First time only: create the secrets file | `copy .env.example .env`, then fill in every value (already done on this laptop) |
| Build and start (private, this laptop only) | `docker compose up -d --build` |
| Open the app | http://localhost:8080 (health check: http://localhost:8080/api/ping) |
| See what is running | `docker compose ps` |
| Follow the API log | `docker compose logs -f api` |
| **Make it public** (start the tunnel) | `docker compose --profile tunnel up -d` |
| Show the public address | `docker compose logs tunnel` (look for `https://....trycloudflare.com`) |
| **Make it private again** (stop the tunnel only) | `docker compose stop tunnel` |
| Stop everything (keeps the data) | `docker compose --profile tunnel down` |
| Rebuild after code changes | `docker compose up -d --build` |
| **Delete the Docker database** (asks nothing, cannot be undone) | `docker compose down -v` |

The Docker database is separate from the local `.\SQLEXPRESS` `Sahyog` database. Nothing in the Docker setup reads or changes the local database, and the existing local workflow (`dotnet run` + `npm start`) is unchanged.

## Launching Sahyog publicly (Cloudflare Quick Tunnel)

Before the demonstration:
1. Start Docker Desktop and wait until it says it is running.
2. In a terminal in the repo folder: `docker compose up -d --build`
3. Check it locally: open http://localhost:8080 and http://localhost:8080/api/ping (should show `"database":"ok"`).
4. Demo data: a fresh Docker installation starts with an empty database (only the admin account and the categories). To create the demo data, run `node scripts/seed-demo-data.mjs` once the stack is running (safe to run again: it never creates duplicates). It adds the demo accounts, 13 listings, 3 waiting organisations, 4 problems and a Sehat article; see `demo-data.md`. Log in as admin (`ADMIN_PHONE` / `ADMIN_PASSWORD` from `.env`) and, first time only, set the admin's real location on Profile (the seeder uses a placeholder).
5. Go public: `docker compose --profile tunnel up -d`
6. Get the address: `docker compose logs tunnel`. It prints a box with `https://<random-words>.trycloudflare.com`. It can take 10-30 seconds to appear and to start working.
7. Open that address on a phone using mobile data (not the laptop's Wi-Fi) to check it really is public. Share it with the evaluators.

After the demonstration:
- `docker compose stop tunnel`: the public address stops working at once; Sahyog keeps running on http://localhost:8080.
- `docker compose --profile tunnel down`: stops everything; the data stays in `sahyog_sqldata`.

Good to know:
- A new random address is created every time the tunnel starts. Share the new one each time.
- The site is public only while the laptop is on, awake, online and the tunnel runs. Set Windows not to sleep during the demo.
- Quick Tunnels have no uptime guarantee and allow up to 200 requests at the same time; plenty for a demonstration, not meant for long-term production.
- After a reboot the tunnel does not start by itself (on purpose); `web`, `api` and `db` do start again when Docker Desktop starts.

## Migrations in Docker

On start the API runs `Database.MigrateAsync()`, which applies only migrations the database has not had yet. On a new, empty database this creates every table. Both existing migrations (`InitialCreate`, `AddSehatArticles`) only create tables and indexes.

Before a **future** migration is deployed to a database that already holds real data, generate and read its SQL script first, the same as locally (see "Safe workflow for a new migration" in `database.md`). Automatic migration on start-up does not replace that review.

## Security review (2026-12-10)

| Area | Status | Details |
|---|---|---|
| JWT secret | Pass | Only from `.env` (`JWT_KEY`, 64 random characters on this laptop). The API refuses to start with fewer than 32. Tokens checked for signature, issuer, audience and expiry (7 days). |
| SQL Server credentials | Pass, with a note | Only from `.env`, random 28 characters. The database port is not published, so the password is only usable inside Docker. Note: the API uses the `sa` account; a login with fewer rights would be stricter but is not needed while SQL Server is only reachable inside Docker. |
| Admin credentials | Pass | Only from `.env` (random 20-character password on this laptop); never logged. Admin pages and endpoints require the Admin role on the server. |
| Container ports and network | Pass | Only `web` 8080 is published, on `127.0.0.1`; not reachable from the Wi-Fi address. `api`, `db` and nginx's 8081 have no host port. Containers run as non-root users. |
| Database persistence | Pass | Named volume `sahyog_sqldata`; survives `down`/`up` and reboots. Only `docker compose down -v` deletes it. |
| Error responses | Pass | Unexpected errors return "Something went wrong on our side." with no details; stack traces and the Scalar API explorer are off in Production. Malformed JSON returns ASP.NET's standard validation message (position of the error, no server details). |
| nginx | Pass | Version hidden, `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, 1 MB body limit (413 above), `X-Forwarded-For` always rewritten. |
| Login rate limit behind the tunnel | Pass | See "The visitor's IP address" above and tests 13-15. |
| Packages | Pass | No known vulnerable NuGet or npm packages (see below). |
| Secrets in git / images | Pass | `.env` is git-ignored; images contain no settings files with secrets and no secret environment variables. |

### Package vulnerabilities fixed (2026-12-10)

| Advisory | Severity | Affected package (version in use) | Fix |
|---|---|---|---|
| [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) / CVE-2026-128145: crafted JSON or CBOR input can use excessive CPU (denial of service, no login needed) | High (7.5) | `Microsoft.Bcl.Cryptography` 10.0.2, brought in by the JWT libraries (`Microsoft.IdentityModel.Tokens` 8.19.2; even its newest version still asks for 10.0.2) | Direct reference to `Microsoft.Bcl.Cryptography` 10.0.16 in `Sahyog.Api.csproj`, with a comment saying when it can be removed |
| [GHSA-47j5-f64q-w7xc](https://github.com/advisories/GHSA-47j5-f64q-w7xc) / CVE-2026-136581: Identity passkey processing can use excessive resources (denial of service, needs a login; Sahyog does not use passkeys) | Moderate (6.5) | `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15 (and `Microsoft.Extensions.Identity.Core` 10.0.15 through it) | Updated to 10.0.16 |

The other Microsoft 10.0.15 packages (JwtBearer, OpenApi, EF Core SqlServer and Design, Mvc.Testing in the tests) were moved to 10.0.16 too, so all use the same patch level. Still .NET 10; no major version change. `dotnet list package --vulnerable --include-transitive` now reports none, and `npm audit` reports 0 vulnerabilities.

Both advisories also affect the .NET runtime itself before 10.0.16. The Docker image already uses runtime 10.0.16. This laptop's own .NET runtime (used by `dotnet run`, not by Docker) is 10.0.15; installing the latest .NET 10 update from Microsoft is recommended but does not affect the public demo.

## Test results

### Round 2 (2026-12-10, deployment-readiness review, after the package and tunnel changes)

Tested in a separate Compose project (`docker compose -p sahyog-test`, own volume, database `Sahyog_DockerTest`, throwaway secrets kept outside the repo, removed afterwards). The local `Sahyog` database and its backups were not touched. The Cloudflare tunnel was **not** started.

| # | Check | Result |
|---|---|---|
| 1 | Backend tests (`dotnet test`, separate `Sahyog_Tests` database) | Pass, 87 / 87 |
| 2 | Frontend tests (`npm test`) | Pass, 82 / 82 |
| 3 | Frontend production build | Pass, 792.86 kB first download (budget 800 kB) |
| 4 | Vulnerable packages (NuGet, including indirect ones; npm) | Pass, none |
| 5 | Both images rebuild; no package warnings in the build | Pass |
| 6 | All containers start; `db` healthy before `api`; migrations and seeding on the empty database | Pass |
| 7 | End-to-end API script through nginx (register, login, Give Help, Find Help with privacy rules, full request life cycle, admin actions, Sehat) | Pass, 39 / 39 |
| 8 | Missing secrets: `docker compose config` with the empty `.env.example` | Pass: stops with one clear message per missing value (expected negative test) |
| 9 | Tunnel profile: `tunnel` exists only with `--profile tunnel`; cloudflared image downloaded; tunnel not started | Pass |
| 10 | Error responses: malformed JSON 400, unknown API path 404, bad token 401, body over 1 MB 413; no stack traces or server versions | Pass |
| 11 | Web port bound to 127.0.0.1: works on localhost, not reachable from the Wi-Fi address | Pass |
| 12 | Demo stack (`sahyog`, real `.env`): admin logs in and is admin; 36 states/UTs, 10 categories; 1 user, 0 listings, no Sehat article (new database) | Pass |
| 13 | Tunnel path (port 8081), one visitor (`CF-Connecting-IP` fixed) with a different fake `X-Forwarded-For` on each of 105 wrong logins | Pass: 100 x 400, then 429 |
| 14 | Tunnel path, a second visitor right after | Pass: 400 (not blocked), so the API sees real visitor IPs, not nginx's |
| 15 | Local path (port 8080), a different fake `CF-Connecting-IP` on each of 105 wrong logins | Pass: 100 x 400, then 429 (header ignored there) |

**Not tested** (needs the tunnel, which was not to be started yet): a request travelling through Cloudflare itself. The parts on this laptop were tested by sending the same headers the tunnel sends. After launching, a quick check from a phone on mobile data confirms the last step.

### Round 1 (2026-12-10, first Docker run)

| # | Check | Result |
|---|---|---|
| 1 | Both images build (`api` 467 MB, `web` 83 MB) | Pass. The first build downloads the .NET SDK, Node, nginx and SQL Server images (about 4 GB in total) and took about 30 minutes on this connection; later builds reuse them. |
| 2 | Database connectivity, migrations applied once, seeding (36 states/UTs, 776 districts, 10 categories, roles, admin) | Pass |
| 3 | 39 / 39 end-to-end API checks | Pass |
| 4 | Frontend: home, Find Help, item, login, register and Sehat pages at 320, 375, 768 and 1366 px (headless Edge with exact device widths): no sideways scrolling in 24 views; screenshots checked by eye | Pass. Not tested on a real phone or other browsers; logged-in screens not re-checked in Docker (same build that passed the 2026-12-09 responsiveness audit). |
| 5 | Data survives `docker compose down` + `up` | Pass |
| 6 | Refresh on any app address returns the app; safety headers; Scalar not exposed | Pass |

Memory in use while idle: SQL Server about 710 MB, API about 150 MB, nginx about 15 MB.

Warning seen, not an error: the API logs that its ASP.NET data-protection keys are stored inside the container. Sahyog's login uses JWT, not these keys, so nothing breaks when the container is replaced.

## Remaining points

1. **Demo data.** Added on 2026-12-10 with `scripts/seed-demo-data.mjs` (see `demo-data.md`); the local `Sahyog` data is not copied.
2. **Admin location.** The seeded admin has a placeholder location (Nicobar, PIN 000000); correct it on the Profile page.
3. **Laptop must stay on** during the demonstration; the address changes every time the tunnel starts.
4. **Local .NET runtime** is 10.0.15 (affects only `dotnet run` on this laptop, not Docker).

## Other hosting options (not chosen)

Kept for reference. SQL Server needs about 2 GB of RAM and an x86-64 machine, which rules out most "always free" hosts.
- **Azure Container Apps + Azure SQL Database free offer:** always on, but more setup, and the free database pauses when its monthly allowance runs out.
- **A Linux VM on Azure for Students credit:** same `docker compose`, always on, uses credit.
