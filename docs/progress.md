# Progress

Deadline: **2026-12-09**.

| Stage | Status | Notes |
|---|---|---|
| Requirements and planning | Done | Decisions recorded in `requirements.md` |
| Backend foundation (project, EF Core, Identity, JWT, errors) | Done | 2026-12-04 |
| Database: initial migration on local `Sahyog` | Done | Additive only; reviewed script |
| Reference data (states, districts, categories, admin) | Done | |
| Accounts API (register, login, profile) | Done | Tested |
| Listings API (Give Help / Find Help, privacy rules) | Done | Tested |
| Requests API (full life cycle, quantity rules, disputes) | Done | Tested |
| Admin API | Done | Tested |
| Background job (expire / unconfirmed) | Done | Unit tested |
| API Dockerfile | Written | Not built yet (Docker not installed locally) |
| Frontend scaffold and core (Angular 22, Bootstrap, auth, interceptor, guards, translations, app shell, home) | Done | 2026-12-05 |
| Frontend: login, register, profile | Done | 2026-12-05, checked in a headless browser |
| Frontend: Find Help (search, details, ask for an item) | Done | 2026-12-05, checked in a headless browser with real API data |
| Frontend: Give Help (my listings, create/edit/close/reopen, incoming requests, approve/decline) | Done | 2026-12-05, checked in a headless browser with real API data |
| Architecture tidy-up (folder names, docs) | Done | 2026-12-07, no behaviour, route or schema change |
| Frontend: My Requests (list, request details, actions, history) | Done | 2026-12-08, automated tests + checklist steps 5-7 in a browser (admin resolve part not checked: no admin screen yet) |
| Frontend: Admin (overview, organisations, users, problems) | Done | 2026-12-08, automated tests; access checks in a browser; admin pages not yet opened as a real admin (needs the user's admin login) |
| Frontend Dockerfile + docker-compose | Next | |
| Sahyog Sehat (health/wellness article: page, floating card, admin editor) | Done in code | 2026-12-08, automated tests and browser check (phone and desktop); migration `AddSehatArticles` applied to local `Sahyog` with approval |
| Deployment | Waiting | Needs the user's hosting instructions (free only) |

## Decisions log
- 2026-12-04: Two roles (Member, Admin); organisations are verified member accounts.
- 2026-12-04: Giver approves requests; admins monitor and resolve disputes.
- 2026-12-04: Phone + password login, email optional, no OTP in V1.
- 2026-12-04: Giver phone visible to logged-in members; requester phone only after approval.
- 2026-12-04: Two-step handover confirmation; 7 days -> Unconfirmed (admin review), not auto-completed.
- 2026-12-04: Fixed state/district lists; lat/long columns stored but unused.
- 2026-12-04: Health corner: admin-written plain-text articles, optional for V1.
- 2026-12-04: English only in V1, translation-ready frontend.
- 2026-12-04: Single API project with feature folders (not 4 projects) for simplicity.
- 2026-12-04: Max 5 pending requests per member (prevents request flooding).
- 2026-12-04 (user confirmed): keep 14-day Pending expiry; 7-day Unconfirmed rule (never auto-complete); allow late confirmation (recorded in history); closing a listing rejects Pending requests only, approved ones keep their reserved quantity.
- 2026-12-04 (user confirmed): 7-day JWT; Identity lockout 5 tries / 5 minutes; auth rate limit raised from 20 to 100 per minute per connection.
- 2026-12-04: No schema changes or migrations without asking the user first.
- 2026-12-05: Angular 22.3 (CLI through npx, no global install) works on Node 26; no Node change needed.
- 2026-12-05: The frontend always calls relative `/api/...` URLs. In development `ng serve` forwards them to the API (`proxy.conf.json`), in Docker the web server will do the same, so there are no environment files.
- 2026-12-05: Find Help starts with the member's own district (visitors see everywhere); filters are remembered while the app is open (`FindHelpFilters`), not in the address bar.
- 2026-12-05: After sending a request the member stays on the item page, which then shows "You have asked for this item" (from the API's `myOpenRequestId`).
- 2026-12-05: Backend message when an item has 0 left changed to "Sorry, this item has all been given away." (was "Only 0 ... available"). No rule change.
- 2026-12-05: Listing edits use optimistic concurrency: the listing's SQL Server `RowVersion` is sent as `version` and must come back on save, otherwise 409. Stops an old edit form from undoing a quantity reserved by an approval meanwhile. API change only, no schema change or migration.
- 2026-12-05: No expiry date on listings: the API and database have none, and adding one needs a schema change (not done). Givers can mention expiry in the description.
- 2026-12-05: Request buttons come from one shared component (`shared/request-actions.ts`) that shows only the API's `allowedActions`; reused by My Requests next.
- 2026-12-05: 502/503/504 from the proxy are shown as "Cannot reach Sahyog right now".
- 2026-12-05: Frontend uses standalone components, signals for state, reactive forms, and a simple translation pipe (`| t`) instead of a translation library.
- 2026-12-06: Investigated "My listings shows other cities' items": the Pune/Mumbai test listings really belong to the "Test Meera Joshi" account (created by the 2026-12-05 browser checks). API filtering is correct; added an integration test (56 backend tests). Test listings were left in place.
- 2026-12-06: Housekeeping job now handles overdue requests oldest first (`OrderBy(r => r.Id)` before `Take(500)`; `Id` is an identity column, so it grows with creation order). Removes the EF Core "Take without OrderBy" warning. No schema change. Added `HousekeepingTests` (57 backend tests).
- 2026-12-07 (user approved, review option B): kept the feature-based layered structure (no MVC layer folders, no Clean Architecture projects). Renamed backend `Features/Locations` to `Features/ReferenceData` (`LocationsController` -> `ReferenceDataController`, namespace updated) so one concept has one name across `Domain/ReferenceData.cs`, the API and the frontend's `reference-data.service.ts`; moved its DTOs into `ReferenceDataDtos.cs` like the other features. Moved the frontend `features/not-found.ts` into `features/not-found/`. `architecture.md` now separates implemented and planned features and records where `frontend/Dockerfile`, `docker-compose.yml` and `.env.example` will go. Routes (`/api/states`, `/api/states/{id}/districts`, `/api/categories`) unchanged; the only visible difference is the Scalar group name (ReferenceData instead of Locations). 57 backend + 17 frontend tests pass; production build passes.
- 2026-12-08: My Requests built on the existing API (`GET /api/requests/mine`, `GET /api/requests/{id}`, `cancel`, `received`, `not-received`); no API, rule or schema change. New routes `/requests` and `/requests/:id` (both behind `authGuard`), which the nav bar, the phone tab bar and the item page's "See my request" already linked to. The item page's "You have asked" box also links to the full list. Fixed `shared/request-actions`: after a 409 the note box now closes, so the reloaded request's buttons appear (affected Give Help's incoming list too). Added 13 frontend tests (30 total) and 1 backend integration test (58 total); production build passes.
- 2026-12-08: Browser check of My Requests (checklist steps 5-7, see testing.md): passed except step 7's "admin resolves", which was not attempted (no admin screen yet). Found and fixed: every date was shown 5.5 hours early because SQL Server returns `datetime2` without the UTC marker; `AppDbContext` now marks all `DateTime` values read from the database as UTC (value converter only; `has-pending-model-changes` confirms no migration). Also the giver's view of a request labels the asker's message "Their message". Test data created: requests #8 (Completed) and #9 (Disputed) by Test Asha Devi on listing 5. 58 backend + 30 frontend tests pass; production build passes.
- 2026-12-08: My Requests list: after a successful action the updated card is shown at once and then the current tab is reloaded from the API, so a request that becomes Completed or Cancelled moves from In progress to Finished without a page reload. The API's Open/Closed filter stays the only place that decides which tab a status belongs to. Added `UtcDateTimeTests` (model check of the UTC date converter) and UTC assertions for `CreatedAt`/`HandedOverAt`. 60 backend + 31 frontend tests pass; production build passes; no pending model changes.
- 2026-12-08: Admin screens built on the existing admin API (no backend behaviour change): `/admin` overview, `/admin/organisations`, `/admin/users`, `/admin/problems`. Every status-changing action asks "Are you sure?"; reject, block and resolve need a reason (the API requires it). `adminGuard` now sends visitors to login (members still go home). Admin pages are lazy-loaded (`loadComponent`): adding them took the first download over the 800 kB budget (815 kB), lazy loading brings it back to 794 kB. History list moved to `shared/request-history` (used by My Requests and Problems). Added 3 backend integration tests for admin paths that had no test (reject organisation with reason, block/unblock and self-block, dispute history and required resolve reason; 63 total) and 23 frontend tests (54 total). Admin password reset, hiding listings and admin cancel are API-only (no screen) for now.
- 2026-12-08: Sahyog Sehat built: table `SehatArticles` (migration `AddSehatArticles`, reviewed, not applied to `Sahyog`), public `GET /api/sehat/current`, admin-only `/api/admin/sehat` (draft, edit, publish). One featured article at a time, guarded by a filtered unique index; publishing un-features the old article and features the new one in one transaction (two saves, because a single SaveChanges broke the unique index; found by the integration test). Decisions: the article is readable by visitors too (general information, no private data); content is plain text (no HTML, so nothing in it can run as code); one draft at a time; replaced articles are kept but hidden and read-only. Frontend: `/sehat` page with disclaimer, floating card (hidden on the article, admin pages, login/register and listing forms; can be closed), nav link, `/admin/sehat` editor. To stay under the 800 kB first-download budget the `/sehat`, `/admin/sehat` and My Requests pages are lazy-loaded (788 kB). 69 backend + 68 frontend tests pass; production build passes.
- 2026-12-08: Migration `AddSehatArticles` applied to local `Sahyog` (approved by the user; all existing tables unchanged). Sahyog Sehat checked in the browser at phone and desktop width against the production build: empty state, admin draft and publish, reading as visitor and member, floating card (shown and hidden on the right pages, closable, never over the phone tab bar or the last content), editing the live article and replacing it; no console errors. The local database now holds two Sehat articles: a Homemade Recipes article (replaced, hidden) and a Wellness Tips article (shown).
