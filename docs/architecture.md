# Architecture

## Big picture

```
 Browser (phone or computer)
   |  Angular app: screens, forms, buttons (Bootstrap 5)
   |  sends/receives JSON over HTTP(S), with a JWT "entry pass" in the Authorization header
   v
 ASP.NET Core Web API (.NET 10)          <- one project: backend/Sahyog.Api
   |  Controllers  -> receive HTTP requests, validate input
   |  Services     -> check who may do what, run the use case
   |  Domain       -> business rules (status changes, quantity)
   |  EF Core      -> turns C# objects into SQL and back
   v
 SQL Server (database "Sahyog")
```

It is a **modular monolith** with a **feature-based layered** structure: one API project, organised by feature folders. The classic layers (controller, service, domain, data) exist as files and folders instead of separate projects, which keeps it simple to build, run and explain.

## Repository layout

Items marked *(planned)* do not exist yet; they show where that work will go.

```
Sahyog_hackathon/
  CLAUDE.md, README.md
  docs/                         requirements, architecture, database, api, testing, progress
  dotnet-tools.json             pinned dotnet-ef tool (dotnet tool restore)
  docker-compose.yml            (planned) web + api + db services
  .env.example                  (planned) names of the environment variables, no real values
  backend/
    Sahyog.slnx                 solution: API + tests
    Sahyog.Api/                 the Web API (see "Backend folders")
      Dockerfile                builds and runs the API
    Sahyog.Api.Tests/
      Unit/                     domain rules without a database
      Integration/              real HTTP calls against the Sahyog_Tests database
  frontend/
    Dockerfile                  (planned) Angular build served by a web server that forwards /api
    proxy.conf.json             development: forwards /api to the API
    src/app/                    the Angular app (see "Frontend")
```

**Where does new code go?**
- New backend feature: `Features/<Name>/` with `<Name>Controller.cs`, `<Name>Service.cs` (who may act, the use case) and `<Name>Dtos.cs` (request/response classes).
- New business rule: the entity it belongs to in `Domain/`.
- Database or other technical plumbing: `Infrastructure/`.
- New frontend screen area: `features/<name>/`, one `.ts` (and `.html` when the template is long) per page.
- A component or pipe used by more than one feature: `shared/`. An app-wide service (one instance for the whole app): `core/`.

## Backend folders (`backend/Sahyog.Api`)

| Folder | What lives there |
|---|---|
| `Program.cs` | Startup: registers services (database, Identity, JWT, rate limiting, CORS), runs migrations/seeding, maps endpoints. Read this first. |
| `Domain/` | Entities and business rules. `ResourceRequest.cs` holds the whole request life cycle; `Resource.cs` reserves/releases quantity; `AppUser.cs` is the account; `PhoneNumber.cs` normalises numbers. |
| `Features/Auth` | Register, login, my profile, change password. |
| `Features/Resources` | Give Help / Find Help listings and the contact privacy rules. |
| `Features/Requests` | Asking for items and every request action (approve, reject, handed over, received, ...). |
| `Features/Admin` | Admin dashboard API: organisations, users, hidden listings, request review. `AdminDtos.cs` holds its request/response classes. |
| `Features/Sehat` | Sahyog Sehat: `SehatController` (public `GET /api/sehat/current`), `SehatAdminController` (admin-only write/publish), `SehatService`, `SehatDtos`. The draft/published/replaced rules live in `Domain/SehatArticle.cs`. |
| `Features/ReferenceData` | The fixed lists for dropdowns: states, districts and categories (`ReferenceDataController`, `ReferenceDataDtos`). `LocationValidator` checks a district belongs to its state; Auth and Resources use it. There is no service because these endpoints only read and cache lists. |
| `Infrastructure/Data` | `AppDbContext` (tables, indexes), `DataSeeder` (reference data + first admin), migrations, seed JSON. |
| `Infrastructure/Auth` | `JwtTokenService`: creates login tokens. |
| `Infrastructure/BackgroundJobs` | Hourly job: expire old pending requests, mark unconfirmed handovers (the rules themselves are in `ResourceRequest`). |
| `Common/` | `CurrentUser` (who is calling), `ApiExceptionHandler` (friendly errors), paging. |

