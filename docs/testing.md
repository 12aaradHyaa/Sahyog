# Testing

## How to run
```
dotnet test backend/Sahyog.slnx
```
Needs SQL Server at `.\SQLEXPRESS`. The integration tests create and reset a separate database **`Sahyog_Tests`** (never `Sahyog`). To use another server set `SAHYOG_TEST_CONNECTION`.

## Automated tests (backend): 69 passing (2026-12-08)

**Unit tests** (`Sahyog.Api.Tests/Unit`, no database)
- `ResourceRequestTests`: every request status change, quantity reserve/restore, invalid transitions, 7-day Unconfirmed, late confirmation recorded in history, 14-day Expiry, closing a listing, admin resolve/cancel, `allowedActions` for each role.
- `PhoneNumberTests`: accepted and rejected phone formats.
- `SehatArticleTests`: a new article is a draft (text trimmed); publishing features it once (second publish refused); the featured article can be edited, a replaced one cannot.
- `UtcDateTimeTests`: inspects the EF Core model (no database): every `DateTime` and `DateTime?` property (including `HandedOverAt`) has the UTC converter and keeps column type `datetime2`; reading keeps the same clock value and only marks it UTC; saving passes the value through unchanged; Identity's `LockoutEnd` (`DateTimeOffset`) has no converter.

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
- Sahyog Sehat (`SehatTests`): a draft is not visible to members or visitors; only one draft at a time (409); publishing shows it to everyone with category and UTC date; publishing twice refused; editing the featured article shows at once; publishing the next article replaces it (exactly one featured, no draft left); a replaced article cannot be edited (409); unknown id 404. Members get 403 and visitors 401 on every admin Sehat endpoint; reading needs no login. Server validation: missing category, a number that is not a category, an unknown category name, blank title, title over 150, content under 20 letters are all refused (400) with friendly messages, and nothing is saved.
- Admin screens' API (`Admin_rejects_an_organisation_only_with_a_reason_and_the_organisation_sees_it`, `Admin_blocks_with_a_reason_cannot_block_themself_and_can_unblock`, `Admin_sees_a_disputes_history_and_must_give_a_reason_to_resolve_it`): waiting organisations list; reject needs a reason, the organisation sees it and leaves the waiting list; block needs a reason; an admin cannot block themself; blocked filter and reason; unblock makes the old token work again; user list contains no password or token; members get 403 on admin endpoints; an admin reads a dispute's history and `admin-resolve`; resolve without a reason is refused (400); a resolved case leaves the review list.
- Housekeeping job (`HousekeepingTests`): a pending request older than 14 days becomes Expired (with a history entry), a handed-over one older than 7 days becomes Unconfirmed; ones a day short of the limit stay unchanged. The test moves only those requests' dates back in `Sahyog_Tests` and runs the job once.
- My Requests (`My_requests_shows_only_my_own_requests_with_the_actions_I_may_take`): each member's `/api/requests/mine` holds only their own requests (a new member gets an empty list); another member gets 404 when opening, cancelling or confirming someone else's request; `allowedActions` is `cancel` while pending and `received`, `not-received` after handover, when cancelling is refused (409); `CreatedAt` and the nullable `HandedOverAt` come back marked as UTC; the giver cannot confirm receipt (403); a cancelled request has no actions and leaves the In progress list.
- Authorization: requester cannot approve, strangers cannot see requests, non-admins cannot call admin endpoints, anonymous gets 401.
- Organisation cannot list until verified; verified badge and address shown.
- Blocked user cannot log in, old token stops working, listings disappear.
- Registration validation, duplicate phone in another format, login with different phone format, wrong password.

