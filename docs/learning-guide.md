# Sahyog learning guide

This guide teaches how **this** project works: which file does what, how a button press travels to the database and back, why each technology was chosen, and how to answer viva questions about it. It is written for a beginner in Angular, C#, ASP.NET Core, EF Core and SQL Server.

How to study it:
1. Read section B (the big picture) first.
2. Open the files named in section A side by side with this guide.
3. Pick one workflow in section C and follow it through the code with "Go to definition".
4. Practise the answers in section E out loud.

Other documents go deeper on one topic each: `requirements.md` (rules), `architecture.md` (layers, security, concurrency), `database.md` (tables), `api.md` (endpoints), `testing.md` (tests).

Contents
- A. Project structure
- B. Architecture and connections
- C. Feature workflows
- D. Technology concepts
- E. Viva and interview questions
- F. Limitations and future improvements

---

## A. Project structure

```
Sahyog_hackathon/
  backend/
    Sahyog.slnx                 solution file: groups the API and the tests
    Sahyog.Api/                 the ASP.NET Core Web API (C#)
      Program.cs                startup: everything is registered and wired here
      Domain/                   business rules (no database or HTTP code)
      Features/                 one folder per feature: Controller + Service + Dtos
      Infrastructure/           technical plumbing: database, tokens, background job
      Common/                   small helpers used by every feature
      Dockerfile                recipe for a Docker image of the API (never built yet)
    Sahyog.Api.Tests/
      Unit/                     tests of the domain rules, no database
      Integration/              tests through real HTTP calls and a test database
  frontend/
    proxy.conf.json             development: forwards /api calls to the API
    src/main.ts                 Angular starts here
    src/app/
      core/                     one-per-app services: auth, API calls, guards, models
      shared/                   small reusable components and pipes
      features/                 one folder per screen area
      i18n/                     all interface text (English) and the translate pipe
  docs/                         this guide and the other documents
```

**The one rule behind the backend folders:** a *controller* receives the HTTP call, a *service* checks **who** may act and loads/saves data, and a *domain class* decides **whether** the action is allowed by the business rules. You can see this in every feature.

### A.1 Important backend files