Each feature follows the same pattern: **Controller -> Service -> Domain/DbContext**, with its request/response classes in `<Name>Dtos.cs`. (`ReferenceData` skips the service: it only reads lists.)

Example, approving a request:
1. `RequestsController.Approve` receives `POST /api/requests/5/approve`.
2. `RequestService.ApproveAsync` loads request 5, checks the caller owns the listing.
3. `ResourceRequest.Approve` checks the status is Pending, calls `Resource.Reserve(quantity)` (fails if not enough left), records history.
4. `db.SaveChangesAsync()` writes the changes; SQL Server's rowversion stops a simultaneous double approval.
5. The updated request (with the buttons the user may press next) is returned as JSON.

## How the API talks to SQL Server (Entity Framework Core)

EF Core is an ORM: we write C# classes and LINQ queries, and EF Core writes the SQL.

- **Entities** (`Domain/*.cs`) are plain C# classes. Each becomes a table: `Resource` -> `Resources`, `ResourceRequest` -> `Requests`.
- **`AppDbContext`** lists the tables (`DbSet<Resource> Resources`, ...) and configures lengths, indexes and relationships in `OnModelCreating`.
- **Reading**: a LINQ query is turned into SQL when it runs.
  ```csharp
  // C#
  var listings = await db.Resources.Where(r => r.IsActive && r.DistrictId == 42).ToListAsync();
  // SQL that EF Core sends (simplified)
  // SELECT * FROM Resources WHERE IsActive = 1 AND DistrictId = 42
  ```
  `.Include(r => r.Owner)` also loads related rows (a JOIN), so `resource.Owner.FullName` is available.
- **Writing**: change objects in memory, then call `SaveChangesAsync()`. EF Core tracks what changed and sends the INSERT/UPDATE statements in one transaction.
  ```csharp
  request.Approve(providerId, now);   // changes request.Status and resource.QuantityAvailable in memory
  await db.SaveChangesAsync();        // UPDATE Requests ...; UPDATE Resources ...; INSERT RequestStatusHistory ...
  ```
- **Migrations** turn changes to the entities into versioned SQL scripts (see `database.md`).
- The connection string comes from configuration (`ConnectionStrings:Sahyog`).

## How Angular talks to the API

1. An Angular **service** (e.g. `resource.service.ts`) calls the API with Angular's `HttpClient`:
   `this.http.get<PagedResult<Resource>>('/api/resources', { params: { districtId: 42 } })`.
2. An **HTTP interceptor** adds `Authorization: Bearer <token>` to every call after login.
3. The API answers with JSON; TypeScript interfaces in `core/models.ts` describe its shape.
4. Errors come back as `{ status, title }` (or per-field `errors`); a shared error handler shows `title` to the user.
5. The app always calls relative `/api/...` addresses. In development `ng serve` (`localhost:4200`) forwards them to the API on `localhost:5213` using `frontend/proxy.conf.json`. In Docker both are served from one address and `/api` is forwarded to the API container.

## Feature workflows

**Register / log in**
`POST /api/auth/register` -> `AuthController.Register` -> `AuthService.RegisterAsync`: normalise phone, reject duplicates, check state/district, create the user with a hashed password (`UserManager.CreateAsync`), add role `Member`, return a JWT. Organisations start as `Pending`.

**Give Help (create a listing)**
`POST /api/resources` -> `ResourceService.CreateAsync`: `CurrentUser.GetParticipantAsync` (not blocked, organisation verified) -> validate category and location -> `db.Resources.Add` -> `SaveChangesAsync`.

**Find Help (search)**
`GET /api/resources?search=rice&districtId=42` -> `ResourceService.SearchAsync`: start with active listings of allowed members, add each filter that was given, newest first, one page. `ToDto` removes phone/address for visitors.

