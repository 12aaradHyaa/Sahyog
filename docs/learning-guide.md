# Sahyog learning guide

This guide teaches how **this** project works, chapter by chapter, for someone new to Angular, C#, ASP.NET Core, Entity Framework Core and SQL Server. Every concept is explained the same way:

- **In simple words**: what the idea means.
- **In Sahyog**: where it is used, with the file names.
- **Example**: a few lines from the real code.
- **Why this way**: the reason for the choice (and the usual alternative).
- **Viva**: questions a judge may ask, with short answers you can say out loud.

Only things the project really uses are described. Docker is built and tested locally; public hosting is not done yet (Chapter 10).

**How to study (about one chapter per sitting)**
1. Chapter 1 and 2: what Sahyog is and how the three parts talk to each other.
2. Chapter 3: open the named files in your editor next to this guide.
3. Chapters 4 to 7: the concepts, one at a time. After each one, find the example in the code ("Go to definition" in the editor).
4. Chapter 8: follow one workflow from the button to the database and back.
5. Chapters 9 to 12: testing, deployment plans, limitations and a final question round. Practise the answers out loud.

Other documents go deeper on one topic: `requirements.md` (rules), `architecture.md` (layers, security, concurrency), `database.md` (tables), `api.md` (endpoints), `testing.md` (tests and checks), `demo-guide.md` (the evaluator demo).