## Automated tests (frontend): 68 passing (2026-12-08)
Run inside `frontend/`: `npm test -- --watch=false` (Vitest).
- `app.spec.ts`: the app shell shows the brand and a login button for visitors.
- `core/errors.spec.ts`: API problem details become friendly messages; field names map to form controls.
- `i18n/translation.service.spec.ts`: text lookup, `{name}` filling, missing keys.
- `shared/phone.pipe.spec.ts`: phone display format.
- `features/find-help/find-help-filters.spec.ts`: visitors start with no location, members with their own district; last search remembered, reset for a different member.
- `shared/time-ago.pipe.spec.ts`: today / yesterday / days ago / date.
- `shared/request-actions.spec.ts`: shows exactly the API's allowed actions (never admin ones); a button calls the matching endpoint and passes on the updated request.
- `features/my-requests/my-requests.spec.ts` (12 tests, API faked with `HttpTestingController`): loading message; the member's requests with item, category, quantity, giver, date and status; empty list; statuses in everyday words with only the API's buttons (an Approved request with no `allowedActions` shows no buttons); cancel only after the confirm button (then the list reloads and the cancelled request leaves In progress); a request moves from In progress to Finished as soon as receipt is confirmed, without a page reload (the API's reloaded In progress list no longer contains it; Finished does); "I have received it" only after the browser's confirm (and nothing sent when the member says no); "I did not receive it" sends the note; a 409 shows the API's message and reloads the list with the new buttons; network error with Try again; "Finished" asks for `filter=Closed`.
- `features/sehat/sehat-article.spec.ts` (3 tests): title, category, published date, text and the disclaimer; the text is shown as plain text (a `<script>` in it is shown, not run); 204 -> "No article yet"; network error with Try again.
- `shared/sehat-preview.spec.ts` (4 tests): shows category and title and links to `/sehat`; hidden when nothing is published; hidden on `/sehat`, admin pages, login, register and listing forms; can be closed.
- `features/admin/sehat-editor.spec.ts` (7 tests): shows the current article and an empty form with the four categories; an incomplete article is not sent and the missing fields are named; publishing a new article asks for confirmation, then saves the draft (POST) and publishes it; nothing sent without confirmation; the saved draft is loaded into the form and saved with PUT; editing the featured article asks for confirmation and saves with PUT; an API field error is shown under the field.
- `core/guards.spec.ts` (3 tests): `adminGuard` sends visitors to login with `returnUrl`, members to home, lets admins in.
- `features/admin/admin-home.spec.ts` (1 test): cards linking to Organisations, Users, Problems (with the waiting counts) and Sahyog Sehat.
- `features/admin/organisations.spec.ts` (7 tests): asks for Pending organisations and shows name, contact person, phone, email, address; empty state; 403 error with Try again; approve only after confirming, then reload; nothing sent when not confirmed; reject button disabled until a reason is typed, sends the reason; API refusal message shown.
- `features/admin/users.spec.ts` (5 tests): Active/Blocked/Admin badges and only the matching button (Block or Unblock; none on the admin's own account); search text and "Blocked only" sent to the API; block needs a reason and confirmation, then reload; unblock only after confirming; API refusal shown.
- `features/admin/problems.spec.ts` (7 tests): asks for `needsReview=true` and shows item, status and both people with phones; empty state; review shows the history with the receiver's reason and the two outcomes; no decision form when the API does not allow `admin-resolve`; resolve needs an outcome and a reason, confirms ("NOT received"), sends `{ itemWasReceived, note }`, reloads; nothing sent when not confirmed; 409 "already closed" message shown.
- `features/my-requests/request-details.spec.ts` (2 tests): details with giver contact, history and allowed buttons; another member's request (API 404) shows "This request could not be found." and no buttons.

## Manual checks done
- 2026-12-08: **Admin screens, access only** (headless Edge, local API and `Sahyog`, read-only): a visitor opening `/admin`, `/admin/users`, `/admin/problems` is sent to the login page with `returnUrl`; the member Test Asha Devi sees no Admin link and is sent to the home page from all four admin addresses; with her own login token the API answers 403 to `GET /api/admin/summary`, `/api/admin/users` and `/api/admin/requests?needsReview=true`. **Not attempted:** opening the admin pages as an admin, approving/rejecting, blocking/unblocking and resolving in the browser, because that needs the admin login (kept in user-secrets; not used without the user's permission) and would change real data (request #9 must stay Disputed). Covered by the automated tests above. No data was created or changed.
- 2026-12-08: **My Requests, checklist steps 5, 6 and 7** driven in headless Edge (phone width 400 px, plus desktop 1280 px) against the local API and the `Sahyog` database, using the existing test accounts "Test Asha Devi" (requester) and "Test Meera Joshi" (giver) and her existing listing "Children school uniforms" (8 sets).
  - Step 5 **passed**: Asha asked for 2 on the item page -> "You have asked for this item" with "See my request" (-> `/requests/8`) and "All my requests" (-> `/requests`). Status "Waiting for reply", only "Cancel request". Meera's "Requests for my items" showed the request with "You will see their phone number after you approve" and no phone; Approve -> phone +91 92040 02142, Call and WhatsApp shown; listing 8 -> 6 sets. Asha's details then showed "Approved", the giver's phone and address, and only "Cancel request".
  - Step 6 **passed**: Meera "I have given it" (confirm question shown) -> Handed over. Asha's My Requests card showed "Handed over", "Please confirm once you have it", and exactly "I have received it" / "I did not receive it"; confirmed ("Confirm you have received 2 sets of ... from Test Meera Joshi?") -> "Completed", no buttons, shown under Finished; details history has 4 steps (Waiting for reply, Approved, Handed over, Completed) with names and times.
  - Step 7 **partly passed**: second request (#9, 2 sets) asked, approved and handed over in the browser; Asha opened it from the list, "I did not receive it" opened the note box, "Report problem" -> "Problem reported", no buttons left, note in the history. **"Admin resolves" not attempted**: there is no admin screen yet and the admin password is kept in user-secrets; request #9 stays Disputed (it appears in the admin review list).
  - Privacy **passed**: Asha opening `/requests/7` (Test John Dsouza's request) and `/requests/99999` -> "This request could not be found.", no request details or buttons; her All tab lists only her 3 requests. Visitors opening `/requests` or `/requests/7` go to the login page with `returnUrl`. A member with no requests of their own (Meera) sees "No requests here" + "Find items".
  - Navigation **passed**: phone bottom bar and desktop top bar "My Requests" open `/requests` and are highlighted; item page links as above; "See details" opens the details page; "Back to My Requests" returns.
  - Not attempted in the browser: cancelling (not part of steps 5-7; covered by frontend and backend automated tests). Asha's older Rice request (#1, Approved) was left untouched.
  - Problems found and fixed: (1) all dates were shown 5.5 hours early (6:25 PM showed as 12:55 PM) because the API sent UTC times without `Z`; fixed in `AppDbContext` (see `database.md`), checked again in the browser and by an assertion in the My Requests integration test. (2) A giver opening a request for their own item saw the asker's message labelled "Your message"; now "Their message".
  - Test data created in `Sahyog`: requests #8 (Completed) and #9 (Disputed) from Test Asha Devi on listing 5, with their history rows; listing 5 "Children school uniforms" now has 4 sets available (2 given in #8, 2 still reserved by the disputed #9). Nothing was deleted or cleaned up.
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
- Frontend in progress (see progress.md): Admin screens not built yet.
- Checklist step 2 (admin verifies) and step 7's "admin resolves" have not been checked in a browser yet: the admin screens exist now but need the admin login (the API part is covered by integration tests).
- Admin password reset, hiding a listing and admin cancel have API endpoints and tests but no screen yet.
- The admin Organisations and Problems pages show the first 50 items (with a "Showing the first 50 of N" note); Users has "Show more".

## Manual browser check: Sahyog Sehat (2026-12-08)
Production build, headless Edge at 390 px (phone) and 1280 px (desktop), local `Sahyog` database.
- Empty state: before anything was published, `/api/sehat/current` gave 204, no floating card, `/sehat` showed "No article yet".
- Admin: empty form names the three missing fields; "Save draft" saved (toast, form became "Your draft"); the draft was not visible publicly (204) and no card appeared; "Publish" asked for confirmation and the article went live.
- Visitor and member (Test Asha Devi): card on home, Find Help, My Requests and Give Help with category and title; tapping it opens `/sehat` with category, date, text with line breaks and the disclaimer. Card hidden on `/sehat`, `/login`, `/register`, `/give/new`, `/give/{id}/edit` and admin pages. On phones it sits 7 px above the tab bar; pages get extra bottom space so the last content stays above it. Closing it keeps it closed on other pages; the nav link still opens the article.
- Editing the live article ("Save changes", confirmed) changed the text at once and kept the published date. Publishing a new article replaced it everywhere; editing the replaced article gave 409; no draft left.
- No console errors; the only failed HTTP call was the intentional 409.
