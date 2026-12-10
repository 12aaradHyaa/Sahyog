# Database

SQL Server, database **`Sahyog`** on `.\SQLEXPRESS` (Windows Authentication) for local development.
Tables are created by **EF Core migrations** (C# files in `backend/Sahyog.Api/Infrastructure/Data/Migrations`), never by hand.

## Tables

| Table | Purpose | Key columns |
|---|---|---|
| `AspNetUsers` | Accounts (ASP.NET Core Identity + Sahyog fields) | `UserName` = phone `+91...` (unique), `PasswordHash`, `FullName`, `AccountType` (Individual/Organisation), `OrganisationName`, `OrganisationStatus` (NotApplicable/Pending/Verified/Rejected), `StateId`, `DistrictId`, `Area`, `PinCode`, `AddressLine`, `ShowFullAddress`, `IsBlocked` |
| `AspNetRoles`, `AspNetUserRoles` | Roles `Admin` and `Member` | |
| `AspNetUserClaims/Logins/Tokens`, `AspNetRoleClaims` | Created by Identity; unused for now | |
| `States` | 36 states/UTs | `Name` (unique) |
| `Districts` | 776 districts | `StateId`, `Name` (unique per state) |
| `Categories` | Food, Medicines, Clothes, ... | `Name`, `Icon` (Bootstrap icon name), `SortOrder` |
| `Resources` | Listings (Give Help) | `OwnerId`, `CategoryId`, `Title`, `Description`, `QuantityAvailable` (>= 0, check constraint), `Unit`, location columns, `AddressLine`, `Latitude`/`Longitude` (unused, future maps), `IsActive`, `DeactivationNote` (admin reason), `RowVersion` |
| `Requests` | A member asking for a listing | `ResourceId`, `RequesterId`, `Quantity` (> 0), `Message`, `Status`, `CreatedAt`, `UpdatedAt`, `HandedOverAt` |
| `RequestStatusHistory` | Every status change (transparency) | `RequestId`, `FromStatus`, `ToStatus`, `ChangedById` (null = automatic), `Note`, `ChangedAt` |
| `SehatArticles` | Sahyog Sehat articles | `Category` (text), `Title` (150), `Content` (plain text, up to 10000), `PublishedAt` (null = draft), `IsFeatured` (the one shown to everyone), `CreatedAt`, `UpdatedAt`. Replaced articles stay in the table but are not shown. |

Enums are stored as **text** (`'Pending'`, `'Organisation'`) so data is readable in SSMS. All times are UTC. SQL Server's `datetime2` does not store that a time is UTC, so `AppDbContext.ConfigureConventions` marks every `DateTime` read back from the database as UTC (a value converter; no column or data change). The API's JSON therefore ends dates with `Z` and the browser shows local time.

## Relationships
```
States 1--* Districts
AspNetUsers *--1 States / Districts          (home location)
Resources   *--1 AspNetUsers (owner), Categories, States, Districts
Requests    *--1 Resources, AspNetUsers (requester)
RequestStatusHistory *--1 Requests (deleted with its request), AspNetUsers (who changed it)
```
Deletes are `Restrict` in EF Core (`NO ACTION` in SQL Server) except history, which is deleted with its request (`Cascade`), so records are never silently removed. The app never deletes listings, requests or accounts: listings are closed, accounts blocked.

## Important constraints and indexes
- `UX_Requests_OneOpenPerMemberPerListing`: unique on (`ResourceId`, `RequesterId`) **where** `Status IN ('Pending','Approved','HandedOver')`. One open request per member per listing.
- `Resources.RowVersion`: SQL Server `rowversion`. If two approvals change the same listing at the same moment, the second save fails and the user is asked to try again (no double-booking).
- Check constraints: `QuantityAvailable >= 0`, `Quantity > 0`.
- Unique phone number (`IX_AspNetUsers_PhoneNumber`), unique user name.
- Search indexes on (`IsActive`, `DistrictId`, `CreatedAt`) and (`IsActive`, `StateId`, `CreatedAt`). PIN search compares `Resources.PinCode` exactly (no index needed at Version 1 sizes).
- Other indexes: `AspNetUsers.OrganisationStatus` (admin's waiting list), `Requests` (`RequesterId`, `Status`) for My Requests, `Requests` (`Status`, `UpdatedAt`) for the housekeeping job, `RequestStatusHistory.RequestId`.
- Identity's email index is **not** unique (only phone and user name are); email uniqueness is checked in code.
- `UX_SehatArticles_OneFeatured`: unique on `IsFeatured` **where** `IsFeatured = 1`. At most one featured Sahyog Sehat article. Publishing therefore saves in two steps inside one transaction: first the old article stops being featured, then the new one becomes featured.

## Seed data (inserted on startup only if missing; never updated or deleted)
- States/districts from `Infrastructure/Data/SeedData/india-locations.json`. Source: a public GitHub dataset (sab99r/Indian-States-And-Districts, ~2019) **updated by hand** for later changes (Andhra Pradesh's 26 districts, Ladakh UT, the Dadra & Nagar Haveli and Daman & Diu merger, new districts in Tamil Nadu, Rajasthan, Chhattisgarh, MP, Telangana, WB, Karnataka, Punjab, Mizoram, Meghalaya, Nagaland, Arunachal, Sikkim renames; Andaman & Nicobar added). Not verified against the official LGD directory; see known issues in `testing.md`.
- 10 categories.
- Roles `Admin`, `Member`.
- First admin account from configuration `Seed:AdminPhone` / `Seed:AdminPassword` (user-secrets locally, environment variables in Docker).

## Migrations

| Migration | What it does | Applied to local `Sahyog` |
|---|---|---|
| `InitialCreate` | Creates all tables above | Yes, 2026-12-04 (database was empty; script reviewed: only CREATE statements) |
| `AddSehatArticles` | Creates `SehatArticles` and `UX_SehatArticles_OneFeatured` | Yes, 2026-12-08, with the user's approval. Row counts and checksums of every existing table were identical before and after. Script reviewed 2026-12-08: one `CREATE TABLE`, one `CREATE UNIQUE INDEX`, one row in `__EFMigrationsHistory`; no DROP, ALTER or change to existing tables. Applied automatically to `Sahyog_Tests` by the tests. |

### Safe workflow for a new migration
```
dotnet tool run dotnet-ef migrations add <Name> --project backend/Sahyog.Api --output-dir Infrastructure/Data/Migrations
dotnet tool run dotnet-ef migrations script --idempotent --project backend/Sahyog.Api --output migration.sql
# read migration.sql, look for DROP / ALTER COLUMN on existing data
dotnet tool run dotnet-ef database update --project backend/Sahyog.Api
```
In Docker (`docker-compose.yml`) the API applies migrations itself on startup (`Database__ApplyMigrationsOnStartup=true`) because that database starts empty. Before a new migration reaches a Docker or hosted database that already holds data, review its idempotent script exactly as above; automatic migration does not replace the review.

The Docker database is a separate SQL Server in the `db` container, with its files in the `sahyog_sqldata` volume. It never touches the local `.\SQLEXPRESS` `Sahyog` database. See `deployment.md`.

### Local data (not created by migrations)
The local `Sahyog` database also holds test accounts named "Test ...", their listings and requests from browser checks, two Sahyog Sehat articles, and 7 Lucknow demo listings (#8-#14) inserted on 2026-12-09 with the user's approval after a copy-only backup. See `demo-guide.md`. None of this is in git; a new database only gets the seed data above.

### Test database
Integration tests use **`Sahyog_Tests`**, which is deleted and recreated at the start of each test run. The test code refuses to reset any database whose name does not end in `_Tests`.