**Chapters**
1. Sahyog in five minutes
2. How the frontend, API and database talk
3. Project structure and key files
4. Frontend concepts (Angular)
5. Backend concepts (C# and ASP.NET Core)
6. Database concepts (SQL Server and EF Core)
7. Security: login, permissions and privacy
8. Business workflows step by step
9. Testing
10. Docker and deployment
11. Limitations and future improvements
12. Quick viva revision

---

## 1. Sahyog in five minutes

Sahyog is a community resource sharing web app. People and organisations **give** spare essentials (Give Help), others **find** and **ask** for them (Find Help), the giver approves and hands the item over, and the receiver confirms. Every step is written to a history. Admins verify organisations and decide problems.

| Who | Can do |
|---|---|
| Visitor (not logged in) | Browse and search listings, open a listing, read Sahyog Sehat. No phone numbers or addresses, cannot ask for items. |
| Member (individual) | Everything a visitor can, plus see givers' phone numbers, give items, ask for items, follow their requests. |
| Organisation | Like a member, but only after an admin verifies it. Gets a "Verified" badge. |
| Admin | Verify or reject organisations, block users, decide problems, publish Sahyog Sehat. |

**The core flow:** ask -> the giver approves (quantity is reserved) -> the giver hands over -> the receiver confirms (Completed) or reports a problem (an admin decides).

| Part | Status |
|---|---|
| Angular frontend, ASP.NET Core API, SQL Server database, all features above | Built and tested (87 backend tests, 82 frontend tests) |
| Docker images, Docker Compose | Done, tested locally (Chapter 10) |
| Public URL | Cloudflare Quick Tunnel from the laptop, ready; public only while the tunnel runs (Chapter 10) |

---

## 2. How the frontend, API and database talk

### 2.1 The big picture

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
 |               AppDbContext (EF Core)                       |
 +-----------------------------|------------------------------+
                               | SQL
                               v
                     SQL Server database "Sahyog"
```

- **Angular** only shows screens and sends requests. It never decides a business rule.
- **The API** decides everything: who may act, what is allowed, what data is shown.
- **EF Core** turns C# objects and LINQ queries into SQL, and SQL rows back into objects.
- **SQL Server** stores the data and enforces the last line of rules (unique indexes, check constraints, rowversion).

In development, Angular runs on `localhost:4200` (`npm start`) and the API on `localhost:5213`. The app always calls relative addresses like `/api/resources`; `frontend/proxy.conf.json` tells the Angular dev server to forward them to the API.

### 2.2 One real request, step by step: a giver presses "Approve"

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

**Viva**
- *Q: Describe your architecture.* Angular frontend, ASP.NET Core Web API backend, SQL Server database through EF Core. The backend is one project organised by feature folders; each feature has a controller, a service and DTOs, and the business rules live in `Domain/`. It is a "modular monolith": one deployable API, each feature self-contained. Four separate projects (Clean Architecture) would add ceremony without benefit for a solo project.
- *Q: How does the frontend know which buttons to show?* The API sends `allowedActions` with every request (`RequestService.AllowedActions`), and `shared/request-actions.ts` shows exactly those. The frontend never re-implements the rules, so it cannot show a button the server would refuse.
- *Q: How does Angular reach the API in development?* It always calls relative `/api/...` addresses; `ng serve` forwards them to `localhost:5213` using `proxy.conf.json`.

---

## 3. Project structure and key files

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
      Dockerfile                recipe for the Docker image of the API
    Sahyog.Api.Tests/
      Unit/                     tests of the domain rules, no database
      Integration/              tests through real HTTP calls and a test database
  frontend/
    proxy.conf.json             development: forwards /api calls to the API
    src/main.ts                 Angular starts here
    src/styles.css              Sahyog colours and phone-friendly sizes on top of Bootstrap
    src/app/
      core/                     one-per-app services: auth, API calls, guards, models
      shared/                   small reusable components and pipes
      features/                 one folder per screen area
      i18n/                     all interface text (English) and the translate pipe
  docs/                         this guide and the other documents
```

**The one rule behind the backend folders:** a *controller* receives the HTTP call, a *service* checks **who** may act and loads/saves data, and a *domain class* decides **whether** the action is allowed by the business rules. You can see this in every feature.

### 3.1 Important backend files

| File | What it contains | Why it exists | If it were missing |
|---|---|---|---|
| `Program.cs` | Registration of every service (database, Identity, JWT, rate limiting, CORS, our services, the background worker) and the middleware pipeline | ASP.NET Core needs one place where the app is built and started | Nothing would run |
| `Domain/ResourceRequest.cs` | The request and its life cycle: `Create`, `Approve`, `Reject`, `MarkHandedOver`, `CancelByRequester`, `CancelByProvider`, `ConfirmReceived`, `ReportNotReceived`, `Resolve`, `TryExpire`, `TryMarkUnconfirmed`; private `EnsureStatus` and `ChangeStatus` | Every status rule in one place; every change written to the history | Rules would be scattered and easy to break |
| `Domain/Resource.cs` | The listing; `Reserve` and `Release` quantity; `RowVersion` | Quantity rules belong to the listing | No double-booking protection |
| `Domain/AppUser.cs` | The account (extends Identity's `IdentityUser`); `CanParticipate`, `IsAddressPublic`, `DisplayName` | Adds Sahyog fields (location, organisation status, blocked) to Identity's user | No accounts |
| `Domain/Enums.cs` | `AccountType`, `OrganisationStatus`, `RequestStatus`; helpers `IsOpen`, `SharesRequesterContact`, `NeedsAdminReview` | Named values instead of magic strings | Code would compare raw strings |
| `Domain/SehatArticle.cs` | Draft / published / replaced rules for Sahyog Sehat | Rules next to the data | Publishing rules would live in the service |
| `Domain/PhoneNumber.cs` | `TryNormalize`: any Indian mobile format -> `+91XXXXXXXXXX` | One account per number however it is typed | "98765 43210" and "+91-98765-43210" would be two accounts |
| `Domain/Exceptions.cs` | `BusinessRuleException` (400/409), `NotFoundException` (404), `ForbiddenException` (403) | Services just `throw`; one handler answers | try/catch in every controller |
| `Features/<Name>/<Name>Controller.cs` | Routes (`[Route("api/requests")]`, `[HttpPost("{id:int}/approve")]`) and `[Authorize]`; one line per action | Maps URLs to service methods | The endpoint would not exist |
| `Features/<Name>/<Name>Service.cs` | The use cases: who may act, load, call the domain, save, build the response | Thin controllers, testable logic | Logic inside controllers |
| `Features/<Name>/<Name>Dtos.cs` | Request and response classes with validation attributes | Controls exactly what JSON goes in and out | Entities sent directly, leaking fields |
| `Common/CurrentUser.cs` | Who is calling: `Id`, `IsAdmin` (from the token), `GetAsync` / `GetParticipantAsync` / `CanSeeContactDetailsAsync` (from the database) | One place for "logged in, blocked, verified?" | Each service would repeat the checks |
| `Common/ApiExceptionHandler.cs` | Exceptions -> JSON "problem details" with the right status code | Friendly, consistent errors; internal details hidden | 500 with no friendly message |
| `Common/Paging.cs` | `PagedResult<T>` and `ToPagedAsync` (at most 50 per page) | Lists return one page plus a total | Lists would load everything |
| `Infrastructure/Data/AppDbContext.cs` | Tables (`DbSet`s), lengths, keys, indexes, relationships, check constraints, enum-as-text and UTC conversions | Tells EF Core how C# maps to SQL | No database access |
| `Infrastructure/Data/Migrations/` | `InitialCreate`, `AddSehatArticles` | Versioned, reviewable database changes | Tables made by hand |
| `Infrastructure/Data/DataSeeder.cs` | States, districts, categories, roles and the first admin, if missing | A new database is usable at once | Empty dropdowns, no admin |
| `Infrastructure/Auth/JwtTokenService.cs` | `CreateToken`: builds and signs the login token | The API must trust tokens it issued | Nobody could log in |
| `Infrastructure/BackgroundJobs/RequestHousekeeping.cs` | `RunAsync` (expire / unconfirm) and `RequestHousekeepingWorker` (every hour) | Statuses must change even when nobody presses a button | Pending requests would wait forever |
| `Features/ReferenceData/LocationValidator.cs` | The district must belong to the chosen state | Shared by registration, profile and listings | Mismatched state/district saved |

### 3.2 Important frontend files

| File | What it contains | Why it exists | If it were missing |
|---|---|---|---|
| `src/main.ts` | `bootstrapApplication(App, appConfig)` | Angular's starting point | Blank page |
| `app/app.config.ts` | Router, `HttpClient` with `authInterceptor`, start-up profile refresh | App-wide setup in one place | No routing, no HTTP, no token |
| `app/app.routes.ts` | Every page address, its component and guard; lazy loading | The map of the app | No pages would open |
| `app/app.ts` + `app.html` | The shell: top bar, `<router-outlet>`, bottom tab bar, toasts, Sehat card | Parts on every page | No navigation |
| `core/auth.service.ts` | `login`, `register`, `logout`, `refreshProfile`; `user`, `isLoggedIn`, `isAdmin` signals; token in `localStorage` | Remembers who is logged in | Nobody could log in |
| `core/auth.interceptor.ts` | Adds the token to `/api/` calls; logs out on 401 | No service adds the token itself | All protected calls get 401 |
| `core/guards.ts` | `authGuard`, `adminGuard`, `guestGuard` | Sends people to login / home instead of a page they cannot use | Pages would open, then fail (still secure) |
| `core/models.ts` | TypeScript interfaces for every JSON shape (mirror of the C# DTOs) | A typo like `request.stauts` fails at build time | No type safety |
| `core/resource.service.ts`, `request.service.ts`, `admin.service.ts`, `sehat.service.ts`, `reference-data.service.ts` | One method per API endpoint | Components never write URLs | Repeated HTTP code |
| `core/errors.ts` | `errorMessage(err)`, `fieldErrorMessages(err)` | API problem details -> text on screen | Raw error objects |
| `shared/request-actions.ts` | The buttons under a request: exactly the API's `allowedActions` | Screens never decide the rules | Each screen re-implements buttons |
| `shared/location-fields.ts`, `address-fields.ts`, `field-error.ts` | State/district dropdowns, address block, red message under a field | Reused by register, profile, listing form, search | Copy-pasted form code |
| `i18n/en.ts`, `translation.service.ts` | All interface text and the `t` pipe | Ready for Hindi | Hard-coded text |
| `features/auth/return-url.ts` | `safeReturnUrl(url)` | Back to the item after login; a crafted link cannot send you to another website | Everyone lands on home |
| `proxy.conf.json` | Development only: `/api` from `localhost:4200` to `localhost:5213` | The app always uses relative URLs | Dev calls would fail |

**Viva**
- *Q: Why `features`, `core` and `shared` folders in Angular?* `core` holds one-per-app services (auth, API calls), `shared` small reusable components, `features` one folder per screen area. It is the usual Angular layout, so anyone can find things.
- *Q: Why is business logic in `Domain/` and not in services?* So each rule lives in exactly one place and can be unit tested without a database. `ResourceRequest.Approve` is the only code that can approve; the service only decides *who* may call it.

---

## 4. Frontend concepts (Angular)

### 4.1 Angular and standalone components

**In simple words:** Angular is a framework for single-page apps: the browser loads the app once, then screens change without reloading the page. A screen is built from **components**: a TypeScript class (data and actions) plus an HTML template (what is shown). A *standalone* component lists its own imports; there are no `NgModule` files.

**In Sahyog:** every screen and building block, e.g. `features/find-help/find-help.ts` + `find-help.html`, `shared/status-badge.ts`. Inputs pass data from a parent (`input()`), outputs send events up (`output()`), e.g. `request-actions` emits `changed` with the updated request.

**Example**
```ts
@Component({
  selector: 'app-resource-details',
  imports: [ReactiveFormsModule, RouterLink, DatePipe, TranslatePipe, PhonePipe, AccountNotice],
  templateUrl: './resource-details.html',
})
export class ResourceDetails implements OnInit {
  readonly id = input.required({ transform: numberAttribute }); // from /find/:id
  ...
}
```

**Why this way:** each file shows everything it depends on, and it is the current Angular default (Angular 22). Alternative: NgModules (older style), or React/Vue. A solo project benefits from Angular's "batteries included" (routing, forms, HTTP) and one way of doing things.

**Viva**
- *Q: What is a standalone component?* A component that declares its own imports, with no NgModule. It makes every file self-explanatory.
- *Q: What is a single-page app?* The browser downloads the app once; moving between pages only swaps components and loads data as JSON, which feels fast.

### 4.2 TypeScript and interfaces

**In simple words:** TypeScript is JavaScript with types. An **interface** describes the shape of an object. Mistakes are caught when building, not in the user's browser.

**In Sahyog:** `core/models.ts` has an interface for every JSON shape the API sends, mirroring the C# DTOs (`Resource`, `MyRequest`, `Profile`, `PagedResult<T>`).

**Example**
```ts
export type RequestStatus = 'Pending' | 'Approved' | 'Rejected' | ...; // only real statuses compile
this.http.get<PagedResult<Resource>>('/api/resources', { params })     // the result is typed
```

**Why this way:** the API returns many fields; types stop typos (`quantityAvaliable`) and wrong field names. Alternative: plain JavaScript.

**Viva**
- *Q: Do the TypeScript types protect the server?* No, they only help us write correct frontend code. The server validates everything again.

### 4.3 Routing, lazy loading and route guards

**In simple words:** the router maps an address such as `/requests/8` to a component. Lazy loading downloads a page's code only when it is first opened. A guard is a function that decides whether a route may open.

**In Sahyog:**
- `app/app.routes.ts`: every route; `loadComponent` for My Requests, admin and Sehat pages.
- `app.config.ts`: `withComponentInputBinding()` passes `:id` and `?returnUrl=` straight into component inputs.
- `core/guards.ts`: `authGuard` (logged in, else login with `returnUrl`), `adminGuard` (visitors -> login, members -> home), `guestGuard` (logged-in people do not see login/register).

**Example**
```ts
{ path: 'give', component: MyListings, canActivate: [authGuard], title: 'Give Help - Sahyog' },
{ path: 'requests/:id', loadComponent: () => import('./features/my-requests/request-details').then((m) => m.RequestDetails), canActivate: [authGuard] },
```

**Why this way:** lazy loading kept the first download under the 800 kB target. Guards spare people from screens they cannot use. **Guards are not security**: browser code can be changed, so the API checks every permission again.

**Viva**
- *Q: Are the route guards your security?* No. They are convenience. Every API endpoint checks permissions on the server.
- *Q: How does "log in and come back" work?* A guard or the item page adds `?returnUrl=/find/12`. After login, `safeReturnUrl` (`features/auth/return-url.ts`) accepts only addresses inside the app (starting with one `/`), so a crafted link cannot send you to another website.

### 4.4 Services and dependency injection (Angular)

**In simple words:** a service is a class with shared logic (calling the API, remembering the user). Dependency injection (DI) means a component asks for a service with `inject(...)` instead of creating it with `new`; Angular hands out one shared instance.

**In Sahyog:** `@Injectable({ providedIn: 'root' })` services in `core/` (one instance for the whole app). Components ask for them: `private requests = inject(RequestService);`.

**Why this way:** shared state (the logged-in user) lives in one place, and tests can replace a service or the HTTP layer with a fake. Alternative: constructor parameters (same idea, older style) or global variables.

**Viva**
- *Q: Why is `AuthService` a singleton?* Every page must see the same logged-in user; `providedIn: 'root'` gives one instance.

### 4.5 Signals and reactive screen updates

**In simple words:** a signal is a value that tells Angular when it changes. `computed` is a value worked out from other signals. `effect` runs code when signals it reads change. Angular redraws only the parts of the screen that use a changed signal.

**In Sahyog:** screen state everywhere (`loading`, `error`, `items`, `resource`); `AuthService.user`, `isLoggedIn`, `isAdmin`; `SehatPreview.visible`; one `effect` in `incoming-requests.ts` that reloads the list when `?filter=` or `?resourceId=` changes (`untracked()` stops the code inside from being watched too). The app has no zone.js (it is not in `package.json`), so signals are how screens update.

**Example**
```ts
readonly user = signal<Profile | null>(null);
readonly isAdmin = computed(() => this.user()?.isAdmin === true);
this.loading.set(true);  // the spinner appears; set(false) hides it
```

**Why this way:** less code than RxJS subjects and very readable. Alternative: plain properties with zone.js, or `BehaviorSubject`.

**Viva**
- *Q: What are signals and why use them?* Values that notify Angular when they change, so only the affected part of the screen is redrawn.
- *Q: `computed` vs `effect`?* `computed` produces a value; `effect` performs an action. We use one effect, to reload a list when the address changes.

### 4.6 Reactive forms and validation

**In simple words:** a reactive form is defined in TypeScript (controls and validators); the template only binds to it. Validators give instant messages ("Please enter a valid 10-digit mobile number").

**In Sahyog:** login, register, profile, listing form, request form, Sehat editor, Find Help search. `shared/field-error.ts` shows the message under a field: the server's message first, else ours. Tiny note boxes use `ngModel` (template-driven).

**Example** (`features/auth/register.ts`): choosing "organisation" makes name and address required at run time:
```ts
this.form.controls.organisationName.setValidators(isOrg ? Validators.required : null);
```
`find-help.ts` uses `valueChanges` so typing a PIN clears the state and district (`keepOneLocationMethod`).

**Why this way:** rules sit in code and can change at run time. **Frontend validation only helps the user**; the API validates again (Chapter 5.5).

**Viva**
- *Q: Why reactive forms?* Validators are in code and can change while the form is open, e.g. registering as an organisation makes the address required.

### 4.7 HttpClient and API communication

**In simple words:** `HttpClient` is Angular's tool for calling the API. It sends JSON and returns the answer as a typed Observable.

**In Sahyog:** one service per area in `core/` with one method per endpoint. Components never write URLs. Errors are turned into friendly text by `core/errors.ts`.

**Example** (`core/resource.service.ts`): empty filters are not sent.
```ts
let params = new HttpParams();
// ... add search, categoryId, stateId, districtId or pinCode only when filled in
return this.http.get<PagedResult<Resource>>('/api/resources', { params });
```

**Viva**
- *Q: What happens if the API is down?* The error callback runs; `errorMessage` shows "Cannot reach Sahyog right now" (for 502/503/504 or no connection) and pages offer "Try again".

### 4.8 Observables and asynchronous work (RxJS)

**In simple words:** an Observable is a stream of values over time. `HttpClient` returns an Observable that sends the request only when someone subscribes. Operators transform streams.

**In Sahyog:** every service method; `subscribe({ next, error })` in components; `tap` in `auth.service.ts` (save the session after login); `shareReplay(1)` in `reference-data.service.ts` (download the state list once and share it); `switchMap` in `sehat-editor.ts` (save, then publish); `combineLatest` in `find-help.ts` (state and district names together); `toSignal` in `sehat-preview.ts` (router events into a signal).

**Example**
```ts
login(phone: string, password: string): Observable<AuthResponse> {
  return this.http.post<AuthResponse>('/api/auth/login', { phone, password })
    .pipe(tap((res) => this.saveSession(res)));
}
```

**Why this way:** it is how Angular's HTTP works. We keep RxJS to a few operators and hold screen state in signals.

**Viva**
- *Q: Why RxJS and signals together?* RxJS for things that happen over time (HTTP answers, router events), signals for the current state the screen shows.

### 4.9 HTTP interceptor

**In simple words:** a function that sees every HTTP request and response, like a checkpoint.

**In Sahyog:** `core/auth.interceptor.ts`, registered in `app.config.ts` with `withInterceptors([authInterceptor])`. It adds the token to our own `/api/` calls only, and logs out when the API answers 401 to a call that carried a token. A 403 (blocked, not verified, not admin) does **not** log out; the page shows the message.

**Example**
```ts
req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
```

**Viva**
- *Q: Why an interceptor?* So no service has to remember to add the token, and 401 is handled in one place.

### 4.10 JWT handling and localStorage (browser side)

**In simple words:** after login the API gives a token (a signed "entry pass", Chapter 7.2). The browser keeps it in `localStorage`, a small storage area that survives page reloads.

**In Sahyog:** `core/auth.service.ts` `saveSession` stores `sahyog.token`, `sahyog.expiresAt` and `sahyog.user`; `restoreSession` reads them at start and drops an expired login; the `token` getter stops sending a token whose expiry has passed; `logout()` removes the three entries. At start-up `refreshOnStartup()` calls `GET /api/me` to refresh the profile (for example after an admin verified an organisation).

**Why this way:** simple, works with a separate API. Weakness: page scripts can read `localStorage`, so cross-site scripting must be prevented (Angular escapes all text; the app never uses `innerHTML`). Logout only deletes the browser copy; the server cannot cancel a token (Chapter 11).

**Viva**
- *Q: Where is the token kept, and is that safe?* In `localStorage`. It is safe as long as no attacker script runs on the page; Angular's escaping and plain-text Sehat articles reduce that risk. An httpOnly cookie would hide it from scripts but needs CSRF protection.

### 4.11 Bootstrap 5 and responsive design

**In simple words:** Bootstrap is a CSS library with ready-made styles (buttons, cards, forms, alerts) and a 12-column **grid**. *Responsive* means the layout adapts to the screen width using **breakpoints**: `sm` 576 px, `md` 768 px, `lg` 992 px, `xl` 1200 px.

**In Sahyog:**
- Only Bootstrap's CSS and Bootstrap Icons are loaded (`angular.json`); there is no Bootstrap JavaScript. Confirmations use the browser's `confirm()`, and expanding parts are plain Angular `@if`.
- `src/styles.css` adds Sahyog's colours, a 17 px base font (easier to read on phones) and the shared layout rules.
- Find Help results: `col-12 col-md-6 col-lg-4` = one card per row on phones, two on tablets, three on computers.
- Category chips scroll sideways on small screens instead of wrapping (`.chips` with `overflow-x: auto` in `find-help.ts`).
- **Below 992 px (phones and tablets)** the app shows a bottom tab bar (`.bottom-nav` in `app.html`) like messaging apps; from 992 px the links move to the top bar. The Sehat card and pop-up messages sit just above the tab bar, and pages get extra bottom space so nothing is hidden behind it.
- `index.html` has `<meta name="viewport" content="width=device-width, initial-scale=1">`, so phones use their real width.

**Example**
```html
<div class="row g-3">
  <div class="col-12 col-md-6 col-lg-4"> <app-resource-card ... /> </div>
</div>
<nav class="bottom-nav d-lg-none"> ... </nav>   <!-- hidden from 992px -->
```

**How it was checked:** on 2026-12-09 every route (31 screens, including opened panels and forms) was opened in headless Edge at 320, 375, 430, 768, 1024, 1280 and 1440 px, measuring sideways scrolling, elements outside the screen, tap targets under 36 px and the Sehat card overlapping the tab bar (see `testing.md`). The fixes were small CSS changes, not a redesign.

**Why this way:** mobile-first users (many people use only a phone); Bootstrap is free and well known. Alternative: writing all CSS by hand, or a component library such as Angular Material.

**Viva**
- *Q: How did you make it work on phones?* Bootstrap's grid and breakpoints, a bottom tab bar below 992 px, large buttons, a readable font size, and a check of every page at seven widths.
- *Q: Why a bottom tab bar?* Thumbs reach the bottom of a phone easily, and the five main areas fit there; the top bar would wrap on small screens.

### 4.12 Translation pipe (internationalisation)

**In simple words:** all interface text lives in one dictionary, and templates ask for text by key. Adding a language means adding one more dictionary.

**In Sahyog:** `i18n/en.ts` (English, Version 1) and `i18n/translation.service.ts` with `TranslationService.t(key, params)` and the `t` pipe. A missing key shows the key itself, so it is easy to spot.

**Example**
```html
{{ 'nav.findHelp' | t }}                                   <!-- Find Help -->
{{ 'find.showingPin' | t: { pin: pin } }}                  <!-- Showing items with PIN code 226024 -->
```

**Why this way:** Hindi is planned, and one simple pipe is easier to explain than a translation library. Alternative: Angular's built-in i18n or ngx-translate.

**Viva**
- *Q: How would you add Hindi?* Add `hi.ts` with the same keys and let `TranslationService` choose the dictionary. Templates do not change.

---

## 5. Backend concepts (C# and ASP.NET Core)

### 5.1 C# fundamentals used in the project

**In simple words:** C# is a typed, object-oriented language for .NET. You will see:
- **classes and properties**: `public int QuantityAvailable { get; set; }`;
- **records** for DTOs: `public record ProfileDto(...)` (short, read-only data classes);
- **primary constructors**: `public class RequestService(AppDbContext db, CurrentUser currentUser, TimeProvider clock)`;
- **nullable types**: `string?` may be null, `string` may not;
- **enums**: `RequestStatus.Pending`;
- **lambdas**: `(r, me) => r.Approve(me, Now)`, a small function passed as a value;
- **LINQ**: `.Where(r => r.IsActive).OrderByDescending(r => r.CreatedAt)`;
- **`switch` expressions**: `ApiExceptionHandler` maps exception types to status codes;
- **`async` / `await`** (5.7) and **exceptions** (5.6).

**Viva**
- *Q: What do the lambdas in `RequestService` do?* `ActAsync` loads the request, checks access, runs the lambda (e.g. `r.Approve(me, Now)`), saves and returns the result, so eight actions share the same load/check/save code.

### 5.2 ASP.NET Core Web API, REST and HTTP status codes

**In simple words:** ASP.NET Core is Microsoft's framework for web servers. A Web API answers HTTP requests with JSON. REST means resources at addresses (`/api/resources/5`) used with verbs: GET reads, POST creates or performs an action, PUT replaces.

**In Sahyog:** controllers in `Features/*/…Controller.cs`. Actions like approve are `POST /api/requests/{id}/approve` (clearer than "PATCH the status", because each action has its own rules). All endpoints are listed in `api.md`.

| Code | Meaning | Sahyog example |
|---|---|---|
| 200 OK | Success with data | Search results, a request after approval |
| 201 Created | Something new was made | `POST /api/resources`, `POST /api/requests` |
| 204 No Content | Success, nothing to return | Verify organisation; `GET /api/sehat/current` when nothing is published |
| 400 Bad Request | Invalid input | Wrong PIN format; PIN together with state; asking for more than available |
| 401 Unauthorized | Not logged in, or the token is invalid/expired | A visitor calling `POST /api/requests` |
| 403 Forbidden | Logged in but not allowed | Blocked user, organisation not verified, a member calling an admin endpoint |
| 404 Not Found | Does not exist (or you may not know it exists) | Someone else's request |
| 409 Conflict | Clashes with the current state | Approving a request that is no longer Pending; asking twice; a listing changed meanwhile |
| 429 Too Many Requests | Rate limit hit | More than 100 login/register calls per minute from one address |
| 500 | Unexpected error | Logged; the user sees "Something went wrong on our side" |

**Example**
```csharp
[HttpPost("{id:int}/approve")]
public Task<RequestDto> Approve(int id, CancellationToken ct) => requests.ApproveAsync(id, ct);
```

**Viva**
- *Q: 401 vs 403?* 401: we do not know who you are (no or bad token). 403: we know who you are, but you may not do this.
- *Q: Why `POST /requests/5/approve` and not `PATCH /requests/5 { status }`?* Each action has different rules and allowed people; named actions match `allowedActions` one to one.

### 5.3 Controllers, services and dependency injection (backend)

**In simple words:** the controller receives HTTP, the service runs the use case, the domain class decides the rule. DI: `Program.cs` registers classes, and ASP.NET Core creates them and passes them into constructors.

**In Sahyog:** lifetimes:
- **Scoped** (one per HTTP request): `AppDbContext`, `CurrentUser`, every service. `CurrentUser` remembers the loaded user for that request only.
- **Singleton** (one for the app): `TimeProvider.System`, the background worker.

A singleton must not hold a scoped service, which is why the worker creates a new scope each hour.

**Example**
```csharp
builder.Services.AddScoped<RequestService>();
public class RequestService(AppDbContext db, CurrentUser currentUser, TimeProvider clock) { ... }
```

**Viva**
- *Q: What is DI and what are lifetimes?* The framework creates objects and hands them to constructors. Scoped = one per HTTP request, singleton = one for the app.
- *Q: Why can't the worker take `AppDbContext` in its constructor?* The worker lives for days; `AppDbContext` is meant for one short unit of work, is not thread-safe and keeps loaded rows in memory.

### 5.4 DTOs (Data Transfer Objects)

**In simple words:** a DTO is a class that describes the exact JSON going in or out, separate from the database entity.

**In Sahyog:** `CreateRequestRequest`, `RequestDto`, `ResourceDto`, `ProfileDto`, `ResourceSearchQuery` in the `*Dtos.cs` files. `ResourceService.ToDto` and `RequestService.ToDto` build them field by field, which is where privacy is applied (phone and address left out when the viewer may not see them).

**Why this way:** entities contain things that must never leave the server (password hashes, other people's phone numbers). Returning entities directly would leak data and tie the API to the table design.

**Viva**
- *Q: What is a DTO and why not return entities?* A class describing the exact JSON. DTOs let `ToDto` include only what this viewer may see.

### 5.5 API validation

**In simple words:** the server refuses bad input with a clear message, even if the browser checked already.

**In Sahyog**, two levels:
1. **DataAnnotations** on DTOs: `[Required]`, `[StringLength]`, `[Range]`, `[RegularExpression(ValidationPatterns.PinCode)]`, the custom `[IndianMobile]`, and `IValidatableObject` for rules across fields (`ProfileFieldsBase`: organisations need a name and address; `ResourceSearchQuery`: PIN *or* state/district, not both). `[ApiController]` returns 400 with per-field errors automatically, before our code runs.
2. **Business checks** in services and the domain: `LocationValidator` (district belongs to the state), `ResourceRequest.Create` (own item, quantity), the 5-pending limit.

**Example**
```csharp
public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
{
    if (!string.IsNullOrWhiteSpace(PinCode) && (StateId > 0 || DistrictId > 0))
        yield return new ValidationResult("Search by PIN code or by state and district, not both.", [nameof(PinCode)]);
}
```

**Viva**
- *Q: Why validate twice?* Browser checks are for convenience and can be bypassed; the server is the real gate.

### 5.6 Middleware and exception handling

**In simple words:** middleware are steps every request passes through, in order. Exception handling turns errors into proper HTTP answers.

**In Sahyog:** `Program.cs` pipeline: `UseForwardedHeaders`, `UseExceptionHandler`, `UseStatusCodePages`, `UseCors`, `UseRateLimiter`, `UseAuthentication`, `UseAuthorization`, `UseOutputCache`, then `MapControllers`. Services `throw` `BusinessRuleException`, `NotFoundException` or `ForbiddenException` (`Domain/Exceptions.cs`); `Common/ApiExceptionHandler.cs` converts them to standard "problem details" JSON. A database unique-index violation becomes 409, a concurrency conflict 409, anything else 500 with a generic message (details only in the log).

**Example**
```csharp
BusinessRuleException e => (e.IsConflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest, e.Message),
NotFoundException e => (StatusCodes.Status404NotFound, e.Message),
ForbiddenException e => (StatusCodes.Status403Forbidden, e.Message),
```

**Viva**
- *Q: What is middleware?* Steps each request passes through in order. Order matters: authentication must come before authorization, otherwise everyone looks anonymous.
- *Q: How are errors handled?* Services throw typed exceptions; one handler maps them to 400/403/404/409 with a friendly message. Unexpected errors are logged and the user sees a generic message.

### 5.7 async/await and TimeProvider

**In simple words:** `await` lets the server serve other requests while it waits for the database. `TimeProvider` is a replaceable clock.

**In Sahyog:** almost every service method is `async` (`await db.SaveChangesAsync(ct)`); `CancellationToken ct` stops the work if the browser gives up. `clock.GetUtcNow()` in every service; tests can control time for the 14-day and 7-day rules.

**Viva**
- *Q: Why async/await?* While the database works, the thread is free, so the same server handles more users.

### 5.8 Background jobs (request housekeeping)

**In simple words:** code that runs inside the API on a timer, not because someone pressed a button.

**In Sahyog:** `Infrastructure/BackgroundJobs/RequestHousekeeping.cs`. `RequestHousekeepingWorker` (a `BackgroundService`, registered when `BackgroundJobs:Enabled` is true) waits 30 seconds after start, then runs every hour (`PeriodicTimer`). Each run creates a new DI scope and calls `RequestHousekeeping.RunAsync`, which loads up to 500 overdue requests (oldest first) and calls the domain rules:
- Pending for 14 days -> `TryExpire` -> **Expired**;
- Handed over 7 days ago and not confirmed -> `TryMarkUnconfirmed` -> **Unconfirmed** (goes to the admin Problems list; never completed automatically).

History rows written by the job have no user (`ChangedById = null`), shown as "Sahyog (automatic)".

**Why this way:** no extra program, library or cost; the rules stay in C#. Alternatives: Hangfire/Quartz, a SQL Agent job, a cloud scheduler. Limits: a change can be up to an hour late; with several API instances each would run the job.

**Viva**
- *Q: Why not complete a handover automatically after 7 days?* Silence is not proof of receipt. An admin looks at it instead.
- *Q: How do you test something that takes 14 days?* `HousekeepingTests` moves the request dates back in the test database and runs the job once.

---

## 6. Database concepts (SQL Server and EF Core)

### 6.1 Tables, primary keys and foreign keys

**In simple words:** a table stores rows of one kind (accounts, listings). A **primary key** (PK) is the column that uniquely identifies a row. A **foreign key** (FK) is a column that points to another table's primary key, and SQL Server refuses a value that points nowhere.

**In Sahyog:**

| Table | Primary key | Main foreign keys |
|---|---|---|
| `AspNetUsers` (accounts, from Identity) | `Id` (text, a GUID) | `StateId` -> `States`, `DistrictId` -> `Districts` |
| `States`, `Districts`, `Categories` | `Id` (int) | `Districts.StateId` -> `States` |
| `Resources` (listings) | `Id` (int, numbered automatically) | `OwnerId` -> `AspNetUsers`, `CategoryId`, `StateId`, `DistrictId` |
| `Requests` | `Id` (int) | `ResourceId` -> `Resources`, `RequesterId` -> `AspNetUsers` |
| `RequestStatusHistory` | `Id` (int) | `RequestId` -> `Requests`, `ChangedById` -> `AspNetUsers` (null = automatic) |
| `SehatArticles` | `Id` (int) | none |
| `AspNetRoles`, `AspNetUserRoles` | from Identity | which user has which role (Member, Admin) |

EF Core finds the key by convention (a property called `Id`); the relationships are configured in `AppDbContext.OnModelCreating`. Deletes are `Restrict` (SQL Server refuses to delete a user that listings point to), except history rows, which belong to their request (`Cascade`). The app never deletes listings, requests or accounts: it closes listings and blocks accounts.

**Viva**
- *Q: Primary key vs foreign key?* A PK identifies a row; an FK links a row to another table's PK, and the database guarantees the link is valid.

### 6.2 How users, listings and requests relate

```
 AspNetUsers 1 ----< Resources 1 ----< Requests 1 ----< RequestStatusHistory
     (owner)            (listing)        (asker = AspNetUsers)   (who changed what, when)
```
- One user owns many listings; one listing has many requests; one request has many history rows.
- A request also points to its asker (`RequesterId`). The giver is found through the listing (`Request.Resource.OwnerId`).
- Listings and users also point to `States` / `Districts`; listings to `Categories`.

**Viva**
- *Q: Why is the giver not stored on the request?* It is already known through the listing; storing it twice could get out of step.

### 6.3 EF Core, DbContext, entities and LINQ

**In simple words:** EF Core is an ORM (object-relational mapper): we write C# classes and LINQ queries, EF Core writes the SQL. An **entity** is a class that becomes a table. The **DbContext** represents the database; each `DbSet` is a table.

**In Sahyog:** `Infrastructure/Data/AppDbContext.cs`; entities in `Domain/`; queries in every service. Things you will see: `Include` (load related rows, a JOIN), `AsNoTracking` (read-only queries), change tracking (load, change in memory, `SaveChangesAsync` writes only what changed), enums stored as text (`'Pending'`), and a converter that marks dates read from SQL Server as UTC.

**Example**
```csharp
// ResourceService.SearchAsync (simplified)
query.Where(r => r.IsActive && r.DistrictId == filters.DistrictId).OrderByDescending(r => r.CreatedAt)
// becomes: SELECT ... FROM Resources WHERE IsActive = 1 AND DistrictId = @p ORDER BY CreatedAt DESC
```

**Why this way:** no hand-written SQL strings (so no SQL injection), compile-time checking. Alternative: Dapper or raw ADO.NET (faster to run, more code). Limit: EF can only translate simple expressions, which is why status lists are written out in queries (see `Domain/Enums.cs`).

**Viva**
- *Q: SQL injection?* EF Core always sends values as parameters (`@p`), never pasted into the SQL text.
- *Q: Why store enums as text?* Readable data in SSMS, and adding a new value cannot change the meaning of old rows.
- *Q: Why the UTC converter?* SQL Server's `datetime2` does not remember that a time is UTC, so without it Indian users saw times 5.5 hours early.

### 6.4 Migrations

**In simple words:** a migration is a C# file describing one change to the database structure. Applied in order, they build the same database anywhere.

**In Sahyog:** `Infrastructure/Data/Migrations/` (`InitialCreate`, `AddSehatArticles`), generated from `AppDbContext` with `dotnet tool run dotnet-ef migrations add <Name> ...`. Safety rule (`database.md`): generate the SQL script with `migrations script --idempotent`, check it for DROP or ALTER of existing data, and only then apply. The real `Sahyog` database is never reset; tests use `Sahyog_Tests`. Automatic migration at start-up is off by default; `docker-compose.yml` turns it on for the empty Docker database.

**Viva**
- *Q: What are migrations?* Versioned C# descriptions of schema changes. We review the SQL before applying and never reset the real database.

### 6.5 Indexes and constraints

**In simple words:** an index is like a book's index: SQL Server finds rows without reading the whole table. A constraint is a rule the database itself enforces.

**In Sahyog:**
- Search indexes on listings (`IsActive`, `DistrictId`, `CreatedAt`) and (`IsActive`, `StateId`, `CreatedAt`); (`RequesterId`, `Status`) for My Requests; (`Status`, `UpdatedAt`) for housekeeping.
- **Filtered unique indexes**: `UX_Requests_OneOpenPerMemberPerListing` (one open request per member per listing, only for Pending/Approved/HandedOver) and `UX_SehatArticles_OneFeatured` (only one featured article).
- Unique phone number; check constraints `QuantityAvailable >= 0` and `Quantity > 0`.

**Viva**
- *Q: How do you stop a member asking twice for the same item?* The service checks first, and the filtered unique index guarantees it even if two calls arrive at the same moment.

### 6.6 Transactions

**In simple words:** several changes that all succeed or all fail together.

**In Sahyog:** every `SaveChangesAsync` is one transaction, e.g. approving writes the request, the listing quantity and the history row together. `SehatService.PublishAsync` uses an explicit transaction for two saves (un-feature the old article, then feature the new one), because the unique index allows only one featured row at any moment. It runs inside `CreateExecutionStrategy().ExecuteAsync` because automatic retries are switched on.

**Viva**
- *Q: Where do you use a transaction explicitly?* Publishing a Sehat article: two saves that must both happen.

### 6.7 Concurrency (two people at the same moment)

**In simple words:** optimistic concurrency does not lock anything; it detects a clash when saving and asks the user to try again.

**In Sahyog:** `Resource.RowVersion` is a SQL Server `rowversion`, changed automatically on every update. EF Core adds `WHERE RowVersion = @old` to each UPDATE; if someone saved first, no row matches, EF throws `DbUpdateConcurrencyException`, and the API answers 409. It stops two approvals reserving the same last items, and an old edit form (it sends `version`) from overwriting a newer quantity.

**Limit:** `Requests` rows have no rowversion; two actions on the same request that do not change the quantity can both be saved (last one wins). The 5-pending limit and email uniqueness are check-then-insert. All are tiny time windows, documented in `architecture.md`.

**Viva**
- *Q: How do you stop double-booking quantity?* Quantity is reserved on approval (`Resource.Reserve`); the rowversion makes the second of two simultaneous approvals fail with 409; a check constraint keeps quantity at 0 or more.
- *Q: Where can concurrency still go wrong?* Request rows have no rowversion; the 5-pending limit is a check-then-insert.

---

## 7. Security: login, permissions and privacy

### 7.1 ASP.NET Core Identity and password hashing

**In simple words:** Identity is Microsoft's account library: users, roles, password hashing and lockout. **Hashing** turns a password into a scrambled value that cannot be turned back; at login the typed password is hashed the same way and compared. A random **salt** per user means two equal passwords get different hashes.

**In Sahyog:** `AddIdentityCore<AppUser>` in `Program.cs` (rules: at least 8 characters; lockout after 5 wrong tries for 5 minutes). `AuthService.RegisterAsync` calls `userManager.CreateAsync(user, password)`, which stores only the hash. `AuthService.LoginAsync` calls `signInManager.CheckPasswordSignInAsync(..., lockoutOnFailure: true)`. The phone number (normalised) is the user name. Everyone gets the `Member` role; only the seeder creates the Admin.

**Why this way:** never write password hashing yourself. `AddIdentityCore` (not `AddIdentity`) because we do not want cookie login; we use JWT.

**Viva**
- *Q: How are passwords stored?* Never as text: Identity stores a salted, slow hash, so even someone with the database cannot read them.
- *Q: What protects against password guessing?* Lockout after 5 wrong tries and a rate limit of 100 login/register calls per minute per address.
- *Q: Why the same message for "unknown number" and "wrong password"?* So the login form cannot be used to find out which numbers have an account.

### 7.2 JWT authentication and role-based authorisation (server side)

**In simple words:** a JWT is a signed text "entry pass" with three parts (header.payload.signature). Anyone can read the payload, but nobody can change it without the secret key. **Authentication** = who are you; **authorisation** = what may you do. **Role-based** authorisation allows an action only for a role, e.g. Admin.

**In Sahyog:**
- `JwtTokenService.CreateToken` puts the user id (`sub`), a unique token id, the display name and the roles into the token, valid 7 days, signed with HMAC-SHA256. The key comes from user-secrets (never in git).
- `AddJwtBearer` in `Program.cs` checks signature, issuer, audience and expiry on every call; a bad token on a protected endpoint gives 401.
- `[Authorize]` = must be logged in; `[Authorize(Roles = Roles.Admin)]` on `AdminController` and `SehatAdminController`; `[AllowAnonymous]` on search, listing details, reference data and Sehat reading.
- Changeable account state is **not** trusted from the token: `CurrentUser.GetAsync` reads the account from the database on each call, so blocking works at once.

**Viva**
- *Q: What is inside your JWT?* User id, a unique token id, display name and roles. Signed, not encrypted: readable but not changeable.
- *Q: If a user is blocked, does their old token still work?* No. `CurrentUser` reads the database each time and answers 403.
- *Q: And if an admin loses the Admin role?* Roles are read from the token, so access would last until it expires (up to 7 days). Nothing in Sahyog removes roles today; the fix (check the role in the database) is documented.
- *Q: Why JWT and not cookies?* A separate JSON API; a header token is simple for Angular and a future mobile app; cookies would need CSRF protection.

### 7.3 Authorisation layers

| # | Layer | Where | Checks |
|---|---|---|---|
| 1 | Route guards (convenience only) | `frontend/src/app/core/guards.ts` | Show the page or go to login/home |
| 2 | Token check | `AddJwtBearer`, `UseAuthentication` | Genuine and not expired? (401) |
| 3 | Attributes | `[Authorize]`, `[Authorize(Roles = Admin)]`, `[AllowAnonymous]` | Logged in? Admin? (401/403) |
| 4 | Account state | `CurrentUser.GetAsync` / `GetParticipantAsync` | Not blocked? Organisation verified? (403) |
| 5 | Ownership | `GetOwnListingAsync`, `EnsureCanView`, `ActAsProviderAsync` / `ActAsRequesterAsync` | Your listing / your request? (403, or 404 for requests) |
| 6 | Status rules | `ResourceRequest.EnsureStatus`, `SehatArticle` | Allowed *now*? (409) |

**Viva**
- *Q: Why 404 instead of 403 for someone else's request?* A 403 would confirm that request number N exists; 404 reveals nothing.

### 7.4 Contact privacy (how it is enforced)

**In simple words:** phone numbers and addresses are only sent to people who may see them. The website does not *hide* them; the API never *sends* them.

**In Sahyog:** `ResourceService.ToDto(r, canSeeContacts)` sets `phone` and `addressLine` to `null` and `contactHidden = true` unless the caller is the owner or `CurrentUser.CanSeeContactDetailsAsync()` is true (logged in, not blocked, allowed to take part, or an admin). The address also needs the giver to be an organisation or to have chosen "show my full address". `RequestService.ToDto` shares the requester's phone with the giver only from approval onwards (`SharesRequesterContact`), and never the requester's address.

| | Visitor | Logged in, cannot take part yet (organisation waiting) | Logged-in member |
|---|---|---|---|
| Browse, search, open items | Yes | Yes | Yes |
| Item, quantity, locality, district, state, PIN, Verified badge | Yes | Yes | Yes |
| Giver's phone, Call / WhatsApp | No (`phone: null` in the JSON) | No | Yes |
| Pickup address | No | No | If the giver is an organisation or chose to share it |
| Ask for the item | No: "Log in" / "Join Sahyog", API answers 401 | No: notice, API answers 403 | Yes |

Checked by `VisitorPrivacyTests` (they read the raw JSON, also with a made-up token) and, read-only, on all 14 local listings.

**Viva**
- *Q: Can a visitor get a phone number by calling the API directly?* No. The API leaves it out of the JSON; there is nothing to find in the page or the network tab.
- *Q: Can a visitor ask for an item?* No. The page shows "Log in" / "Join Sahyog", and `RequestsController` has `[Authorize]`, so a direct call gets 401. After logging in, `returnUrl` brings them back to the item.
- *Q: When does the giver see the requester's phone?* Only after approving. It is hidden again if the request is rejected, cancelled or expires.

### 7.5 Organisation verification

**In simple words:** an organisation must be checked by an admin before it can give or ask, so people can trust the "Verified" badge.

**In Sahyog:**
1. Registering as an organisation sets `OrganisationStatus.Pending`; `AppUser.CanParticipate` is false. The profile shows "being checked" (`shared/account-notice.ts`).
2. `CurrentUser.GetParticipantAsync` refuses listing and requesting with 403; contact details are hidden too.
3. Admin -> Organisations (`features/admin/organisations.ts`) -> `GET /api/admin/users?organisationStatus=Pending`.
4. Approve -> `POST /api/admin/users/{id}/verify-organisation` -> `AdminService.VerifyOrganisationAsync` -> Verified. Reject needs a reason (`OrganisationReviewNote`), which the organisation sees.
5. The server reads the database, so the organisation can act at once; its screens update after a page reload (the profile is refreshed at app start).

**Viva**
- *Q: What stops an unverified organisation from listing items by calling the API directly?* `GetParticipantAsync` checks the status in the database on every call (403).

### 7.6 Other protections

- **Rate limiting**: 100 login/register calls per minute per address (`Program.cs`), 429 after that.
- **Cross-site scripting (XSS)**: Angular escapes all text in `{{ }}`; the app never uses `innerHTML`; Sehat articles are plain text.
- **Secrets**: the JWT key and admin seed password are in user-secrets locally, never in `appsettings*.json` or git.
- **CORS**: browsers may call the API from other addresses only if they are listed in `Cors:AllowedOrigins` (in development just `http://localhost:4200`; in Docker none, because nginx serves the app and the API from one address).

**Viva**
- *Q: Any security point you would review?* Two, both documented in `architecture.md`: forwarded headers are trusted from anyone (safe in Docker because only nginx can reach the API; must be rechecked behind a hosting proxy), and roles are read from the token.

---

## 8. Business workflows step by step

Notation: `file` -> `function`. "FE" = frontend, "BE" = backend.

### 8.1 The request life cycle

```
            approve              handed-over            received
 Pending ------------> Approved --------------> HandedOver ----------> Completed
   |  |                   |                        |    |
   |  | reject            | cancel (asker,         |    | not-received
   |  +-> Rejected        |  giver or admin)       |    +-> Disputed --admin--> Completed
   |                      +-> Cancelled            |                     \----> ClosedNotReceived
   | cancel -> Cancelled                           | 7 days, no answer (job)
   | 14 days, no answer (job) -> Expired           +-> Unconfirmed --(received / not-received / admin)
   | listing closed -> Rejected
```
Every arrow is one method in `Domain/ResourceRequest.cs`, and each one adds a history row. `RequestService.AllowedActions` tells the screens which arrows the current viewer may use.

### 8.2 How quantity is reserved and restored

| Event | `QuantityAvailable` | Code |
|---|---|---|
| Someone asks | unchanged (many may ask) | `ResourceRequest.Create` |
| Giver approves | **minus** the quantity; refused if not enough left (409) | `Approve` -> `Resource.Reserve` |
| Rejected, expired, or the listing closed while pending | unchanged (nothing was reserved) | `Reject`, `TryExpire`, `TryRejectBecauseListingClosed` |
| Cancelled while Pending | unchanged | `CancelByRequester` |
| Cancelled while Approved (asker, giver or admin) | **plus** the quantity (given back) | `CancelByRequester`, `CancelByProvider`, `CancelByAdmin` -> `Resource.Release` |
| Handed over, completed, disputed, unconfirmed, closed not received | unchanged: once handed over it counts as given | `MarkHandedOver`, `ConfirmReceived`, `Resolve` |
| Listing closed with approved requests | those keep their reserved items | `ResourceService.CloseListingAsync` |
| Giver edits the listing | set to the new number (with the `version` check) | `ResourceService.UpdateAsync` |

A listing with 0 left is hidden from Find Help. Example: rice has 6 bags; Asha asks for 2 (still 6); Meera approves (4); Asha cancels (6 again). If instead Meera hands it over and Asha reports a problem, it stays 4 whatever the admin decides.

### 8.3 Registration
1. FE `features/auth/register.ts` -> `chooseType()` switches required fields for organisations; `submit()` builds a `RegisterBody`.
2. FE `core/auth.service.ts` -> `register(body)` -> `POST /api/auth/register`.
3. BE `AuthController.Register` (rate limited). `[ApiController]` validates `RegisterRequest` (DataAnnotations, `IndianMobileAttribute`, `ProfileFieldsBase.Validate`). Invalid -> 400 with field errors.
4. BE `AuthService.RegisterAsync`: normalise phone; duplicate -> 409; `LocationValidator`; email check; new `AppUser` (organisations start `Pending`); `CreateAsync` hashes the password; role `Member`.
5. BE returns `{ token, expiresAt, user }` (registering also logs in).
6. FE `saveSession`; goes to `safeReturnUrl(returnUrl)` (back to the item if they came from "Join Sahyog"), else home. Organisations go to their profile ("being checked").

### 8.4 Login
1. FE `features/auth/login.ts` -> `submit()` -> `AuthService.login(phone, password)` -> `POST /api/auth/login`.
2. BE `AuthService.LoginAsync`: normalise phone; unknown -> the same "wrong number or password" message; `CheckPasswordSignInAsync` with lockout; blocked -> 403 (checked after the correct password); token.
3. FE `saveSession`; navigates to `safeReturnUrl(returnUrl)`.
4. Every later call: the interceptor adds the token; `CurrentUser` re-reads the account from the database.

### 8.5 Finding and filtering items (Find Help)
1. FE `features/find-help/find-help.ts` -> `ngOnInit`: `FindHelpFilters.get()` gives the last search, or **all locations** the first time (the profile location is never used). The "PIN code or area" panel offers an exact PIN (`searchByPin`) or state/district; `keepOneLocationMethod` clears one when the other is filled in; `browseAllLocations` removes the place but keeps words and category.
2. `runSearch` -> `core/resource.service.ts` `search(filters)` -> `GET /api/resources?pinCode=226024&page=1&pageSize=12`.
3. BE `[ApiController]` validates `ResourceSearchQuery` (PIN format; PIN with state/district -> 400). `ResourceService.SearchAsync`: active listings with quantity left whose owner may take part; optional filters on the **listing's own** location (words, category, state, district, exact PIN); newest first; one page; `ToDto` removes contacts for visitors.
4. FE fills the `results` signal; each item is a `shared/resource-card.ts`. "Show more" loads the next page.
5. Item page: `resource-details.ts` -> `GET /api/resources/{id}`; the owner also gets `pendingRequestCount`, a member who already asked gets `myOpenRequestId`.

**Viva**
- *Q: Why doesn't Find Help use my profile location?* Your address is about you, not where you want to look; people often need help from a neighbouring area. Each listing is found by its own pickup location.
- *Q: Does PIN search find nearby items?* No, it is an exact match (`r.PinCode == pin`); there is no GPS or distance search.

### 8.6 Creating and editing a listing
1. FE `features/give-help/listing-form.ts`. New: the pickup location starts from the profile and can be changed. Edit: `loadListing(id)` keeps `listing.version`.
2. `POST /api/resources` or `PUT /api/resources/{id}` (with `version`).
3. BE `ResourceService.CreateAsync`: `GetParticipantAsync` (blocked or unverified -> 403); validation; save; 201.
4. BE `UpdateAsync`: owner only (403); compares `version` with `RowVersion` (different -> 409 "This item changed while you were editing"); save.
5. FE on 409: "Load the latest details". Close / show again: `POST /deactivate` (pending requests rejected) / `POST /activate` (refused if an admin hid it).

### 8.7 Asking for an item
0. A visitor sees "Log in" / "Join Sahyog" instead of the form; a direct `POST /api/requests` without a token gets 401.
1. FE `resource-details.ts` `sendRequest()` -> `POST /api/requests`.
2. BE `RequestService.CreateAsync`: `GetParticipantAsync`; the listing exists; no open request already (409); fewer than 5 pending (400); `ResourceRequest.Create` (own item, quantity rules, first history row); save. If two identical requests race, the unique index refuses one (409).
3. **No quantity is reserved yet.**
4. FE shows "You have asked for this item" (from `myOpenRequestId`).

### 8.8 Approving and rejecting
See 2.2 for approve in full. Reject: `request-actions.ts` opens a note box (`NOTE_ACTIONS`) -> `POST /api/requests/{id}/reject { note }` -> `ResourceRequest.Reject` (must be Pending; reason optional; quantity unchanged). The giver can also cancel *after* approving: reason required, quantity released.

### 8.9 Handover and receipt
1. Giver: "I have given it" (confirm question) -> `POST /handed-over` -> `MarkHandedOver` (sets `HandedOverAt`).
2. Asker: "I have received it" -> `POST /received` -> Completed; or "I did not receive it" + note -> `POST /not-received` -> Disputed (admin Problems list).
3. FE `my-requests.ts` replaces the card, then reloads the tab, so a finished request moves to "Finished" (the API's filter decides).

### 8.10 Automatic expiry
See 5.8. No frontend part: people see the new status next time a page loads.

### 8.11 Blocking a user
1. FE `features/admin/users.ts`: reason box -> confirm -> `POST /api/admin/users/{id}/block { note }`.
2. BE `AdminService.BlockUserAsync`: reason required, cannot block yourself, `IsBlocked = true`.
3. Effects at once: login refused, old tokens get 403, the person's listings disappear from search. Unblock makes the old token work again.

### 8.12 Dispute resolution
1. FE `features/admin/problems.ts` -> `GET /api/admin/requests?needsReview=true` (Disputed + Unconfirmed).
2. "Review" -> `GET /api/requests/{id}` (admins may read any request) -> history with the receiver's reason.
3. The decision form appears only if `allowedActions` contains `admin-resolve`.
4. Outcome + reason -> confirm -> `POST /api/admin/requests/{id}/resolve { itemWasReceived, note }` -> `ResourceRequest.Resolve` -> Completed or ClosedNotReceived. The quantity is not given back.

### 8.13 Sahyog Sehat publishing
```
 [no article] --save draft--> DRAFT --publish--> FEATURED --next publish--> REPLACED
                 (admins only)          (everyone)              (kept, hidden, read-only)
```
1. FE `features/admin/sehat-editor.ts` -> `GET /api/admin/sehat` -> `{ featured, draft }`.
2. "Save draft" -> `POST` (new) or `PUT` (existing); only one draft at a time (409).
3. "Publish" -> confirm -> save, then `POST /api/admin/sehat/{id}/publish` -> `SehatService.PublishAsync` (transaction, Chapter 6.6).
4. Everyone reads `GET /api/sehat/current` (`[AllowAnonymous]`; 204 when nothing is published). The floating card (`shared/sehat-preview.ts`) is hidden on the article itself, admin pages and form pages, and can be closed.

---

## 9. Testing

| Kind | Where | What it proves |
|---|---|---|
| Unit tests (xUnit, no database) | `backend/Sahyog.Api.Tests/Unit` | Domain rules: every request status change, phone formats, Sehat rules, the UTC converter |
| Integration tests (xUnit + real SQL Server) | `backend/Sahyog.Api.Tests/Integration` | The real API over HTTP: full journeys, privacy (`VisitorPrivacyTests`), Find Help search (`FindHelpSearchTests`), admin, housekeeping |
| Frontend tests (Vitest, jsdom) | `frontend/src/**/*.spec.ts` | Screens with a faked API (`HttpTestingController`) |
| Manual and browser checks | `testing.md` | Real screens at phone and computer widths, read-only checks on real data |

Latest run (2026-12-09): 87 backend and 82 frontend tests pass; the production build is about 792 kB.

**Integration test safety:** `SahyogApiFactory` (a `WebApplicationFactory<Program>`, which is why `Program.cs` ends with `public partial class Program;`) replaces the connection string with `Sahyog_Tests` and refuses to reset any database whose name does not end in `_Tests`.

**Viva**
- *Q: How did you test?* Unit tests for the rules, integration tests through the real API against a separate test database, component tests with a fake API, and browser checks.
- *Q: How do you make sure tests never wipe real data?* The factory switches to `Sahyog_Tests` and refuses any database name without `_Tests`.
- *Q: How do you know the privacy tests work?* I broke the rule on purpose (always send contacts) and two tests failed.
- *Q: What is not tested?* Two simultaneous actions on the same request, and public hosting (Docker itself was tested locally).

---

## 10. Docker and deployment

**In simple words:** Docker packages an app and everything it needs into an *image* that runs the same on any machine. A running image is a *container*. Docker Compose starts several containers together from one file, `docker-compose.yml`.

**What exists (built and tested locally on 2026-12-10):**
```
 Browser --> web (nginx, port 8080) --/api--> api (Sahyog.Api, port 8080) --> db (SQL Server 2025 Express)
                                                                              |
                                                                     volume "sqldata" (keeps the data)
```
- `frontend/Dockerfile`: stage 1 builds the Angular app with Node; stage 2 copies only the finished files into a small nginx image. `frontend/nginx.conf` serves them, sends `index.html` for app pages (so a refresh on `/find-help/12` works) and forwards `/api/...` to the `api` container.
- `backend/Sahyog.Api/Dockerfile`: stage 1 builds with the .NET SDK; stage 2 runs with the smaller ASP.NET runtime as a non-root user.
- `docker-compose.yml`: three services on a private network. Containers find each other by service name (`http://api:8080`, `Server=db,1433`). Only `web` is published, so the API and the database cannot be reached from outside.
- Secrets (SQL password, JWT key, first admin) come from a `.env` file that is never committed; `.env.example` shows the names.
- On start the API waits until SQL Server is healthy, applies the migrations to the empty database (`Database__ApplyMigrationsOnStartup=true`) and seeds states, districts, categories and the admin.

Commands: `docker compose up -d --build` (start), `docker compose down` (stop, keeps data), `docker compose logs -f api` (API log). Full list and test results: `deployment.md`.

**Going public: Cloudflare Quick Tunnel.** An optional fourth container, `tunnel` (`cloudflared`), opens an *outgoing* connection to Cloudflare and gets a random public `https://....trycloudflare.com` address. Visitors' requests come back through that connection to nginx. Free, no account, no domain, no open port on the router, HTTPS from Cloudflare. It runs only with `docker compose --profile tunnel up -d`, stops with `docker compose stop tunnel`, and never restarts by itself.

**The visitor's IP and the login limit.** Login allows 100 tries per minute per visitor IP. Every request reaches the API from nginx, so: Cloudflare puts the real IP in `CF-Connecting-IP` (and overwrites any fake one); nginx copies it into `X-Forwarded-For` on its tunnel-only port 8081, or uses the connecting address on the local port 8080, and always throws away what the caller sent; the API believes `X-Forwarded-For` only from private network addresses (Docker's network, this computer).

**Viva**
- *Q: Is it deployed?* It runs in Docker with one command on my laptop and is made public with a free Cloudflare Quick Tunnel while I demonstrate it. Tested end to end, including the login limit behind the tunnel.
- *Q: Why a tunnel and not a cloud server?* SQL Server needs about 2 GB of RAM, more than free cloud tiers give. The tunnel is free, needs no account or domain, gives HTTPS, and runs exactly the setup I tested. The trade-off: the site is public only while the laptop is on.
- *Q: Is it safe to put your laptop on the internet?* The tunnel connects outwards, so no port is opened on the router or firewall. Visitors reach only nginx; the API and database have no published port, and the local port is bound to 127.0.0.1.
- *Q: Can someone fake their IP to get around the login limit?* No. Cloudflare overwrites `CF-Connecting-IP`, nginx rewrites `X-Forwarded-For` itself, and the API ignores that header unless it comes from Docker's private network. Tested: 105 wrong logins with a different fake `X-Forwarded-For` each time were blocked after 100.
- *Q: Where does the demo data come from? Is it fake?* `scripts/seed-demo-data.mjs` uses the app's own API like a user: it registers the accounts, creates the listings, and takes each request through its real steps (ask, approve, give, "not received"). So the histories, quantities and rules are genuine; only the people are made up. Running it twice creates nothing new (it checks first), and it refuses to run against anything except the Docker web container.
- *Q: You had vulnerable packages?* Yes, two denial-of-service advisories in Microsoft packages, found by `dotnet list package --vulnerable`. Fixed by moving to the 10.0.16 patch versions; one came indirectly through the JWT libraries, so the project now asks for the fixed version directly.
- *Q: Why a multi-stage Dockerfile?* The big SDK or Node image is only used to build; the final image contains only what is needed to run, so it is smaller and has less to attack.
- *Q: How does the frontend find the API?* It always calls `/api/...` on its own address. nginx forwards those calls to the `api` container. Same origin, so no CORS and no API address baked into the frontend.
- *Q: Where are the secrets?* In `.env` on the machine (or the host's secret settings), passed to containers as environment variables. Not in git, not in the images. `Jwt__Key` in an environment variable overrides `Jwt:Key` in `appsettings.json` (double underscore = colon).
- *Q: Does the data survive a restart?* Yes. SQL Server's files are in the named volume `sqldata`. `docker compose down` keeps it; only `docker compose down -v` deletes it.
- *Q: Why SQL login (`sa`) in Docker but Windows login locally?* A Linux container has no Windows account to log in with. The password comes from `.env`, and the database port is not published.
- *Q: What happens if the API starts before SQL Server is ready?* It does not: Compose waits for the database health check (`SELECT 1`). EF Core also retries short connection failures.

---

## 11. Limitations and future improvements

| Area | Today | Future improvement |
|---|---|---|
| Deployment | Docker Compose on the laptop, public through a Cloudflare Quick Tunnel (random address, laptop must be on) | Always-on hosting with a fixed address |
| Admin screens | Password reset, hide listing, admin cancel and all-requests list exist only in the API | Add screens (API and tests are ready) |
| Logout / tokens | No server-side logout or revocation; 7-day tokens | Shorter tokens with refresh tokens, or a security stamp check |
| Roles | Admin role trusted from the token | Check the role in the database on admin calls |
| Forwarded headers | Trusted from any caller | Trust only the proxy's network once it exists |
| Concurrency | Request rows have no rowversion; 5-pending limit can race | Add `RowVersion` to `Requests` (needs a migration and approval) |
| Profile freshness | Admin changes reach the screens after a reload | Refresh the profile on focus or after a 403 |
| Expired token in an open app | Looks logged in until reload | Log out when the saved expiry passes |
| Search | `LIKE` text search; exact PIN or state/district, no "near me" | Full-text search; maps and distance (latitude/longitude columns exist) |
| Background job | Assumes one API instance; up to 1 hour late | A distributed lock if scaled out |
| Registration | Says "already registered" for a known number | Vaguer answer plus SMS confirmation once OTP exists |
| Verification | No SMS OTP | OTP (`PhoneNumberConfirmed` is ready) |
| Language | English only | Hindi: a second dictionary next to `i18n/en.ts` |
| Photos | Not built | Listing photos |
| Password reset | Only by an admin | Self-service reset |
| Districts | Hand-updated 2019 dataset | Official LGD directory |
| CI/CD | None | Run tests and build images on every push |

A good way to say it in the viva: "Version 1 focuses on a correct, private and transparent core flow. Everything above is written down in `docs/`, and much of it was designed for: the fields, the dictionary and the API endpoints are already in place."

---

## 12. Quick viva revision

- *Q: What is Sahyog in one sentence?* A community app where people and organisations list spare essentials, others request them, the giver approves and hands over, the receiver confirms, and every step is recorded.
- *Q: Which part decides the rules?* The API: `Domain/` decides whether, services decide who. Angular only shows what the API allows.
- *Q: How do you handle large lists?* Paging: one page plus a total (at most 50 per page); Angular has "Show more".
- *Q: Is it fast enough?* For Version 1, yes: indexes on location and date, paged lists, reference data cached (server output cache and `shareReplay` in Angular), lazy-loaded pages. Text search uses `LIKE '%word%'`, which cannot use an index; full-text search is the next step at scale.
- *Q: What is optimistic concurrency?* Don't lock; detect a clash at save time with a version value and ask the user to retry. Good when clashes are rare.
- *Q: What happens to the quantity if the admin decides "not received"?* It stays given: once handed over, items count as given.
- *Q: Why does the giver only see the asker's phone after approving?* So givers cannot collect the numbers of everyone who asks; contact is shared only when there is an agreement.
- *Q: What would you build next?* Always-on hosting with a fixed address, then the missing admin screens, refresh tokens, and Hindi.