**Find Help screen** (`features/find-help`)
`FindHelp.ngOnInit` takes the saved filters (first time: the member's own state and district) -> `ResourceService.search` -> `GET /api/resources?districtId=..&page=1&pageSize=12`. "Search", a category chip or "Show items" calls `search()`, which saves the filters and loads page 1 again; "Show more" loads the next page and adds it below. Loading, empty ("Nothing found yet" + "Search all places") and error ("Try again") states are shown.
`ResourceDetails` loads `GET /api/resources/{id}` and decides which box to show from the API's answer: `isMine` -> "This is your listing", `myOpenRequestId` -> "You have asked" + link, visitor -> "Log in to ask", `canParticipate=false` -> organisation notice, otherwise the request form. The phone, Call/WhatsApp buttons and address appear only when the API sent them (`contactHidden=false`). The quantity box only allows 1..available; the API checks again, and if it refuses (for example someone else got the last items) its message is shown and the page reloads the latest quantity.

**Give Help screens** (`features/give-help`)
- *My listings*: `GET /api/resources/mine`. Status badge from the API's data: hidden by admin (`deactivationNote`), closed (`isActive=false`), none left (quantity 0) or shown. Close asks for confirmation, then `POST /deactivate` (the API declines waiting requests); "Show again" calls `POST /activate` (not offered for admin-hidden listings; the API refuses those anyway).
- *Listing form*: a new listing starts with the giver's profile location. Editing loads `GET /api/resources/{id}`, keeps its `version` and sends it with `PUT`. If the API answers 409 because a request was approved meanwhile, the form shows the message and a "Load the latest details" button.
- *Requests for my items*: `GET /api/requests/incoming?filter=Open|Closed|All&resourceId=`. The requester's phone appears only when the API sends it (after approval). `RequestActions` shows the allowed buttons; after an action the updated request from the API replaces the old one. If the API refuses with 409 (for example "Only 1 packs left"), the message is shown and the list reloads.

**My Requests screens** (`features/my-requests`)
- *List* (`/requests`): `GET /api/requests/mine?filter=Open|Closed|All&page=&pageSize=20`. The API filters by the logged-in member (`RequesterId == me`), so the page only ever receives the member's own requests. Each card shows the item, category, quantity, giver, date, a status badge and one "what happens next" sentence chosen by status (`myRequests.next.<Status>` in `en.ts`; wording only, no rules). `RequestActions` shows the API's `allowedActions` (for a requester: `cancel` while Pending/Approved, `received` / `not-received` after handover or when Unconfirmed). Cancel and "I did not receive it" open a note box with a confirm button; "I have received it" asks "Confirm you have received...?". After success the API's updated request replaces the card at once and the current tab is loaded again, so a request that became Completed or Cancelled moves to Finished (the API's Open/Closed filter decides, not Angular); after a 409 the message is shown and the list reloads.
- *Details* (`/requests/:id`): `GET /api/requests/{id}` (includes `history`). Shows the giver's phone and address only when the API sent them. For someone else's request the API answers 404 and the page shows "This request could not be found." If a giver opens a request for their own item, the page shows the asker instead and links to Give Help.
- Nothing is completed automatically: a request only becomes Completed when the requester presses "I have received it" (or an admin resolves a dispute).

**Editing a listing safely (optimistic concurrency)**
`ResourceService.UpdateAsync` compares the form's `version` with the listing's `RowVersion`. Different -> 409 "This item changed while you were editing". Same -> save; SQL Server also checks the row version in the UPDATE, so a change in the same instant still gives 409.

**Ask for an item**
`POST /api/requests` -> `RequestService.CreateAsync`: participant check -> listing exists -> no open request already -> fewer than 5 pending -> `ResourceRequest.Create` (quantity and own-item rules, first history row) -> save.

**Approve / reject / give / receive**
`POST /api/requests/{id}/approve` (or `reject`, `handed-over`, `received`, `not-received`, `cancel`) -> `RequestService` checks the caller is the giver or requester -> calls the matching `ResourceRequest` method, which checks the current status, changes it, adjusts quantity if needed and adds a history row -> save -> the response includes `allowedActions` for the next buttons.

**Automatic changes**
`RequestHousekeepingWorker` runs every hour -> `RequestHousekeeping.RunAsync` finds pending requests older than 14 days (-> Expired) and handed-over requests older than 7 days (-> Unconfirmed).

