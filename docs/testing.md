# Testing

## How to run
```
dotnet test backend/Sahyog.slnx
```
Needs SQL Server at `.\SQLEXPRESS`. The integration tests create and reset a separate database **`Sahyog_Tests`** (never `Sahyog`). To use another server set `SAHYOG_TEST_CONNECTION`.

## Automated tests (backend): 57 passing (2026-12-06)

**Unit tests** (`Sahyog.Api.Tests/Unit`, no database)
- `ResourceRequestTests`: every request status change, quantity reserve/restore, invalid transitions, 7-day Unconfirmed, late confirmation recorded in history, 14-day Expiry, closing a listing, admin resolve/cancel, `allowedActions` for each role.
- `PhoneNumberTests`: accepted and rejected phone formats.

**Integration tests** (`Sahyog.Api.Tests/Integration`, real API + SQL Server)
- Full journey: list -> search -> request -> approve -> handed over -> received, including all privacy rules (anonymous vs member vs giver).
- Editing a listing from an old `version` (a request was approved meanwhile) is refused with 409 and the reserved quantity stays; with the latest version the edit saves.
- Only the owner can edit or close a listing; other members see no incoming requests for it.
- My listings (`/api/resources/mine`) returns only the caller's own listings (a new member gets an empty list), while Find Help search returns every giver's listings.
- Duplicate request (409), too much quantity (400), own item (400), approving more than left (409).
- Cancel after approval restores quantity and hides the requester's phone again.
- Max 5 pending requests.
- Closing a listing rejects pending requests and hides it; approved requests continue, their reserved quantity is not released, and they can still be completed.
- Dispute -> admin review list -> admin resolves.
- Housekeeping job (`HousekeepingTests`): a pending request older than 14 days becomes Expired (with a history entry), a handed-over one older than 7 days becomes Unconfirmed; ones a day short of the limit stay unchanged. The test moves only those requests' dates back in `Sahyog_Tests` and runs the job once.
- Authorization: requester cannot approve, strangers cannot see requests, non-admins cannot call admin endpoints, anonymous gets 401.
- Organisation cannot list until verified; verified badge and address shown.
- Blocked user cannot log in, old token stops working, listings disappear.
- Registration validation, duplicate phone in another format, login with different phone format, wrong password.

## Automated tests (frontend)
Run inside `frontend/`: `npm test -- --watch=false` (Vitest).
- `app.spec.ts`: the app shell shows the brand and a login button for visitors.
- `core/errors.spec.ts`: API problem details become friendly messages; field names map to form controls.
- `i18n/translation.service.spec.ts`: text lookup, `{name}` filling, missing keys.
- `shared/phone.pipe.spec.ts`: phone display format.
- `features/find-help/find-help-filters.spec.ts`: visitors start with no location, members with their own district; last search remembered, reset for a different member.
- `shared/time-ago.pipe.spec.ts`: today / yesterday / days ago / date.
- `shared/request-actions.spec.ts`: shows exactly the API's allowed actions (never admin ones); a button calls the matching endpoint and passes on the updated request.

## Manual checks done
- 2026-12-06: EF Core warning "row limiting operator ('Skip'/'Take') without an 'OrderBy'" (event 10102) came from the housekeeping job's `Take(500)`. Added `OrderBy(r => r.Id)`. Checked with test logs: the warning appears without the line and is gone with it.
- 2026-12-06: Reported "My listings shows Pune and Mumbai items for Test Meera Joshi". Checked the local `Sahyog` database (read-only): all 7 listings, including the 4 Pune + 1 Mumbai items from the 2026-12-05 Find Help check and the Pune pads item, are owned by the one "Test Meera Joshi" account, because those checks created them as that user. The API filter (`OwnerId == me`) is correct; not a code bug. Added an integration test for it.
- 2026-12-05: Give Help driven in headless Edge (phone width) as the test giver, other people played through the API:
  - My listings: 5 listings with correct status ("Shown in Find Help", "None left") and "1 request waiting".
  - New listing: empty form shows 4 messages; location filled from the profile; published, appears in Find Help search.
  - Edit while a request was approved meanwhile: save refused with a clear message; "Load the latest details" shows quantity 1; saved with quantity 3.
  - Close: badge "Closed", gone from search; Show again: back in search.
  - Incoming: approve (rice 6 -> 4 reserved, phone appears, buttons change to "I have given it" / "Cancel request"); decline with a note -> "Not approved".
  - Two requests for 2 when 3 left: first approved, second refused by the API ("Only 1 packs left...") and shown on the card; quantity stays 1.
  - Another member: empty My listings and Requests; editing someone else's listing -> "You can only edit items you listed yourself."; visitor -> login page and back.
  - API stopped: "Cannot reach Sahyog right now" with Try again.
- 2026-12-05: Find Help driven in headless Edge with real listings created through the API by a test giver ("Test Meera Joshi", 4 in Pune, 1 in Mumbai):
  - Visitor: 5 items "from everywhere"; item page shows no phone, "Log in to see the phone number", login link returns to the item.
  - Member in Pune: starts with 4 items "in Pune (your district)"; "rice" -> 1; Clothes in Pune -> empty state; "Search all places" -> the Mumbai item; phone, Call/WhatsApp and the shared address shown.
  - Quantity 7 of 6 and 0 rejected on screen; + button works; request sent -> "You have asked for this item", quantity unchanged (only reserved on approval).
  - Quantity taken by someone else while the page was open: the API's message is shown and the page updates to 0 / "not available"; the item leaves search.
  - Unknown item id -> "This item could not be found." with Try again / Search other items. Giver viewing own item -> "This is your listing" with the pending count, no Call button.
- 2026-12-05: Auth screens driven in headless Edge (phone width) against the local API: empty register form shows 7 field messages; register a person (districts load for the chosen state, welcome message, home); profile edit saves; wrong password shows the API message; login with "+91-" format works; login page redirects when already logged in; organisation registration requires name + address and then shows "being checked". Test accounts are named "Test ...".
- 2026-12-05: Frontend dev server with the API: `/api/ping` and `/api/categories` reached through the proxy; home page checked in headless Edge at desktop and narrow (phone) widths.
- 2026-12-04: API started against local `Sahyog`; seeding created 36 states/UTs, 776 districts, 10 categories, admin. Ping, states, districts, categories, admin login and admin summary checked; wrong password -> 400; anonymous admin call -> 401.

## Manual test checklist (run before each deployment)
1. Register an individual; register an organisation (sees "being checked").
2. Admin verifies the organisation.
3. Organisation lists an item; individual finds it by search and by district.
4. Logged out: listing shows no phone. Logged in: phone + call button.
5. Individual asks for 2; giver sees request without phone; approves; phones visible; quantity reduced.
6. Giver "I have given it"; receiver "I have received it"; status Completed; history shows 4 steps.
7. Repeat with "I did not receive it"; admin resolves.
8. Wrong inputs show friendly messages; everything usable on a phone screen.

## Known issues / limitations
- District list is hand-updated from a 2019 public dataset, not checked against the official LGD directory. A few recently created districts (for example in Assam, Gujarat, Delhi) may be missing.
- Phone numbers are not verified (no OTP in Version 1).
- Docker image not yet built locally: Docker Desktop is not installed on the development machine.
- Frontend in progress (see progress.md).
