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
  docs/                         requirements, architecture, database, api, testing, progress,
                                learning-guide (how it works, viva Q&A), demo-guide (evaluator demo)
  dotnet-tools.json             pinned dotnet-ef tool (dotnet tool restore)
  docker-compose.yml            (planned) web + api + db services
  .env.example                  (planned) names of the environment variables, no real values
  backend/
    Sahyog.slnx                 solution: API + tests
    Sahyog.Api/                 the Web API (see "Backend folders")
      Dockerfile                builds and runs the API (written, never built yet)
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
5. The app always calls relative `/api/...` addresses. In development `ng serve` (`localhost:4200`) forwards them to the API on `localhost:5213` using `frontend/proxy.conf.json`. In the planned Docker setup both would be served from one address and `/api` forwarded to the API container (not built yet).

## Feature workflows

**Register / log in**
`POST /api/auth/register` -> `AuthController.Register` -> `AuthService.RegisterAsync`: normalise phone, reject duplicates, check state/district, create the user with a hashed password (`UserManager.CreateAsync`), add role `Member`, return a JWT. Organisations start as `Pending`.
On the screens, `login.ts` and `register.ts` read `?returnUrl=` (set by the item page's "Log in" / "Join Sahyog" links and by `authGuard`) and go back there after success, using `features/auth/return-url.ts` `safeReturnUrl`, which only accepts addresses inside the app (`/...`, never `//...` or `https://...`). A new organisation always goes to its profile instead, because it cannot act until verified.

**Give Help (create a listing)**
`POST /api/resources` -> `ResourceService.CreateAsync`: `CurrentUser.GetParticipantAsync` (not blocked, organisation verified) -> validate category and location -> `db.Resources.Add` -> `SaveChangesAsync`.

**Find Help (search)**
`GET /api/resources?search=rice&districtId=42` (no login needed) -> `[ApiController]` validates `ResourceSearchQuery` (PIN format; PIN together with state/district refused, 400) -> `ResourceService.SearchAsync`: start with active listings with quantity left whose owner may take part, add each filter that was given (words, category, state, district, exact PIN, always on the listing's own location), newest first, one page. `ToDto` leaves out phone and address unless the caller may see them.

**Find Help screen** (`features/find-help`)
`FindHelp.ngOnInit` takes the saved filters (first time: no location, so every place is searched; the profile location is never used) -> `ResourceService.search` -> `GET /api/resources?page=1&pageSize=12`. A place is chosen in one of two ways, in the "PIN code or area" panel: an exact PIN (`searchByPin`, which requires a valid 6-digit PIN) or a state/district ("Show items in this area"). `keepOneLocationMethod` makes them exclusive: typing a PIN clears the state and district, choosing a state or district clears the PIN (the API also refuses both together). "Search", a category chip or either location button calls `search()`, which saves the filters and loads page 1 again; `browseAllLocations()` drops the PIN, state and district but keeps the words and category. The line under the filters says which place is in use ("PIN code 226024", "Lucknow, Uttar Pradesh" via `showAreaName`, or "all locations"). "Show more" loads the next page and adds it below. Loading, empty (a PIN- or area-specific message + "Browse all locations") and error ("Try again") states are shown.
`ResourceDetails` loads `GET /api/resources/{id}` and decides which box to show from the API's answer: `isMine` -> "This is your listing", `myOpenRequestId` -> "You have asked" + link, visitor -> "Log in" / "Join Sahyog" (both with `returnUrl` back to the item), `canParticipate=false` -> organisation notice, otherwise the request form. The phone, Call/WhatsApp buttons and address appear only when the API sent them (`contactHidden=false`). When contacts are hidden, a visitor is asked to log in; a logged-in account that cannot take part yet is told the phone number appears once it can. The quantity box only allows 1..available; the API checks again, and if it refuses (for example someone else got the last items) its message is shown and the page reloads the latest quantity.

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
`RequestHousekeepingWorker` (a `BackgroundService`, registered in `Program.cs` when `BackgroundJobs:Enabled` is true) waits 30 seconds after startup, then runs once an hour. Each run creates a new DI scope (the worker is a singleton, `AppDbContext` is scoped) and calls `RequestHousekeeping.RunAsync`, which loads at most 500 overdue requests (oldest `Id` first): pending for 14 days -> `TryExpire` (Expired), handed over 7 days ago -> `TryMarkUnconfirmed` (Unconfirmed, admin review). The rules themselves live in `ResourceRequest`; history rows have `ChangedById = null`, shown as "Sahyog (automatic)". There is no frontend part: members see the new status the next time a page loads. Limits: a change can be up to an hour late; with several API instances each would run the job (one instance is assumed); a failed run is logged and retried next hour. Integration tests turn the worker off and call `RunAsync` directly (`HousekeepingTests`).

**Admin**
`/api/admin/*` is protected by `[Authorize(Roles = "Admin")]`. `AdminService` verifies/rejects organisations, blocks users, resets passwords, hides listings; `RequestService.AdminResolveAsync` closes disputes. Password reset, hiding a listing, admin cancel and the all-requests list have no screen yet (API and tests only).

**Sahyog Sehat**
One featured article at a time. Life of an article (`Domain/SehatArticle.cs`): *draft* (`PublishedAt` null, admins only) -> *published* (`IsFeatured` true, everyone sees it) -> *replaced* (when the next one is published; kept, hidden, cannot be edited).
- Reading: `GET /api/sehat/current` -> `SehatService.GetFeaturedAsync` returns only the featured article (204 if none). Open to visitors too (`[AllowAnonymous]`).
- Writing: `/api/admin/sehat` has `[Authorize(Roles = "Admin")]`. `POST` saves a draft (only one draft at a time), `PUT` edits the draft or the featured article, `POST {id}/publish` runs `SehatService.PublishAsync`: check it is a draft, then in one transaction un-feature the old article (save) and feature the new one (save). The unique index `UX_SehatArticles_OneFeatured` makes two featured articles impossible.
- Validation: `SaveSehatArticleRequest` (category required and one of the four, title 5-150, content 20-10000).
- Screens: the app shell calls `SehatService.loadFeatured()` once at start-up. `SehatPreview` shows a small card (bottom right; on phones and tablets just above the tab bar) when there is a featured article, except on `/sehat`, admin pages, login/register, profile and listing forms, and until the person closes it; while it shows, the page gets extra bottom space so it never covers the last buttons. The nav bar has "Sahyog Sehat" (tab bar: "Sehat"). `/sehat` shows the article as plain text (Angular `{{ }}` never runs HTML; CSS `white-space: pre-line` keeps line breaks) with the disclaimer. `/admin/sehat` has one form for a new article, the saved draft ("Save draft" / "Publish", publish asks for confirmation) or the featured article ("Edit this article" -> "Save changes", also confirmed).
- If the `SehatArticles` table does not exist yet (migration not applied), the API answers 500 for `/api/sehat/current`; the floating card then simply stays hidden and the page shows the error with Try again.

**Admin screens** (`features/admin`)
Who may open them: `adminGuard` sends visitors to login and members home, and the nav shows "Admin" only to admins. That is only convenience: every `/api/admin` call checks the Admin role on the server (403 otherwise), and the admin pages show the API's message if that happens.
- *Overview* (`/admin`): `GET /api/admin/summary`; four cards (Organisations, Users and Problems with the numbers waiting, plus Sahyog Sehat).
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

## Authentication lifecycle (login token from start to end)
1. **Create.** `POST /api/auth/login` (or register). `AuthService.LoginAsync` normalises the phone, checks the password with Identity (`CheckPasswordSignInAsync`: hashed password, lockout after 5 wrong tries), refuses blocked accounts, then `JwtTokenService.CreateToken` signs a token (HMAC-SHA256) holding the user id (`sub`), display name and roles, valid 7 days (`Jwt:ExpiryDays`). The response is `{ token, expiresAt, user }`.
2. **Store.** Angular's `AuthService.saveSession` keeps the token, its expiry and the profile in `localStorage` (`sahyog.token`, `sahyog.expiresAt`, `sahyog.user`) and sets the `user` signal, so a page refresh keeps you logged in (`restoreSession`).
3. **Refresh the profile.** On app start `app.config.ts` runs `AuthService.refreshOnStartup()` -> `GET /api/me`. This is the only automatic refresh: changes made by an admin (for example organisation verified) show in the screens after the next app start. The server is never affected by this, because it always checks the database.
4. **Send.** `authInterceptor` adds `Authorization: Bearer <token>` to every `/api/` call (only our own API).
5. **Check on the server.** `AddJwtBearer` (`Program.cs`) checks signature, issuer, audience and expiry; failure -> 401. Then `CurrentUser` loads the account from the database on each request that needs it, so blocking takes effect at once, even for a token issued earlier.
6. **Expire.** After 7 days the API answers 401. There is no refresh token: the member logs in again. The `token` getter in `AuthService` also stops sending a token whose `expiresAt` has passed.
7. **Log out.** `AuthService.logout()` deletes the three `localStorage` entries. The server is not told and there is no token blocklist, so a copied token would work until it expires.
8. **401 vs 403 in the app.** The interceptor logs out on 401 (token invalid). A 403 (blocked, organisation not verified, not an admin) does not log out; the page shows the API's message.

Limitation: if the 7 days end while the app stays open, the screens still look logged in (the saved profile), the API answers 401 with "please log in again", and the interceptor does not log out because no token was sent. Reloading the page fixes it (`restoreSession` clears the expired login).

## Authorization layers (who may do what)
Several layers, each with one job. Only the server layers are security; the Angular guards only spare people from screens they cannot use.

| # | Layer | Where | What it checks | Based on |
|---|---|---|---|---|
| 1 | Route guards | `frontend/src/app/core/guards.ts` (`authGuard`, `adminGuard`, `guestGuard`) | Show the page or send the person to login/home | The saved profile in the browser (can be faked, so it is not security) |
| 2 | Token check | `Program.cs` `AddJwtBearer`, `app.UseAuthentication()` | Is the token genuine and not expired? Else 401 | The token signature |
| 3 | Controller attributes | `[Authorize]` (`RequestsController`, `MeController`, some `ResourcesController` actions), `[Authorize(Roles = Admin)]` (`AdminController`, `SehatAdminController`), `[AllowAnonymous]` (search, details, Sehat reading) | Logged in? Has the Admin role? Else 401 / 403 | Claims inside the token |
| 4 | Account state | `Common/CurrentUser.cs`: `GetAsync` (exists, not blocked), `GetParticipantAsync` (also: organisation verified) | 403 with a friendly reason | The database, on every call |
| 5 | Ownership / relationship | `ResourceService.GetOwnListingAsync` (owner only, 403), `RequestService.EnsureCanView` (requester, giver or admin, else **404**), `ActAsProviderAsync` / `ActAsRequesterAsync` (right person, 403), `RequestService.EnsureAdmin`, `AdminService.BlockUserAsync` (not yourself) | Is this *your* listing / request? | The database row |
| 6 | Status rules | `ResourceRequest.EnsureStatus`, `SehatArticle.Edit` / `EnsureCanPublish` | Is this action allowed *now*? Else 409 | The row's current status |

Why 404 instead of 403 in layer 5: answering "forbidden" would confirm that request number N exists; "not found" reveals nothing.

## Contact privacy (where phone numbers and addresses are filtered)
All filtering happens on the server before the JSON is built; the Angular screens only show what arrives.

| Data | Filtered in | Shown when |
|---|---|---|
| Giver's phone on a listing | `ResourceService.ToDto` | Viewer is the owner, or `CurrentUser.CanSeeContactDetailsAsync()` is true (logged in, not blocked, and allowed to take part or an admin). Otherwise `null` and `contactHidden = true`. |
| Giver's pickup address on a listing | `ResourceService.ToDto` | As above **and** the giver is an organisation or chose "show my full address" (`AppUser.IsAddressPublic`). The listing's own address is used, else the profile address. |
| Admin's reason for hiding a listing | `ResourceService.ToDto` | Only the owner and admins. |
| Giver's phone / address on a request | `RequestService.ToDto` | Phone: to anyone who may open the request (requester, giver, admin). Address: if `IsAddressPublic`, or the viewer is the giver. |
| Requester's phone on a request | `RequestService.ToDto` + `RequestStatusExtensions.SharesRequesterContact()` | Hidden from the giver until approval. Shared in Approved, HandedOver, Completed, Disputed, Unconfirmed, ClosedNotReceived; hidden again after Rejected, Cancelled, Expired. Admins always see it. |
| Requester's address | `RequestService.ToDto` | Never sent. |
| Listing title, description, category, quantity, locality (`Area`), district, state, PIN, giver's display name, Verified badge | `ResourceService.ToDto` | Everyone, including visitors (public discovery). |

What a visitor cannot do, and where it is stopped (the server, not the screen):
- Read a phone number or full address: not in the JSON of `GET /api/resources` or `GET /api/resources/{id}` (`ToDto`). A made-up or expired token is treated like no token on these public endpoints.
- Ask for an item: `POST /api/requests` is in `RequestsController`, which has `[Authorize]` -> 401. The item page shows "Log in" / "Join Sahyog" instead of the form, but that is only convenience.
- Open a request by guessing its number: `[Authorize]` -> 401 (a logged-in stranger gets 404 from `EnsureCanView`).
- Profile and admin data: `MeController` `[Authorize]`, `AdminController` `[Authorize(Roles = Admin)]` -> 401.

Checked by `VisitorPrivacyTests` (they read the raw JSON) and, read-only, against all 14 listings in the local database on 2026-12-09: no phone number or saved address appeared in any visitor response.
| Account details in the admin user list | `AdminService.ToAdminUserDto` | Admins only. Never contains password hashes or tokens. |

## Concurrency (two people acting at the same moment)
**What is protected**
- *Listing quantity* (`Resource.RowVersion`, a SQL Server `rowversion`). Every UPDATE of a listing includes "the row still has the version I loaded". Two approvals that both reserve the last items: the second save matches no row, EF Core throws `DbUpdateConcurrencyException`, and `ApiExceptionHandler` answers 409 "Someone else changed this at the same time". The same token protects an old edit form (`ResourceService.UpdateAsync` compares the form's `version` first, then the UPDATE checks again). Approve and every cancel of an *approved* request change the listing's quantity, so they are all covered.
- *One open request per member per listing*: filtered unique index `UX_Requests_OneOpenPerMemberPerListing`. Two identical requests at once: the database refuses the second, shown as 409.
- *One featured Sehat article*: unique index `UX_SehatArticles_OneFeatured` plus a transaction in `SehatService.PublishAsync`.
- *Quantity never below 0*: check constraint `CK_Resources_QuantityAvailable` as a last line of defence.
- *All-or-nothing saves*: one `SaveChangesAsync` writes the request, the listing and the history row in one transaction.

**What is not protected (known limitations)**
- *The `Requests` table has no rowversion.* Two actions on the same request that do not both change the listing are both saved; the last one wins (both history rows remain). Examples: the giver presses "I have given it" while the requester presses "Cancel" (the request ends Cancelled and the quantity is released although the item was handed over); or the hourly expiry runs in the same instant as an approval. The time window is a fraction of a second, so it is unlikely at this scale. Fix: add a `RowVersion` to `ResourceRequest` (a schema change and migration, so it needs approval).
- *"At most 5 pending requests"* (`RequestService.CreateAsync`) counts first and inserts after, so two requests sent at exactly the same moment could make it 6.
- *Email uniqueness* (`AuthService.EnsureEmailFreeAsync`) is also check-then-insert; Identity's email index is not unique (phone numbers are, by a unique index).

## Known limitations and security points (need a decision)
These are written down on purpose and **not** changed silently, because each fix changes security behaviour.

**1. Forwarded headers are trusted from anyone** (`Program.cs`, `ForwardedHeadersOptions`).
- *What it does:* `KnownIPNetworks` and `KnownProxies` are cleared, so the API believes any `X-Forwarded-For` header. This was set up for the planned Docker reverse proxy, which does not exist yet.
- *Why it matters:* the login rate limit (100 per minute) is counted per client IP. If the API can be reached directly, a caller can send a different fake IP with each attempt and the limit never triggers. (Identity's lockout after 5 wrong passwords per account still applies.)
- *Options:* (a) when `docker-compose.yml` is written, keep the API port private so only the web container can reach it; (b) list only the proxy's network in `KnownIPNetworks`; (c) turn on forwarded headers only through configuration in production. Getting (b) wrong behind a proxy would make every user share the proxy's IP, so all logins would share one 100-per-minute limit; test it when Docker is set up.

**2. The Admin role is read from the token** (`CurrentUser.IsAdmin`, `[Authorize(Roles = Admin)]`).
- *What it does:* roles are copied into the token at login and trusted until it expires (7 days). Blocking is checked in the database, roles are not.
- *Why it matters:* if an admin's role were removed, they would keep admin access until the token expires. Today nothing in Sahyog removes a role (admins come only from the seeder), so this cannot happen yet.
- *Options:* (a) check the role in the database in `CurrentUser.IsAdmin` and on admin endpoints (`UserManager.IsInRoleAsync`; one extra query per admin call); (b) shorter tokens for admins; (c) a "security stamp" checked on each call, so changing the stamp ends all old tokens. Option (a) is the simplest if role removal is ever added.

**3. Other limitations**
- No server-side logout or token revocation (see lifecycle above). The token is kept in `localStorage`, which page scripts can read; Angular escapes all displayed text and the app never uses `innerHTML`, which reduces the cross-site scripting risk.
- HTTPS is not configured in the API (no HTTPS redirection); it is expected from the hosting proxy, which is not set up yet.
- Rate limiting covers only register and login.
- Search uses `Contains` (SQL `LIKE '%text%'`), which cannot use an index; fine for Version 1 data sizes.
- Profile changes made by an admin reach the screens after the app restarts (see lifecycle step 3).
- The background job assumes a single API instance.
- Registration answers "already registered" for a phone number that has an account, so someone could find out whether a number uses Sahyog (login does not reveal this). Usual for sign-up forms; the auth rate limit slows down mass checking.
- The listing's locality, PIN and the giver's display name are public by design (they are needed to discover help).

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
| `app/app.ts` + `app.html` | The shell: top bar, page area, pop-up messages, and the bottom tab bar. Below 992 px (Bootstrap `lg`: phones and tablets) the main links are in the bottom tab bar (Find Help, Give Help, Requests, Sehat, Profile/Log in); from 992 px they are in the top bar, each on one line, with a long account name shortened. |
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
| `app/features/auth/` | `login`, `register` (person or organisation), `profile` (edit details, change password), `return-url` (`safeReturnUrl`: go back to the item after login/joining, only inside the app). |
| `app/features/find-help/` | `find-help` (search box, category chips, "PIN code or area" panel: exact PIN or state/district, "Browse all locations", results with "Show more"), `resource-details` (item, giver contact when the API sends it, "Ask for this item" form or Log in / Join links), `find-help-filters` (remembers the last search while the app is open; starts with no location filter). |
| `app/features/give-help/` | `my-listings` (status, waiting requests, edit / close / show again), `listing-form` (new + edit, sends `version`), `incoming-requests` (requests for my items, Open/Finished/All, one listing via `?resourceId=`), `give-tabs`. |
| `app/features/my-requests/` | `my-requests` (`/requests`: things I asked for, In progress/Finished/All, "what happens next" text, the allowed buttons), `request-details` (`/requests/:id`: item, giver contact, my message, buttons, full history). |
| `app/features/admin/` | `admin-home` (`/admin`: four cards, three with counts), `sehat-editor` (`/admin/sehat`), `organisations` (`/admin/organisations`: approve / reject waiting organisations), `users` (`/admin/users`: search, block / unblock), `problems` (`/admin/problems`: review and close disputed or unconfirmed requests), `admin-tabs`. Loaded only when opened (`loadComponent`). |
| `app/features/sehat/` | `sehat-article` (`/sehat`: the featured article with category, date, text and the medical disclaimer; empty state when nothing is published). The admin editor is `features/admin/sehat-editor` (`/admin/sehat`). |
| `app/features/not-found/` | `not-found`: shown for any unknown address. |

**Not built in the frontend** (the API exists): admin password reset, hiding a listing, admin cancel of a request, and the "all requests" list.

| Other | |
|---|---|
| `src/styles.css` | Sahyog colours and mobile-friendly sizes on top of Bootstrap. |

The app does not use zone.js (it is not in `package.json`), so Angular updates the screen when a signal or input it reads changes. That is why screen state (loading, errors, lists) is kept in signals, and `field-error` copies its form control state into a signal.

The frontend never re-implements business rules: request buttons come from the API's `allowedActions`, and contact details are shown only when the API sends them.

## Deployment (Docker)

| File | Status | What it does |
|---|---|---|
| `backend/Sahyog.Api/Dockerfile` | Written, **never built or run** (Docker is not installed on the development machine) | Multi-stage build; runs the API on port 8080 as a non-root user. |
| `frontend/Dockerfile` | Planned | Builds the Angular app and serves it with a small web server that also forwards `/api` to the API container. |
| `docker-compose.yml` (repo root) | Planned | Starts `web`, `api` and `db` (SQL Server) together. |
| `.env.example` (repo root) | Planned | Lists the environment variables (connection string, JWT key, first admin) with placeholder values. The real `.env` is never committed. |

Hosting provider: waiting for the user's instructions (must be free). There is no public URL yet.

Work left before deployment:
1. Install Docker, build and run the API image; fix anything that fails.
2. Write `frontend/Dockerfile` (Angular production build + a small web server that forwards `/api`), `docker-compose.yml` (web, api, db) and `.env.example` (placeholder values only).
3. Decide the forwarded-headers setting (see "Known limitations and security points", item 1) and keep the API port private to the compose network.
4. Choose a free host (the user's decision), set the real secrets there as environment variables, turn on `Database__ApplyMigrationsOnStartup` for the empty database, and check HTTPS comes from the host.
5. Run the manual checklist in `testing.md` against the deployed site.

Comments in `Program.cs` about "the web container" and the reverse proxy describe this planned setup, not something that runs today.