**Admin**
`/api/admin/*` is protected by `[Authorize(Roles = "Admin")]`. `AdminService` verifies/rejects organisations, blocks users, resets passwords, hides listings; `RequestService.AdminResolveAsync` closes disputes.

**Sahyog Sehat**
One featured article at a time. Life of an article (`Domain/SehatArticle.cs`): *draft* (`PublishedAt` null, admins only) -> *published* (`IsFeatured` true, everyone sees it) -> *replaced* (when the next one is published; kept, hidden, cannot be edited).
- Reading: `GET /api/sehat/current` -> `SehatService.GetFeaturedAsync` returns only the featured article (204 if none). Open to visitors too (`[AllowAnonymous]`).
- Writing: `/api/admin/sehat` has `[Authorize(Roles = "Admin")]`. `POST` saves a draft (only one draft at a time), `PUT` edits the draft or the featured article, `POST {id}/publish` runs `SehatService.PublishAsync`: check it is a draft, then in one transaction un-feature the old article (save) and feature the new one (save). The unique index `UX_SehatArticles_OneFeatured` makes two featured articles impossible.
- Validation: `SaveSehatArticleRequest` (category required and one of the four, title 5-150, content 20-10000).
- Screens: the app shell calls `SehatService.loadFeatured()` once at start-up. `SehatPreview` shows a small card (bottom right, above the phone tab bar) when there is a featured article, except on `/sehat`, admin pages, login/register and listing forms, and until the person closes it; while it shows, the page gets extra bottom space so it never covers the last buttons. The nav bar has "Sahyog Sehat" (phones: "Sehat"). `/sehat` shows the article as plain text (Angular `{{ }}` never runs HTML; CSS `white-space: pre-line` keeps line breaks) with the disclaimer. `/admin/sehat` has one form for a new article, the saved draft ("Save draft" / "Publish", publish asks for confirmation) or the featured article ("Edit this article" -> "Save changes", also confirmed).
- If the `SehatArticles` table does not exist yet (migration not applied), the API answers 500 for `/api/sehat/current`; the floating card then simply stays hidden and the page shows the error with Try again.

**Admin screens** (`features/admin`)
Who may open them: `adminGuard` sends visitors to login and members home, and the nav shows "Admin" only to admins. That is only convenience: every `/api/admin` call checks the Admin role on the server (403 otherwise), and the admin pages show the API's message if that happens.
- *Overview* (`/admin`): `GET /api/admin/summary`; three cards (Organisations, Users, Problems) with the numbers waiting.
- *Organisations*: `GET /api/admin/users?organisationStatus=Pending&pageSize=50`. Shows organisation name, contact person, phone, email, full address, joined date. Approve -> "Approve ...?" confirm -> `POST /verify-organisation`. Reject -> reason box (required; the button stays disabled while it is empty) -> confirm -> `POST /reject-organisation { note }`. After either, the list loads again; an API refusal is shown above the list.
- *Users*: `GET /api/admin/users?search=&blocked=&page=&pageSize=20` (search by name, organisation or phone; All / Active only / Blocked only). Each account shows status badges (Active/Blocked, Admin, organisation status), phone, email, area and the block reason. Block -> reason box (required) -> confirm -> `POST /block { note }`; Unblock -> confirm -> `POST /unblock`. The admin's own account is marked "You" without a Block button (the API refuses it too). The API never sends passwords or tokens.
- *Sahyog Sehat*: see above.
- *Problems*: `GET /api/admin/requests?needsReview=true` (Disputed and Unconfirmed). Each card shows the item, quantity, both people with phone numbers and when it was marked as given. "Review" loads `GET /api/requests/{id}` (admins may read any request) and shows the history, including the receiver's reason. The decision form appears only if the API lists `admin-resolve` in `allowedActions`: choose "received" (-> Completed) or "not received" (-> Closed - not received), write a reason (required), confirm -> `POST /api/admin/requests/{id}/resolve { itemWasReceived, note }`, then the list reloads.

## Key files and functions to know