| File | What it contains | Why it exists | Used by | If it were missing |
|---|---|---|---|---|
| `Program.cs` | Registration of every service (database, Identity, JWT, rate limiting, CORS, our services, the background worker) and the middleware pipeline | ASP.NET Core needs one place where the app is built and started | Everything; tests start it through `WebApplicationFactory<Program>` | Nothing would run |
| `Domain/ResourceRequest.cs` | The request entity and its life cycle: `Create`, `Approve`, `Reject`, `MarkHandedOver`, `CancelByRequester`, `CancelByProvider`, `ConfirmReceived`, `ReportNotReceived`, `Resolve`, `TryExpire`, `TryMarkUnconfirmed`; private `EnsureStatus` and `ChangeStatus` | Keeps every status rule in one place and writes every change to the history | `RequestService`, `RequestHousekeeping`, `ResourceService.CloseListingAsync`, unit tests | Rules would be scattered across services and easy to break |
| `Domain/Resource.cs` | The listing entity; `Reserve` and `Release` quantity; `RowVersion` | Quantity rules belong to the listing | `ResourceRequest`, `ResourceService` | Double-booking protection and quantity checks would be gone |
| `Domain/AppUser.cs` | The account (extends Identity's `IdentityUser`); `CanParticipate`, `IsAddressPublic`, `DisplayName` | Adds Sahyog fields (location, organisation status, blocked) to Identity's user | `AuthService`, `CurrentUser`, `AdminService`, both `ToDto` methods | No accounts |
| `Domain/Enums.cs` | `AccountType`, `OrganisationStatus`, `RequestStatus`, and helpers `IsOpen`, `SharesRequesterContact`, `NeedsAdminReview` | Named values instead of magic strings or numbers | Almost every backend file | Code would compare raw strings |
| `Domain/SehatArticle.cs` | Draft / published / replaced rules for Sahyog Sehat | Same idea as `ResourceRequest`: rules next to the data | `SehatService`, unit tests | Publishing rules would live in the service |
| `Domain/PhoneNumber.cs` | `TryNormalize`: turns any Indian mobile format into `+91XXXXXXXXXX` | One account per number no matter how it is typed | `AuthService`, `AdminService` search, `DataSeeder`, `IndianMobileAttribute` | "98765 43210" and "+91-98765-43210" would be two accounts |
| `Domain/Exceptions.cs` | `BusinessRuleException` (400/409), `NotFoundException` (404), `ForbiddenException` (403) | Services just `throw`; one handler turns them into HTTP answers | Every service; `ApiExceptionHandler` | Every controller would need try/catch code |
| `Features/<Name>/<Name>Controller.cs` | HTTP routes (`[Route("api/requests")]`, `[HttpPost("{id:int}/approve")]`) and `[Authorize]` attributes; one line per action | Maps URLs to service methods | Called by ASP.NET Core routing | The endpoint would not exist (404) |
| `Features/<Name>/<Name>Service.cs` | The use cases: who may act, load, call domain, save, build the response | Keeps controllers thin and logic testable | Controllers; `AdminService` also uses `ResourceService` | Logic would sit inside controllers |
| `Features/<Name>/<Name>Dtos.cs` | Request and response classes (DTOs) with validation attributes | Controls exactly what JSON goes in and out | Controllers, services, tests, and mirrored in `frontend/.../models.ts` | Entities would be sent directly, leaking fields like password hashes |
| `Common/CurrentUser.cs` | Who is calling: `Id`, `IsAdmin` (from the token), `GetAsync` / `GetParticipantAsync` / `CanSeeContactDetailsAsync` (from the database) | One place for "is this person logged in, blocked, verified?" | Every service | Each service would re-implement these checks |
| `Common/ApiExceptionHandler.cs` | Converts exceptions to JSON "problem details" with the right status code | Consistent, friendly error messages; hides internal errors | Registered in `Program.cs` | Errors would be 500 with no friendly message |
| `Common/Paging.cs` | `PagedResult<T>` and `ToPagedAsync` | Lists return one page plus a total | Search, My Requests, admin lists | Lists would load everything at once |
| `Infrastructure/Data/AppDbContext.cs` | The EF Core database context: tables (`DbSet`s), lengths, indexes, relationships, check constraints, enum-as-text and UTC conversions | Tells EF Core how C# classes map to SQL tables | Every service; migrations are generated from it | No database access |
| `Infrastructure/Data/Migrations/` | Generated C# files that create/alter tables | Versioned, reviewable database changes | `dotnet ef database update`, tests on startup | Tables would have to be made by hand |
| `Infrastructure/Data/DataSeeder.cs` | Inserts states, districts, categories, roles and the first admin if missing | A new database is usable at once | `Program.cs` at startup | Empty dropdowns and no admin |
| `Infrastructure/Auth/JwtTokenService.cs` | `CreateToken`: builds and signs the login token | Login must hand out a token the API can trust later | `AuthService` | Nobody could log in |
| `Infrastructure/BackgroundJobs/RequestHousekeeping.cs` | `RequestHousekeeping.RunAsync` (expire / unconfirm) and `RequestHousekeepingWorker` (runs it every hour) | Requests must change status even when nobody presses a button | `Program.cs` registers the worker; `HousekeepingTests` | Pending requests would wait forever |
| `Features/ReferenceData/LocationValidator.cs` | `EnsureValidAsync`: the district must belong to the chosen state | Shared by registration, profile and listings | `AuthService`, `ResourceService` | Mismatched state/district could be saved |

### A.2 Important frontend files

| File | What it contains | Why it exists | Used by | If it were missing |
|---|---|---|---|---|
| `src/main.ts` | `bootstrapApplication(App, appConfig)` | Angular's starting point | The browser (through `index.html`'s `<app-root>`) | Blank page |
| `app/app.config.ts` | Router, `HttpClient` with `authInterceptor`, start-up profile refresh | App-wide setup in one place | `main.ts` | No routing, no HTTP, no token on calls |
| `app/app.routes.ts` | Every page address, its component and guard; lazy loading with `loadComponent` | The map of the app | `app.config.ts` | No pages would open |
| `app/app.ts` + `app.html` | The shell: top bar, `<router-outlet>`, phone tab bar, toasts, Sehat card | Parts that are on every page | `main.ts` | No navigation or layout |
| `core/auth.service.ts` | `login`, `register`, `logout`, `refreshProfile`; the `user`, `isLoggedIn`, `isAdmin` signals; token in `localStorage` | Remembers who is logged in | Guards, interceptor, almost every page | Nobody could log in |
| `core/auth.interceptor.ts` | Adds `Authorization: Bearer <token>` to `/api/` calls; logs out on 401 | So no service has to add the token itself | `app.config.ts` | All protected calls would get 401 |
| `core/guards.ts` | `authGuard`, `adminGuard`, `guestGuard` | Sends people to login / home instead of showing a page they cannot use | `app.routes.ts` | Pages would open and then fail with API errors (still secure, just confusing) |
| `core/models.ts` | TypeScript interfaces for every JSON shape (mirror of the C# DTOs) | Type checking: a typo like `request.stauts` fails at build time | All services and components | No type safety |
| `core/resource.service.ts`, `request.service.ts`, `admin.service.ts`, `sehat.service.ts`, `reference-data.service.ts` | One method per API endpoint | Components never write URLs themselves | Pages in `features/` | Components would repeat HTTP code |
| `core/errors.ts` | `errorMessage(err)` and `fieldErrorMessages(err)` | Turns the API's problem details into text for the screen | Every page that calls the API | Raw error objects on screen |
| `shared/request-actions.ts` | The buttons under a request, exactly the API's `allowedActions`; note box and confirm questions | One component for every request button, so screens never decide the rules | Give Help incoming list, My Requests, request details | Each screen would re-implement buttons and rules |
| `shared/location-fields.ts`, `address-fields.ts`, `field-error.ts` | State/district dropdowns, the address block, the red message under a field | Reused by register, profile, listing form, search | Those forms | Copy-pasted form code |
| `i18n/en.ts`, `translation.service.ts` | All interface text and the `t` pipe | Ready for Hindi: add one more dictionary | Every template (`{{ 'nav.findHelp' \| t }}`) | Text would be hard-coded |
| `features/auth/return-url.ts` | `safeReturnUrl(url)`: the page to go back to after login or joining, only if it is inside the app | After logging in from an item page you land back on that item, and a crafted link cannot send you to another website | `login.ts`, `register.ts` | Everyone would land on the home page after logging in |
| `proxy.conf.json` | Development only: forwards `/api` from `localhost:4200` to `localhost:5213` | The app always uses relative `/api/...` URLs | `ng serve` (configured in `angular.json`) | Calls from the dev server would fail |

---

## B. Architecture and connections

### B.1 The big picture

```
 Browser
 +------------------------------------------------------------+
 | Angular app                                                |
 |  component (screen)  -> service (HTTP call)                |
 |                         -> authInterceptor (adds token)    |
 +-----------------------------|------------------------------+
                               | HTTP + JSON  (/api/...)
                               v
 +------------------------------------------------------------+
 | ASP.NET Core Web API                                       |
 |  middleware: errors, rate limit, authentication, authz     |
 |  controller  -> service  -> domain entity                  |
 |                     |                                      |
 |                     v                                      |
 |               AppDbContext (EF Core)                        |
 +-----------------------------|------------------------------+
                               | SQL
                               v
                     SQL Server database "Sahyog"
```

- **Angular** only shows screens and sends requests. It never decides a business rule.
- **The API** decides everything: who may act, what is allowed, what data is shown.
- **EF Core** turns C# objects and LINQ queries into SQL, and SQL rows back into objects.
- **SQL Server** stores the data and enforces the last line of rules (unique indexes, check constraints, rowversion).

### B.2 One real request, step by step: a giver presses "Approve"

| Step | Layer | File and function | What happens |
|---|---|---|---|
| 1 | Angular component | `shared/request-actions.ts` `start('approve')` then `run('approve')` | The button was shown because the API listed `approve` in `allowedActions`. Sets `working` so the button is disabled. |
| 2 | Angular service | `core/request.service.ts` `act(id, 'approve', null)` | `this.http.post('/api/requests/5/approve', { note })` returns an Observable; nothing is sent until someone subscribes (the component does). |
| 3 | HTTP interceptor | `core/auth.interceptor.ts` | Copies the request with `Authorization: Bearer <token>` added. |
| 4 | Dev proxy (development only) | `proxy.conf.json` | `ng serve` forwards `/api` to `http://localhost:5213`. |
| 5 | Middleware | `Program.cs` pipeline | `UseExceptionHandler` wraps everything; `UseRateLimiter`; `UseAuthentication` checks the token and fills `HttpContext.User`; `UseAuthorization` checks `[Authorize]`. |
| 6 | Controller | `Features/Requests/RequestsController.cs` `Approve(int id, ...)` | Routing matched `POST api/requests/{id:int}/approve`. One line: `requests.ApproveAsync(id, ct)`. |
| 7 | Service | `Features/Requests/RequestService.cs` `ApproveAsync` -> `ActAsProviderAsync` -> `ActAsync` | `currentUser.GetAsync` (not blocked, from the DB); loads request 5 with its listing and history; `EnsureCanView` (else 404); caller must own the listing (else 403). |
| 8 | Domain entity | `Domain/ResourceRequest.cs` `Approve` | `EnsureStatus(Pending)` (else 409); `Resource.Reserve(Quantity)` (else 409 "Only 1 left"); `ChangeStatus` adds a history row and sets status Approved. All in memory so far. |
| 9 | DbContext | `AppDbContext` via `db.SaveChangesAsync()` | EF Core noticed three changes and writes them in **one transaction**. |
| 10 | SQL Server | | `UPDATE Requests SET Status='Approved' ...`; `UPDATE Resources SET QuantityAvailable=... WHERE Id=... AND RowVersion=@old`; `INSERT INTO RequestStatusHistory ...` |

**The way back:**

| Step | File and function | What happens |
|---|---|---|
| 11 | `RequestService.GetAsync` -> `ToDto` | Reloads the request and builds a `RequestDto`: the requester's phone is now included (`SharesRequesterContact`), `allowedActions` is now `handed-over`, `cancel`. |
| 12 | ASP.NET Core | Serialises the DTO to JSON (enums as text, dates ending in `Z`), status 200. |
| 13 | `request-actions.ts` `next:` callback | Shows a toast and emits `changed` with the updated request. |
| 14 | Parent page, e.g. `incoming-requests.ts` `onChanged` | Replaces the old card in the `items` signal; Angular redraws only that part. |

**When something goes wrong:** any layer throws (`ForbiddenException`, `BusinessRuleException`, `DbUpdateConcurrencyException`...). `ApiExceptionHandler.TryHandleAsync` picks the status code and a friendly `title`. Angular's `error:` callback calls `errorMessage(err)` from `core/errors.ts`, which returns that `title`, and the page shows it.

---

## C. Feature workflows

Notation: `file` -> `function`. "FE" = frontend, "BE" = backend.

### C.1 Registration
1. FE `features/auth/register.ts` -> `chooseType()` switches required fields for organisations; `submit()` checks the form, builds a `RegisterBody`.
2. FE `core/auth.service.ts` -> `register(body)` -> `POST /api/auth/register`.
3. BE `Features/Auth/AuthController.cs` -> `Register` (rate limited by `[EnableRateLimiting(RateLimitPolicies.Auth)]`). `[ApiController]` validates `RegisterRequest` automatically: DataAnnotations, `IndianMobileAttribute`, and `ProfileFieldsBase.Validate` (organisations need a name and address). Invalid -> 400 with field errors.
4. BE `AuthService.RegisterAsync`: `PhoneNumber.TryNormalize`; `userManager.FindByNameAsync` (duplicate -> 409); `LocationValidator.EnsureValidAsync`; `EnsureEmailFreeAsync`; new `AppUser` (organisations start `Pending`); `userManager.CreateAsync(user, password)` hashes the password and inserts into `AspNetUsers`; `AddToRoleAsync(Member)`.
5. BE `CreateAuthResponseAsync` -> `JwtTokenService.CreateToken` + `ToProfileAsync` -> `{ token, expiresAt, user }`.
6. FE `auth.service.ts` `saveSession` stores it; `register.ts` shows a welcome toast and goes to `safeReturnUrl(returnUrl)`: back to the item if the person came from "Join Sahyog" on an item page, else home. Organisations always go to their profile, which shows "being checked".

### C.2 Login
1. FE `features/auth/login.ts` -> `submit()` -> `AuthService.login(phone, password)` -> `POST /api/auth/login`.
2. BE `AuthService.LoginAsync`: normalise phone; find user (unknown -> the same "wrong number or password" message); `signInManager.CheckPasswordSignInAsync(..., lockoutOnFailure: true)` (5 wrong tries -> 5 minutes locked); blocked -> 403; then token.
3. FE `saveSession`; `login.ts` navigates to `safeReturnUrl(this.returnUrl())` from `features/auth/return-url.ts` (only addresses inside the app, e.g. `/find/12`; `//evil.com` or `https://...` fall back to the home page).
4. Every later call: `auth.interceptor.ts` adds the token; `CurrentUser` re-reads the account from the database.

### C.3 Finding and filtering resources
1. FE `features/find-help/find-help.ts` -> `ngOnInit`: `FindHelpFilters.get()` gives the last search, or no location filter the first time. The "PIN code or area" panel offers an exact PIN (`searchByPin`) or state/district; `keepOneLocationMethod` clears one when the other is filled in; `browseAllLocations` removes the place but keeps words and category.
2. `runSearch` -> `load(false)` -> `core/resource.service.ts` `search(filters)` (empty filters are not sent) -> `GET /api/resources?districtId=..&page=1&pageSize=12`.
3. BE `ResourcesController.Search` (`[AllowAnonymous]`) -> `ResourceService.SearchAsync`:
   - `ListingsWithDetails()` includes owner, category, state, district;
   - base filter: active, quantity > 0, owner not blocked, organisation verified;
   - optional filters: text (`Title`/`Description` contains), category, state and district, or an exact PIN (never both: `ResourceSearchQuery.Validate` refuses it), all on the listing's own location;
   - newest first, `ToPagedAsync` (a COUNT query, then `Skip`/`Take`);
   - `ToDto(r, canSeeContacts)` removes phone and address for visitors.
4. FE fills the `results` signal; each item is a `shared/resource-card.ts`. "Show more" -> `loadMore()` -> next page appended.
5. Item page: `features/find-help/resource-details.ts` -> `GET /api/resources/{id}` -> `ResourceService.GetAsync`, which adds `pendingRequestCount` for the owner or `myOpenRequestId` for a member who already asked.

**Visitor versus member, in one table** (all decided by the server in `ResourceService.ToDto` with `CurrentUser.CanSeeContactDetailsAsync()`):

| | Visitor | Logged in, cannot take part yet (organisation waiting) | Logged-in member |
|---|---|---|---|
| Browse, search, open items | Yes | Yes | Yes |
| Item, quantity, locality, district, state, PIN, Verified badge | Yes | Yes | Yes |
| Giver's phone, Call / WhatsApp | No (`phone: null` in the JSON) | No | Yes |
| Pickup address | No | No | If the giver is an organisation or chose to share it |
| Ask for the item | No: "Log in" / "Join Sahyog", API answers 401 | No: notice, API answers 403 | Yes |

### C.4 Creating and editing a listing
1. FE `features/give-help/listing-form.ts`. New (`/give/new`): the form starts with the profile's location. Edit (`/give/:id/edit`): `loadListing(id)` -> `fill()` keeps `listing.version`.
2. `save()` -> `ResourceService.create(body)` (`POST /api/resources`) or `update(id, body)` (`PUT /api/resources/{id}`, with `version`).
3. BE `ResourceService.CreateAsync`: `GetParticipantAsync` (blocked or unverified -> 403); quantity at least 1; `ValidateAsync` (category exists, `LocationValidator`); `CopyFormToResource`; `db.Resources.Add`; `SaveChangesAsync`; controller returns 201 Created.
4. BE `ResourceService.UpdateAsync`: `GetOwnListingAsync` (not the owner -> 403); `ValidateAsync`; compares `form.Version` with `resource.RowVersion` (different -> 409 "This item changed while you were editing"); `CopyFormToResource`; save (SQL Server checks the row version again).
5. FE on 409: `changedMeanwhile` shows "Load the latest details" -> `reloadLatest()`.
6. Close / show again: `my-listings.ts` `close()` -> `POST /deactivate` -> `ResourceService.DeactivateAsync` -> `CloseListingAsync` (pending requests -> `TryRejectBecauseListingClosed`). `reopen()` -> `POST /activate` (refused if an admin hid it).

### C.5 Requesting a resource
0. A visitor sees no request form, only "Log in" / "Join Sahyog" with `?returnUrl=/find/<id>`. Even if someone calls `POST /api/requests` directly without a token, `RequestsController` has `[Authorize]`, so the API answers 401 and nothing is created.
1. FE `resource-details.ts` -> `sendRequest()` -> `core/request.service.ts` `create(resourceId, quantity, message)` -> `POST /api/requests`.
2. BE `RequestsController.Create` -> `RequestService.CreateAsync`:
   - `GetParticipantAsync`;
   - load the listing with its owner (owner cannot take part -> 404);
   - already an open request for this listing -> 409;
   - 5 pending requests already -> 400;
   - `ResourceRequest.Create` (inactive, own item, quantity rules; first history row);
   - `SaveChangesAsync`. If two identical requests race, the unique index `UX_Requests_OneOpenPerMemberPerListing` refuses one -> 409.
3. **No quantity is reserved yet.** That happens on approval.
4. FE toast, `refreshQuietly()`; the page now shows "You have asked for this item" (from `myOpenRequestId`).

### C.6 Approving and rejecting
See B.2 for approve in full. Reject:
1. FE `features/give-help/incoming-requests.ts` lists `GET /api/requests/incoming`. In `request-actions.ts`, `reject` is in `NOTE_ACTIONS`, so a note box opens first.
2. `POST /api/requests/{id}/reject { note }` -> `RequestService.RejectAsync` -> `ActAsProviderAsync` -> `ResourceRequest.Reject` (must be Pending; note optional; quantity unchanged).
3. The giver can also cancel *after* approving: `CancelAsync` -> `CancelByProvider` (reason required, quantity released).

### C.7 Handover and receipt confirmation
1. Giver: "I have given it" (`handed-over` is in `CONFIRM_ACTIONS`, so the browser asks first) -> `POST /handed-over` -> `MarkHandedOverAsync` -> `ResourceRequest.MarkHandedOver` (Approved -> HandedOver, sets `HandedOverAt`).
2. Requester: `features/my-requests/my-requests.ts` or `request-details.ts` shows "I have received it" / "I did not receive it" (from `allowedActions`).
3. Received -> `POST /received` -> `ConfirmReceivedAsync` -> `ActAsRequesterAsync` -> `ConfirmReceived` (HandedOver or Unconfirmed -> Completed).
4. Not received -> note -> `POST /not-received` -> `ReportNotReceived` -> Disputed (goes to the admin Problems list).
5. FE `my-requests.ts` `onChanged` replaces the card, then reloads the tab, so a finished request moves to "Finished" (the API decides).

### C.8 Automatic request expiry
1. `Program.cs` registers `RequestHousekeepingWorker` as a hosted service (when `BackgroundJobs:Enabled`).
2. `RequestHousekeepingWorker.ExecuteAsync`: waits 30 seconds, then every hour (`PeriodicTimer`) creates a new scope and calls `RequestHousekeeping.RunAsync`.
3. `RunAsync`: one query for up to 500 overdue requests (Pending since 14 days, or HandedOver since 7 days), oldest first; for each, `TryExpire(now)` or `TryMarkUnconfirmed(now)`; one save.
4. History rows have no user (`ChangedById = null`); `RequestService.DescribeActor` shows them as "Sahyog (automatic)".
5. No frontend part: members see the new status next time a page loads. Unconfirmed requests appear in admin Problems; Handed-over requests are **never** completed automatically.

### C.9 Admin organisation verification
1. An organisation registers -> `OrganisationStatus.Pending` -> `AppUser.CanParticipate` is false. FE `shared/account-notice.ts` shows "being checked"; BE `CurrentUser.GetParticipantAsync` refuses listing and requesting (403).
2. Admin: FE `features/admin/organisations.ts` `load()` -> `core/admin.service.ts` `users({ organisationStatus: 'Pending' })` -> `GET /api/admin/users` -> `AdminController.Users` (`[Authorize(Roles = Admin)]`) -> `AdminService.ListUsersAsync`.
3. Approve -> `window.confirm` -> `verifyOrganisation(id)` -> `POST /api/admin/users/{id}/verify-organisation` -> `AdminService.VerifyOrganisationAsync` -> `UpdateUserAsync`: `EnsureOrganisation`, status Verified, save, log -> 204.
4. Reject -> reason box -> `POST /reject-organisation { note }` -> `RejectOrganisationAsync` (reason required, stored in `OrganisationReviewNote`, shown to the organisation).
5. The organisation can act at once (the server reads the database); its screens update after its app restarts (`refreshOnStartup`).

### C.10 User blocking
1. FE `features/admin/users.ts` `startBlock()` opens the reason box; `confirmBlock()` -> confirm -> `AdminService.block(id, reason)` -> `POST /api/admin/users/{id}/block { note }`.
2. BE `AdminService.BlockUserAsync` -> `UpdateUserAsync`: reason required, cannot block yourself, `IsBlocked = true`, `BlockedReason` saved.
3. Effects, all immediate because they read the database:
   - `AuthService.LoginAsync` refuses the login (after the correct password);
   - `CurrentUser.GetAsync` answers 403 on every call with an old token;
   - `ResourceService.SearchAsync` and `GetAsync` hide that person's listings.
4. Unblock: `POST /unblock` -> `UnblockUserAsync`; the old token works again.

### C.11 Dispute resolution
1. FE `features/admin/problems.ts` `load()` -> `AdminService.requestsNeedingReview` -> `GET /api/admin/requests?needsReview=true` -> `RequestService.ListAllAsync` (Disputed + Unconfirmed).
2. "Review" -> `GET /api/requests/{id}` (admins pass `EnsureCanView`) -> history shown with `shared/request-history.ts`, including the receiver's reason.
3. The decision form only appears if `allowedActions` contains `admin-resolve`.
4. Choose outcome + reason -> confirm -> `POST /api/admin/requests/{id}/resolve { itemWasReceived, note }` -> `RequestService.AdminResolveAsync` -> `ResourceRequest.Resolve`: reason required; Completed or ClosedNotReceived. Quantity is not given back: after handover it counts as given (business rule 2).

### C.12 Sahyog Sehat article publishing
```
 [no article] --CreateDraft--> DRAFT --Publish--> FEATURED --next Publish--> REPLACED
                (admins only)          (everyone)              (kept, hidden, read-only)
```
1. FE `features/admin/sehat-editor.ts` `load()` -> `GET /api/admin/sehat` -> `SehatService.GetAdminViewAsync` -> `{ featured, draft }`.
2. "Save draft" -> `saveForm()` -> `POST /api/admin/sehat` (new) or `PUT /api/admin/sehat/{id}` (existing) -> `CreateDraftAsync` (only one draft at a time, else 409) / `UpdateAsync` -> `SehatArticle.CreateDraft` / `Edit`.
3. "Publish" -> confirm -> `saveForm()` then `switchMap` to `POST /api/admin/sehat/{id}/publish` -> `SehatService.PublishAsync`:
   - `EnsureCanPublish` (must be a draft, else 409);
   - find the currently featured article;
   - inside `CreateExecutionStrategy().ExecuteAsync`, open a transaction: `previous.StopFeaturing` + save, then `article.Publish` + save, then commit.
   - Two saves are needed because the unique index `UX_SehatArticles_OneFeatured` allows at most one `IsFeatured = 1` row at any moment.
4. FE `send()` -> toast, `SehatService.loadFeatured()` refreshes the `featured` signal, so the floating card (`shared/sehat-preview.ts`) updates at once.
5. Reading: `features/sehat/sehat-article.ts` -> `GET /api/sehat/current` (`[AllowAnonymous]`; 204 when nothing is published, which arrives as `null`). The text is plain text: `{{ }}` never runs HTML, and CSS `white-space: pre-line` keeps line breaks.

---

## D. Technology concepts

Each concept: **What** (simple meaning), **Where**, **Why**, **Alternative**, **Why ours fits**, **Example**.

### D.1 Frontend

**Angular**
- What: a framework for building single-page web apps from components, with routing, forms and HTTP built in.
- Where: everything under `frontend/src` (Angular 22).
- Why: one consistent toolkit; strong typing with TypeScript; the same structure in every screen.
- Alternative: React (a library; you pick routing, forms, HTTP yourself), Vue.
- Why ours fits: a solo project benefits from batteries included and one way of doing things.
- Example: `bootstrapApplication(App, appConfig)` in `src/main.ts`.

**TypeScript**
- What: JavaScript plus types; mistakes are caught when building, not in the user's browser.
- Where: all `.ts` files; API shapes in `core/models.ts`.
- Why: the API's JSON has many fields; types stop typos and wrong field names.
- Alternative: plain JavaScript.
- Why ours fits: models mirror the C# DTOs, so the frontend and backend agree.
- Example: `export type RequestStatus = 'Pending' | 'Approved' | ...` means only real statuses compile.

**Standalone components**
- What: a component lists its own imports; no `NgModule` files.
- Where: every component, e.g. `features/my-requests/my-requests.ts` with `imports: [RouterLink, DatePipe, TranslatePipe, StatusBadge, RequestActions]`.
- Why: each file shows everything it depends on.
- Alternative: NgModules (older Angular style).
- Why ours fits: simpler to read and explain; the current Angular default.
- Example: `shared/status-badge.ts` is a whole component in one small file.

**Signals, `computed`, `effect`**
- What: a signal is a value that tells Angular when it changes; `computed` is a value worked out from other signals; `effect` runs code when signals it reads change.
- Where: screen state everywhere (`loading`, `error`, `items`); `AuthService.user`, `isLoggedIn`, `isAdmin`; `SehatPreview.visible`; the effect in `incoming-requests.ts`.
- Why: Angular redraws only what depends on a changed signal. This app has no zone.js (it does not appear in `package.json`), so signals are how screens update.
- Alternative: plain properties with zone.js change detection; RxJS `BehaviorSubject` for state.
- Why ours fits: less code than subjects, very readable (`this.loading.set(true)`).
- Example: `readonly isAdmin = computed(() => this.user()?.isAdmin === true);` in `core/auth.service.ts`. The effect in `incoming-requests.ts` reloads the list when `?filter=` or `?resourceId=` changes; `untracked()` stops the code inside from being watched too.

**Reactive forms**
- What: the form is defined in TypeScript (controls and validators); the template only binds to it.
- Where: login, register, profile, listing form, request form, Sehat editor, search.
- Why: validation rules sit in code and can be changed at run time.
- Alternative: template-driven forms (`ngModel`). Used only for tiny note/reason boxes (`FormsModule`).
- Why ours fits: forms like register change required fields when "organisation" is chosen.
- Example: `register.ts` `chooseType()` calls `setValidators(isOrg ? Validators.required : null)` on organisation name and address.

**Dependency injection (Angular)**
- What: instead of creating services with `new`, a component asks for them and Angular supplies one shared instance.
- Where: `inject(AuthService)`, `inject(HttpClient)` in every component and service; `@Injectable({ providedIn: 'root' })` = one instance for the whole app.
- Why: shared state (the logged-in user) and easy faking in tests.
- Alternative: constructor parameters (same idea, older style), or global variables.
- Example: `private requests = inject(RequestService);` in `my-requests.ts`.

**Routing and lazy loading**
- What: maps addresses like `/requests/8` to components; lazy loading downloads a page's code only when it is opened.
- Where: `app/app.routes.ts`; `loadComponent` for My Requests, admin and Sehat pages; `withComponentInputBinding()` in `app.config.ts` passes `:id` and `?returnUrl=` straight into component inputs.
- Why: lazy loading kept the first download under the 800 kB budget (see `progress.md`).
- Alternative: load every page at start.
- Example: `readonly id = input.required({ transform: numberAttribute });` in `request-details.ts` receives `:id`.

**Guards**
- What: functions that decide whether a route may open.
- Where: `core/guards.ts` (`authGuard`, `adminGuard`, `guestGuard`).
- Why: a visitor opening `/give` goes to login and comes back afterwards (`returnUrl`).
- Alternative: check inside each page.
- Why ours fits: one place, and **not** relied on for security; the API checks again.
- Example: `adminGuard` sends members home and visitors to login.

**Interceptors**
- What: a function that sees every HTTP request and response.
- Where: `core/auth.interceptor.ts`.
- Why: add the token once instead of in every service; react to 401 in one place.
- Alternative: add headers manually in each call.
- Example: `req.clone({ setHeaders: { Authorization: \`Bearer ${token}\` } })`.

**RxJS (Observables)**
- What: a stream of values over time; `HttpClient` returns an Observable that sends the request when subscribed.
- Where: every service method; `shareReplay(1)` in `reference-data.service.ts` (download states once); `tap` in `auth.service.ts`; `switchMap` in `sehat-editor.ts` (save, then publish); `toSignal` in `sehat-preview.ts` (router events into a signal).
- Why: it is how Angular's HTTP works.
- Alternative: `fetch` with Promises.
- Why ours fits: we use only a few simple operators; screen state is kept in signals.
- Example: `this.http.post(...).pipe(tap((res) => this.saveSession(res)))`.

### D.2 Backend

**C#**
- What: a typed, object-oriented language for .NET.
- Where: all of `backend/`.
- Why: strong typing, async/await, LINQ, and the ASP.NET Core ecosystem.
- Features you will see: classes and properties; **records** for DTOs (`public record ProfileDto(...)`); **primary constructors** (`public class RequestService(AppDbContext db, CurrentUser currentUser, TimeProvider clock)`); **lambdas** (`(r, me) => r.Approve(me, Now)`); `switch` expressions (`ApiExceptionHandler`); nullable types (`string?`).
- Alternative: Java/Spring, Node.js/Express, Python/Django.

**ASP.NET Core Web API and REST**
- What: a framework for HTTP services. REST = resources at URLs (`/api/resources/5`) used with HTTP verbs (GET reads, POST creates or performs an action, PUT replaces) and status codes (200, 201, 204, 400, 401, 403, 404, 409, 429).
- Where: `Features/*/…Controller.cs`.
- Why: a separate JSON API serves the Angular app (and could serve a mobile app later).
- Alternative: server-rendered pages (MVC/Razor Pages), GraphQL.
- Note: actions like approve are `POST /api/requests/{id}/approve`. Strict REST would `PATCH` a status, but named actions are clearer and each has its own rules.
- Example: `[HttpPost("{id:int}/approve")] public Task<RequestDto> Approve(int id, CancellationToken ct) => requests.ApproveAsync(id, ct);`

**Middleware**
- What: steps every request passes through, in order.
- Where: `Program.cs` "HTTP pipeline": `UseForwardedHeaders`, `UseExceptionHandler`, `UseStatusCodePages`, `UseCors`, `UseRateLimiter`, `UseAuthentication`, `UseAuthorization`, `UseOutputCache`, then `MapControllers`.
- Why: cross-cutting work (errors, login checks) is done once for all endpoints.
- Example: if `UseAuthorization` came before `UseAuthentication`, every user would look anonymous.

**Controllers, services, DTOs**
- Controller: receives HTTP, returns a result; one line per action here.
- Service: the use case (`RequestService.CreateAsync`).
- DTO (Data Transfer Object): the exact shape of JSON in and out (`CreateRequestRequest`, `RequestDto`).
- Why DTOs: entities hold things that must never leave the server (password hash, other people's phone numbers). `ToDto` decides field by field.
- Alternative: return entities directly (leaks data, ties the API to the database shape).

**Dependency injection (ASP.NET Core) and lifetimes**
- What: `Program.cs` registers classes; ASP.NET Core creates them and passes them into constructors.
- Lifetimes in Sahyog:
  - **Scoped** (one per HTTP request): `AppDbContext`, `CurrentUser`, every service. `CurrentUser` caches the loaded user for that request only.
  - **Singleton** (one for the app): `TimeProvider.System`, the background worker.
  - (Transient, a new one every time, is not used by our own registrations.)
- Rule: a singleton must not hold a scoped service, which is why `RequestHousekeepingWorker` uses `IServiceScopeFactory.CreateAsyncScope()`.
- Example: `builder.Services.AddScoped<RequestService>();`

**async / await**
- What: while waiting for the database, the thread is freed to serve other requests.
- Where: almost every service method (`await db.SaveChangesAsync(ct)`). `CancellationToken ct` stops the work if the browser gives up.
- Alternative: blocking calls (wastes threads under load).

**Validation**
- What: rejecting bad input with clear messages.
- Where, in two levels:
  1. DataAnnotations on DTOs (`[Required]`, `[StringLength]`, `[Range]`, `[RegularExpression]`), plus the custom `IndianMobileAttribute` and `IValidatableObject` in `ProfileFieldsBase`. `[ApiController]` returns 400 with per-field errors automatically.
  2. Business checks in services and domain (`LocationValidator`, `ResourceRequest.Create`).
- The Angular form validators only help the user; the server always checks again.

**Exception handling**
- What: services `throw` a typed exception; one handler converts it.
- Where: `Domain/Exceptions.cs`, `Common/ApiExceptionHandler.cs`.
- Why: no try/catch in controllers, consistent RFC 7807 "problem details" JSON, internal details never leak (500 = generic message + log).
- Example: `BusinessRuleException(..., isConflict: true)` -> 409; SQL error 2601/2627 (duplicate key) -> 409 "This already exists".

**ASP.NET Core Identity**
- What: Microsoft's account library: users, password hashing, lockout, roles.
- Where: `AddIdentityCore<AppUser>` in `Program.cs`; `UserManager` and `SignInManager` in `AuthService`, `AdminService`, `DataSeeder`; tables `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`.
- Why: never write password hashing yourself.
- Why `AddIdentityCore` and not `AddIdentity`: we do not want cookie login, because we use JWT.
- Example: `signInManager.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true)`.

**JWT (JSON Web Token)**
- What: a signed text "entry pass" with three parts (header.payload.signature). Anyone can read the payload, but nobody can change it without the secret key.
- Where: created in `Infrastructure/Auth/JwtTokenService.cs`, checked by `AddJwtBearer` in `Program.cs`, stored and sent by `core/auth.service.ts` and `auth.interceptor.ts`.
- Contents: user id (`sub`), a unique id (`jti`), display name, roles; valid 7 days; signed with HMAC-SHA256.
- Why: the server keeps no session memory; a separate Angular app just sends a header.
- Alternative: cookie sessions (server stores the session; needs CSRF protection).
- Limits: no server-side logout; roles are trusted until the token expires (see section F).

**Background services**
- What: code that runs inside the API on a timer, not because of an HTTP call.
- Where: `RequestHousekeepingWorker : BackgroundService` in `Infrastructure/BackgroundJobs/RequestHousekeeping.cs`.
- Why: expiring and unconfirming requests needs no extra program.
- Alternative: Hangfire or Quartz (libraries), a SQL Agent job, or a cloud scheduler.
- Why ours fits: no extra library or cost; the rules stay in C# (`TryExpire`).
- Example: `using var timer = new PeriodicTimer(TimeSpan.FromHours(1));`

**TimeProvider**
- What: a replaceable clock.
- Where: injected into every service (`clock.GetUtcNow()`), registered as `TimeProvider.System`.
- Why: time rules (14 days, 7 days) can be tested.

### D.3 Database

**EF Core, DbContext and LINQ**
- What: EF Core is an ORM (object-relational mapper). `AppDbContext` represents the database; each `DbSet` is a table. LINQ is C#'s query syntax that EF Core translates into SQL.
- Where: `Infrastructure/Data/AppDbContext.cs`; queries in every service.
- Why: no hand-written SQL strings, so no SQL injection, plus compile-time checking.
- Alternative: Dapper or raw ADO.NET (faster to run, more code to write).
- Example:
  ```csharp
  // ResourceService.SearchAsync (simplified)
  query.Where(r => r.IsActive && r.DistrictId == filters.DistrictId)
       .OrderByDescending(r => r.CreatedAt)
  // becomes: SELECT ... FROM Resources WHERE IsActive = 1 AND DistrictId = @p ORDER BY CreatedAt DESC
  ```
- Things you will see:
  - `Include` loads related rows (a JOIN).
  - `AsSplitQuery` uses several simpler queries instead of one wide JOIN.
  - `AsNoTracking` is for read-only data (`SehatService`).
  - **Change tracking:** load an entity, change it in memory, `SaveChangesAsync` writes only what changed.
- Limit to remember: EF can only translate simple expressions, which is why status lists are written out in queries instead of calling `IsOpen()` (see the comment in `Domain/Enums.cs`).

**Migrations**
- What: C# files that describe each change to the database schema, applied in order.
- Where: `Infrastructure/Data/Migrations/` (`InitialCreate`, `AddSehatArticles`).
- Why: the schema is versioned in git and can be rebuilt anywhere.
- Our safety rule: generate the SQL script with `migrations script --idempotent`, check it for DROP/ALTER, and only then apply (`database.md`). Tests apply migrations to `Sahyog_Tests` automatically.

**SQL Server and relationships**
- What: Microsoft's relational database (Express edition locally, free).
- Relationships (`AppDbContext.OnModelCreating`):
  - `States` 1-* `Districts`;
  - `Resources` *-1 owner, category, state, district;
  - `Requests` *-1 `Resources` and requester;
  - `RequestStatusHistory` *-1 `Requests`.
- Deletes are `Restrict` (nothing disappears silently), except history, which is deleted with its request (`Cascade`).
- Enums stored as text (`'Pending'`) so the data is readable.

**Indexes and constraints**
- Index: like a book's index, lets SQL Server find rows without reading the whole table.
- Ours:
  - search indexes (`IsActive`, `DistrictId`, `CreatedAt`) and (`IsActive`, `StateId`, `CreatedAt`);
  - (`RequesterId`, `Status`) for My Requests.
- **Filtered unique indexes** enforce rules:
  - `UX_Requests_OneOpenPerMemberPerListing` applies only `WHERE Status IN ('Pending','Approved','HandedOver')`;
  - `UX_SehatArticles_OneFeatured` applies only `WHERE IsFeatured = 1`.
- Check constraints: `QuantityAvailable >= 0`, `Quantity > 0`.

**Transactions**
- What: several changes that succeed or fail together.
- Where:
  - every `SaveChangesAsync` is one transaction (request + listing + history);
  - `SehatService.PublishAsync` uses an explicit `BeginTransactionAsync` because it needs two saves. Since `EnableRetryOnFailure` is on, the transaction is wrapped in `CreateExecutionStrategy().ExecuteAsync`.

**RowVersion (optimistic concurrency)**
- What: SQL Server changes a `rowversion` value automatically on every update. EF Core adds `WHERE RowVersion = @old` to the UPDATE; if someone else saved first, no row matches and EF throws `DbUpdateConcurrencyException` (we answer 409).
- Where: `Resource.RowVersion`; also sent to Angular as `version` for listing edits.
- Why "optimistic": nothing is locked while people read; conflicts are detected only at save time. Good when conflicts are rare.
- Alternative: pessimistic locking (lock the row while someone works on it).
- Limit: only `Resources` has it, not `Requests` (see `architecture.md`, "Concurrency").

### D.4 Testing and deployment

**Unit tests**
- What: test one class's logic without a database or HTTP.
- Where: `backend/Sahyog.Api.Tests/Unit` (xUnit): `ResourceRequestTests`, `PhoneNumberTests`, `SehatArticleTests`, `UtcDateTimeTests`.
- Why: domain rules are plain C#, so they are fast and easy to test. This is a benefit of keeping rules in `Domain/`.

**Integration tests**
- What: start the real API in memory and call it over HTTP against a real SQL Server test database.
- Where: `Integration/` with `SahyogApiFactory : WebApplicationFactory<Program>` (which is why `Program.cs` ends with `public partial class Program;`).
- Safety: the factory switches to `Sahyog_Tests` and refuses to reset any database whose name does not end in `_Tests`.

**Frontend tests**
- What: Vitest runs component tests in a fake browser (jsdom); `HttpTestingController` fakes the API.
- Where: `*.spec.ts` files, e.g. `features/my-requests/my-requests.spec.ts`.

**Docker**
- What: packages the app and everything it needs into an image that runs the same anywhere.
- What exists: `backend/Sahyog.Api/Dockerfile`. It is a multi-stage build: the SDK image builds, the smaller runtime image runs it on port 8080 as a non-root user. It has **never been built**.
- What does not exist yet: a frontend Dockerfile, `docker-compose.yml` (web + api + db), `.env.example`, any hosting.

---

## E. Viva and interview questions

Short answer first, then "More" for a follow-up.

### Project and architecture
**Q: What is Sahyog in one sentence?**
A community app where people and organisations list spare essentials, others request them, the giver approves and hands over, the receiver confirms, and every step is recorded.

**Q: Describe your architecture.**
Angular frontend, ASP.NET Core Web API backend, SQL Server database through EF Core. The backend is one project organised by feature folders. Each feature has a controller, a service and DTOs, and the business rules live in `Domain/`.
More: it is a "modular monolith": one deployable API, but each feature is self-contained. I did not split it into four projects (Clean Architecture) because for a solo project that adds ceremony without benefit.

**Q: Why is business logic in `Domain/` and not in services?**
So each rule lives in exactly one place and can be unit tested without a database. For example, `ResourceRequest.Approve` is the only code that can approve. The service only decides *who* may call it.

**Q: How does the frontend know which buttons to show?**
The API sends `allowedActions` with every request (`RequestService.AllowedActions`). `shared/request-actions.ts` shows exactly those. The frontend never re-implements the rules, so a button can never appear that the server would refuse.

**Q: Why is there a `features`, `core` and `shared` folder in Angular?**
`core` holds one-per-app services (auth, API calls), `shared` holds small reusable components, `features` holds one folder per screen area. It is the usual Angular layout, so anyone can find things.

### Angular and TypeScript
**Q: What is a standalone component?**
A component that declares its own imports, with no NgModule. It is the current Angular default and makes every file self-explanatory.

**Q: What are signals and why use them?**
A signal is a value that notifies Angular when it changes, so only the affected part of the screen is redrawn. We keep screen state (`loading`, `error`, `items`) in signals and derive values with `computed`, e.g. `isAdmin`.

**Q: What is the difference between `computed` and `effect`?**
`computed` produces a value from other signals. `effect` performs an action when signals change. We use one effect, in `incoming-requests.ts`, to reload the list when the address's `?filter=` changes.

**Q: Why reactive forms?**
Validators are defined in code and can change at run time. For example, registering as an organisation makes the address required.

**Q: What does the interceptor do?**
It adds the login token to every `/api/` call and logs the user out if the server says 401.

**Q: Are the route guards your security?**
No. They are convenience. Anyone can change browser code, so every API endpoint checks permissions again on the server.

**Q: Why RxJS and signals together?**
`HttpClient` returns Observables, which is RxJS. We subscribe and put the result into signals for the screen. RxJS for events over time, signals for state.

### C# and ASP.NET Core
**Q: What is middleware?**
Steps every request passes through in order: error handling, rate limiting, authentication, authorization, then the controller. Order matters: authentication must come before authorization.

**Q: What is dependency injection, and what are lifetimes?**
The framework creates objects and hands them to constructors. Scoped means one per HTTP request (our services and `AppDbContext`); singleton means one for the whole app (`TimeProvider`, the background worker).

**Q: Why can't the background worker just receive `AppDbContext` in its constructor?**
The worker is a singleton that lives for days, while `AppDbContext` is scoped and meant for one short unit of work. It is not thread-safe and keeps loaded rows in memory. So the worker creates a new scope each run.

**Q: Why async/await?**
While the database works, the thread is free for other requests, so the server handles more users with the same hardware.

**Q: What is a DTO and why not return entities?**
A class describing the exact JSON. Entities contain private data such as password hashes and phone numbers. DTOs let `ToDto` include only what this viewer may see.

**Q: How are errors handled?**
Services throw typed exceptions. `ApiExceptionHandler` maps them to 400/403/404/409 with a friendly message in standard problem-details JSON. Unexpected errors are logged and the user sees a generic message.

**Q: Why `TimeProvider` instead of `DateTime.UtcNow`?**
So tests can control time. Our rules depend on 14 and 7 days.

**Q: What do the lambdas in `RequestService` do?**
`(r, me) => r.Approve(me, Now)` is a small function passed to a helper. `ActAsync` loads the request, checks access, runs the function, saves and returns the result. That way eight actions share the same load/check/save code.

### Authentication and authorization
**Q: How does login work?**
Phone and password go to `/api/auth/login`. Identity checks the hashed password, with lockout after 5 wrong tries. We refuse blocked accounts and return a JWT valid for 7 days. Angular stores it and the interceptor sends it with each call.

**Q: What is inside your JWT?**
User id, a unique token id, display name and roles, signed with HMAC-SHA256. It is signed, not encrypted: readable but not changeable.

**Q: If a user is blocked, does their old token still work?**
No. `CurrentUser.GetAsync` loads the user from the database on each call and answers 403 if they are blocked. The token only proves identity; changeable state is read fresh.

**Q: And if an admin loses the Admin role?**
Honest answer: roles are read from the token, so they would keep admin access until the token expires (up to 7 days). Today nothing removes roles, so it cannot happen yet. The fix would be to check the role in the database on admin calls. It is documented as a known point.

**Q: How does logout work?**
The token is deleted from the browser. JWTs are stateless, so the server does not keep a list. A copied token would work until it expires. Revocation (a blocklist or security stamp) is a future improvement.

**Q: Why JWT and not cookies?**
The API is a separate JSON service, and a header token is simple for Angular and works for a future mobile app. Cookies would need CSRF protection.

**Q: Why do I get 404 for someone else's request instead of 403?**
On purpose. A 403 would confirm that the request exists. 404 reveals nothing (`RequestService.EnsureCanView`).

**Q: List your authorization layers.**
Angular guards (convenience), JWT validation, `[Authorize]` attributes with roles, the database account check (blocked/verified) in `CurrentUser`, ownership checks in services, and status rules in the domain.

### Database
**Q: Main tables?**
`AspNetUsers` (accounts), `States`, `Districts`, `Categories`, `Resources` (listings), `Requests`, `RequestStatusHistory`, `SehatArticles`.

**Q: How do you stop a member asking twice for the same item?**
Twice: the service checks first, and a filtered unique index on (`ResourceId`, `RequesterId`) only for open statuses guarantees it even if two calls race.

**Q: How do you stop double-booking quantity?**
Quantity is reserved on approval in `Resource.Reserve`. `Resources` has a `rowversion`, so if two approvals save at once, the second finds the row changed and gets a 409 "try again". A check constraint also keeps quantity at 0 or above.

**Q: What are migrations?**
Versioned C# descriptions of schema changes, generated from `AppDbContext`. We review the SQL script for DROP or ALTER before applying, and never reset the real database.

**Q: Why store enums as text?**
Readable data in SSMS (`'Pending'` instead of `0`), and adding a new enum value cannot silently change the meaning of old rows.

**Q: Why the UTC converter?**
SQL Server's `datetime2` does not remember that a time is UTC, so without it the JSON had no `Z` and Indian users saw times 5.5 hours early. The converter only marks values as UTC when reading.

**Q: What is a transaction, and where do you use one explicitly?**
A group of changes that all succeed or all fail. Every `SaveChanges` is one. The explicit one is publishing a Sehat article: un-feature the old one and feature the new one, as two saves in one transaction, because the unique index allows only one featured row.

### API design
**Q: Why `POST /requests/5/approve` and not `PATCH /requests/5 { status }`?**
Each action has different rules and different allowed people. Named actions make that clear and match `allowedActions` one to one.

**Q: How do you handle large lists?**
Paging: `ToPagedAsync` returns one page plus a total (max 50 per page). Angular has "Show more".

**Q: How does Angular reach the API in development?**
The app always calls relative `/api/...`. `ng serve` forwards those to `localhost:5213` using `proxy.conf.json`.

### Security and privacy
**Q: How do you protect phone numbers?**
Filtered on the server in `ResourceService.ToDto` and `RequestService.ToDto`. Visitors never receive the giver's phone, and the giver sees the requester's phone only after approving. Hidden data is never sent, so it cannot be found in the browser.

**Q: What protects against password guessing?**
Identity lockout (5 wrong tries, 5 minutes) and a rate limit of 100 login/register calls per minute per IP.

**Q: Can a visitor get a phone number by calling the API directly, without the website?**
No. The website does not hide the number; the API never sends it. `ResourceService.ToDto` sets `phone` and `addressLine` to `null` unless the caller is a logged-in member who may take part. `VisitorPrivacyTests` read the raw JSON (also with a made-up token) and check the digits are not in it.

**Q: Can a visitor ask for an item?**
No. The page shows "Log in" / "Join Sahyog" instead of the form, and the API's `RequestsController` has `[Authorize]`, so a direct `POST /api/requests` gets 401. After logging in, `returnUrl` brings them back to the item.

**Q: Why doesn't Find Help use my profile location?**
Your profile address is about you, not about where you want to look; people often need help from a neighbouring area, and an admin's address says nothing about a search. So Find Help starts with all locations, and each listing is found by its own pickup location.

**Q: How does PIN search work? Does it find nearby items?**
It is an exact match on the listing's PIN (`r.PinCode == pin`), not "nearby": 226024 does not include 226016, even in the same city. There is no GPS or distance calculation. PIN and state/district are two separate ways to choose a place; the page clears one when you fill in the other, and the API refuses both together (400).

**Q: SQL injection?**
EF Core sends parameters, never pasted strings.

**Q: Cross-site scripting (XSS)?**
Angular escapes all text in `{{ }}`, and the app never uses `innerHTML`. Sehat articles are plain text on purpose.

**Q: Any security point you would review?**
Two:
1. The forwarded-header settings trust `X-Forwarded-For` from anyone, so if the API were reachable directly, the login rate limit could be dodged. The fix is to trust only the proxy's network once Docker is set up.
2. Roles are read from the token (see above).

Both are documented in `architecture.md`.

### Testing
**Q: How did you test?**
- Backend: unit tests for the domain rules, and integration tests that run the real API against a separate `Sahyog_Tests` database.
- Frontend: component tests with Vitest that fake the API.
- Manual: browser checks against a checklist, and read-only checks on the real local data.
- Latest run (2026-12-09): 87 backend and 82 frontend tests pass; production build about 792 kB.

**Q: How do you make sure tests never wipe real data?**
`SahyogApiFactory` replaces the connection string with `Sahyog_Tests` and refuses to reset any database whose name does not end in `_Tests`.

**Q: What is not tested?**
Two simultaneous actions on the same request, and anything about Docker deployment.

### Performance and concurrency
**Q: Is it fast enough?**
For Version 1, yes: searches use indexes on location and date, lists are paged, reference data is cached (output cache on the server, `shareReplay` in Angular), and pages are lazy-loaded.
More: text search uses `LIKE '%word%'`, which cannot use an index. Full-text search would be the next step at larger scale.

**Q: What is optimistic concurrency?**
Don't lock; detect conflicts at save time with a version value (our `RowVersion`), and ask the user to retry. It is good when conflicts are rare.

**Q: Where can concurrency still go wrong?**
Request rows have no rowversion. Two actions on the same request that don't change quantity can both save, and the last one wins. The 5-pending limit is a check-then-insert. All of these are tiny windows, and documented.

### Docker and deployment
**Q: Is it deployed?**
Not yet. The API Dockerfile is written (multi-stage, non-root, port 8080) but has not been built, because Docker is not installed on my machine. Docker Compose, the frontend image and hosting are the next step.

**Q: What would the Docker setup look like?**
Three containers:
- `web`: the built Angular app served by a small web server that forwards `/api` to the API;
- `api`: our Dockerfile;
- `db`: SQL Server.

Secrets come from environment variables in a `.env` file that is never committed. The API would apply migrations on start (`Database__ApplyMigrationsOnStartup=true`) because that database starts empty.

**Q: Why a multi-stage Dockerfile?**
The big SDK image is only used to build; the final image contains only the runtime and our compiled app. That makes it smaller and safer.

---

## F. Limitations and future improvements

Honest answers for "what is missing?":

| Area | Today | Future improvement |
|---|---|---|
| Deployment | API Dockerfile written, never built; no Compose, frontend image or public URL | Write `docker-compose.yml`, frontend Dockerfile, `.env.example`; pick free hosting; HTTPS through the host's proxy |
| Admin screens | Password reset, hide listing, admin cancel and all-requests list exist only in the API | Add screens (the API and tests are ready) |
| Logout / tokens | No server-side logout or revocation; 7-day tokens; no refresh tokens | Shorter tokens with refresh tokens, or a security stamp check |
| Roles | Admin role trusted from the token | Check the role in the database on admin calls |
| Forwarded headers | Trusted from any caller | Trust only the proxy's network once it exists |
| Concurrency | Request rows have no rowversion; 5-pending limit can race | Add `RowVersion` to `Requests` (needs a migration and approval) |
| Profile freshness | Admin changes reach the screens after an app restart | Refresh the profile on focus or after a 403 |
| Expired token in an open app | Looks logged in until reload | Log out when the saved expiry passes |
| Search | `LIKE` text search | SQL Server full-text search |
| Background job | Assumes one API instance; up to 1 hour late | A distributed lock if scaled out |
| Verification | No SMS OTP; phone numbers not verified | OTP (the `PhoneNumberConfirmed` field is ready) |
| Language | English only | Hindi: add a second dictionary next to `i18n/en.ts` |
| Maps, photos | Not built (latitude/longitude columns exist, unused) | Map view, listing photos |
| Password reset | Only by an admin | Self-service reset by email or SMS |
| Districts | Hand-updated 2019 dataset | Import the official LGD directory |
| CI/CD | None | Run tests and build images on every push |
| Registration | Says "already registered" for a known number, so someone could check whether a number uses Sahyog | Usual for sign-up; could answer more vaguely and confirm by SMS once OTP exists |
| Location search | Exact PIN or state/district only; no "near me" | Maps and distance search (the latitude/longitude columns exist) |

A good way to say it in the viva: "Version 1 focuses on a correct, private and transparent core flow. Everything above is written down in `docs/`, and most of it was designed for: the fields, the dictionary and the API endpoints are already in place."