| File | Important parts |
|---|---|
| `Program.cs` | Service registration order; `AddIdentityCore` password rules; `AddJwtBearer` token checks; startup seeding |
| `Domain/ResourceRequest.cs` | `Create`, `Approve`, `Reject`, `MarkHandedOver`, `CancelByRequester`, `CancelByProvider`, `ConfirmReceived`, `ReportNotReceived`, `Resolve`, `TryExpire`, `TryMarkUnconfirmed`, private `EnsureStatus` and `ChangeStatus` |
| `Domain/Resource.cs` | `Reserve`, `Release` (quantity) |
| `Domain/AppUser.cs` | `CanParticipate`, `IsAddressPublic`, `DisplayName` |
| `Domain/PhoneNumber.cs` | `TryNormalize` |
| `Common/CurrentUser.cs` | `GetAsync`, `GetParticipantAsync`, `CanSeeContactDetailsAsync` |
| `Common/ApiExceptionHandler.cs` | Maps exceptions to status codes and friendly messages |
| `Features/Auth/AuthService.cs` | `RegisterAsync`, `LoginAsync` |
| `Features/Resources/ResourceService.cs` | `SearchAsync`, `CreateAsync`, `CloseListingAsync`, `ToDto` (privacy) |
| `Features/Requests/RequestService.cs` | `CreateAsync`, `ActAsync`, `ToDto` (privacy), `AllowedActions` |
| `Features/Admin/AdminService.cs` | `VerifyOrganisationAsync`, `BlockUserAsync`, `ResetPasswordAsync`, `HideResourceAsync` |
| `Infrastructure/Data/AppDbContext.cs` | Indexes, the unique "one open request" index, `RowVersion` |
| `Infrastructure/Data/DataSeeder.cs` | Inserts states, districts, categories, roles, first admin |
| `Infrastructure/Auth/JwtTokenService.cs` | `CreateToken` |

## Authentication flow
1. `POST /api/auth/login` with phone + password.
2. `AuthService` normalises the phone, checks the password with ASP.NET Core Identity (hashed, lockout after 5 tries).
3. `JwtTokenService` creates a signed token (user id, name, roles), valid 7 days.
4. The frontend stores the token and sends `Authorization: Bearer <token>` on each call.
5. The API validates the signature. `CurrentUser` then loads the user from the database, so blocking or verifying takes effect immediately even with an old token.

## Errors
Services throw `BusinessRuleException` (400/409), `NotFoundException` (404) or `ForbiddenException` (403) with friendly messages. `ApiExceptionHandler` converts them into standard JSON "problem details". Unexpected errors are logged and return a generic message. Validation errors from request classes return 400 with per-field messages.

## Frontend (`frontend/`, Angular 22)
Standalone components (no NgModules), signals for state, reactive forms, Bootstrap 5 + Bootstrap Icons for the look.

Three kinds of folders under `src/app`, the usual Angular layout:
- `core/`: one-instance services and app-wide code (auth, HTTP, guards, errors, API calls, models).
- `shared/`: small components and pipes reused by several features.
- `features/`: one folder per screen area.

| Folder / file | What lives there |
|---|---|
| `src/main.ts`, `app/app.config.ts` | Start-up: router, `HttpClient` with the auth interceptor, profile refresh on start. |
| `app/app.ts` + `app.html` | The shell: top bar, page area, pop-up messages, and the bottom tab bar on phones. |
| `app/app.routes.ts` | Every page address and its guard. |
| `app/core/models.ts` | TypeScript interfaces matching the API's JSON (mirror of the C# DTOs). |
| `app/core/auth.service.ts` | Login, register, logout, profile. Keeps the token in `localStorage` and the user in the `user` signal. |
| `app/core/auth.interceptor.ts` | Adds `Authorization: Bearer <token>` to `/api` calls; logs out on 401. |
| `app/core/guards.ts` | `authGuard` (members), `adminGuard` (visitors -> login, members -> home), `guestGuard` (login/register pages). Only convenience: the API enforces permissions. |
| `app/core/sehat.service.ts` | Sahyog Sehat API calls, and the `featured` signal the floating card reads (loaded when the app starts and after an admin saves). |
| `app/core/admin.service.ts` | One method per admin endpoint used by the admin pages (summary, users, verify/reject organisation, block/unblock, requests needing review, resolve). |
| `app/core/errors.ts` | `errorMessage(err)` and `fieldErrorMessages(err)` turn API problem details into friendly text. |
| `app/core/resource.service.ts`, `request.service.ts` | One method per API endpoint for listings and requests. `RequestService.act(id, action, note)` runs any allowed action. Kept in `core/` because several features use them. |
| `app/core/reference-data.service.ts` | States, districts, categories (from `Features/ReferenceData`), downloaded once and cached. |
| `app/core/toast.service.ts` | Short success/error pop-ups. |
| `app/i18n/en.ts`, `translation.service.ts` | All interface text and the `t` pipe (`{{ 'nav.findHelp' \| t }}`). Hindi = one more dictionary. |
| `app/shared/` | `location-fields` (state + district dropdowns that reload districts), `address-fields` (location + area + PIN + address), `field-error` (red message under a field: server message first, then our own), `account-notice` (organisation waiting / rejected), `status-badge`, `resource-card`, `request-actions` (the buttons under a request, exactly the API's `allowedActions`; asks for a note or a confirmation where needed), `request-history` (a request's status changes with who, when and the note; used by My Requests details and admin Problems), `sehat-preview` (the floating Sahyog Sehat card), `phone` and `timeAgo` pipes. |

**Features: implemented**

| Folder | Pages |
|---|---|
| `app/features/home/` | `home`: start page with Find Help / Give Help. |
| `app/features/auth/` | `login`, `register` (person or organisation), `profile` (edit details, change password). |
| `app/features/find-help/` | `find-help` (search box, category chips, location filters, results with "Show more"), `resource-details` (item, giver contact, "Ask for this item" form), `find-help-filters` (remembers the last search; starts with the member's district). |
| `app/features/give-help/` | `my-listings` (status, waiting requests, edit / close / show again), `listing-form` (new + edit, sends `version`), `incoming-requests` (requests for my items, Open/Finished/All, one listing via `?resourceId=`), `give-tabs`. |
| `app/features/my-requests/` | `my-requests` (`/requests`: things I asked for, In progress/Finished/All, "what happens next" text, the allowed buttons), `request-details` (`/requests/:id`: item, giver contact, my message, buttons, full history). |
| `app/features/admin/` | `admin-home` (`/admin`: three cards with counts), `organisations` (`/admin/organisations`: approve / reject waiting organisations), `users` (`/admin/users`: search, block / unblock), `problems` (`/admin/problems`: review and close disputed or unconfirmed requests), `admin-tabs`. Loaded only when opened (`loadComponent`). |
| `app/features/sehat/` | `sehat-article` (`/sehat`: the featured article with category, date, text and the medical disclaimer; empty state when nothing is published). The admin editor is `features/admin/sehat-editor` (`/admin/sehat`). |
| `app/features/not-found/` | `not-found`: shown for any unknown address. |

**Not built in the frontend** (the API exists): admin password reset, hiding a listing, admin cancel of a request, and the "all requests" list.

| Other | |
|---|---|
| `src/styles.css` | Sahyog colours and mobile-friendly sizes on top of Bootstrap. |

Angular 22 redraws a component only when one of its signals or inputs changes (OnPush by default). That is why screen state (loading, errors, lists) is kept in signals, and `field-error` copies its form control state into a signal.

The frontend never re-implements business rules: request buttons come from the API's `allowedActions`, and contact details are shown only when the API sends them.

## Deployment (Docker)

| File | Status | What it does |
|---|---|---|
| `backend/Sahyog.Api/Dockerfile` | Written, not built yet | Builds and runs the API on port 8080. |
| `frontend/Dockerfile` | Planned | Builds the Angular app and serves it with a small web server that also forwards `/api` to the API container. |
| `docker-compose.yml` (repo root) | Planned | Starts `web`, `api` and `db` (SQL Server) together. |
| `.env.example` (repo root) | Planned | Lists the environment variables (connection string, JWT key, first admin) with placeholder values. The real `.env` is never committed. |

Hosting provider: waiting for the user's instructions (must be free).
