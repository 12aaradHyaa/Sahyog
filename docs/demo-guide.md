# Sahyog demo guide (Lucknow, Uttar Pradesh)

> **Public demo (Docker + Cloudflare tunnel):** use the Docker demo dataset and its accounts in `demo-data.md` (Asha, Meera, Seva Trust, three waiting organisations, four problems). The scenarios below work the same way there; the account names and request numbers in this guide belong to the local `Sahyog` database.

A short, safe order for showing Sahyog to evaluators on the local app (`http://localhost:4200`, API on `localhost:5213`). Passwords are not written here: use the ones you set when you created each account.

Before you start:
- Start the app from the repository root, in two terminals:
  ```
  dotnet run --project backend/Sahyog.Api --launch-profile http
  ```
  ```
  cd frontend
  npm start
  ```
  If a window is narrower than 992 px, the menu is the tab bar at the bottom (Find Help, Give Help, Requests, Sehat, Profile) instead of the top bar.
  Then open http://localhost:4200 in a normal window and a private window, so two people can be logged in at the same time (for example the receiver in one and the giver in the other).
- The 7 Lucknow demo listings (#8-#14) were added on 2026-12-09. See "Demo data" at the end.
- Use a **different listing for each scenario**, so the scenarios do not affect each other.

## Accounts

| Role in the demo | Account (name, phone ending) | Type and status | Notes |
|---|---|---|---|
| Receiver (asks for items) | Test Asha Devi, ...2142 | Individual member | Has no listings. Already has request #1 (Approved, Pune rice) under "In progress" and #8, #9 Completed. |
| Giver 1 | Test Meera Joshi, ...2650 | Individual member | Owns the Pune/Mumbai listings 1-6, "BABY DIAPER" in Lucknow (#7), and 3 demo listings. |
| Giver 2 | Test Ravi Kumar, ...6140 (organisation **Test Seva Trust**) | Organisation, **already Verified** | Shows the Verified badge. Owns 4 demo listings. |
| Admin | Sahyog Admin, ...0001 | Admin (also a member) | Profile location: Uttar Pradesh, Lucknow, PIN 226028 (set by the user through the Profile page on 2026-12-09; area name still "Admin"). Already has one Pending request (#10) for Meera's "BABY DIAPER". So Meera's "Requests" list also shows #10 and Farah Khan's #6 (2 packs asked, 1 left: approving it is refused with "only 1 left", a rule you can show). |
| Organisations waiting for verification | Test Sakhi Mahila Mandal (contact Test Sunita Rao, ...5952), Test Annapurna Food Bank (Test Kiran Patil, ...9962), Test Gyan Deep Education Trust (Test Ravi Shinde, ...8150) | Organisation, **Pending** | Ready-made for Admin -> Organisations; see "Ready-made admin data" below. |

Other "Test ..." accounts (Kiran Patil ...5863, Farah Khan, John Dsouza) belong to earlier tests in Pune and are the requesters in the ready-made problem cases. Leave them alone.

## Recommended order (about 10 minutes)

1. **Find Help as a visitor** (logged out). Open Find Help ("Find help near you"): it says "Showing items from all locations", so Lucknow, Pune and Mumbai items all appear (12 items).
   - Open "PIN code or area", type **226024** and press "Search PIN": only the Aliganj rice is shown ("Showing items with PIN code 226024"). Try **226016** (Indira Nagar jackets) and **226010** (Gomti Nagar ORS). Explain: PIN search is an exact match, not "nearby".
   - Type **226011**: "Nothing listed with PIN code 226011 right now", with a "Browse all locations" button.
   - Choose Uttar Pradesh and then Lucknow, and press "Show items in this area": the 8 Lucknow items ("Showing items in Lucknow, Uttar Pradesh"). The PIN box is cleared, because a place is chosen one way or the other, never both.
   - Press "Browse all locations": every place comes back, and any words or category you chose stay.
   - Logged in, it is the same: nobody's profile location (not even the admin's) is used as a filter.
   - Open an item: the giver's phone and address are hidden ("Log in to see the phone number."), and instead of the request form there are "Log in" and "Join Sahyog" buttons. Explain: the API does not send the phone at all, so it is not hidden in the page either; asking without a login is refused by the API (401).
   - Press "Log in" there and log in as Asha: you land back on the same item, now with the phone, Call and WhatsApp buttons and the request form.
2. **Scenario A**: a successful request.
3. **Scenario B**: a declined request.
4. **Scenario C**: a reported problem and the admin decision, both outcomes.
5. **Scenario D**: organisation verification (optional; it creates a new account).
6. **Sahyog Sehat**: the floating card, then the article page (optional).

## Scenario A: successful request

Listing: **"Rice, 5 kg bags (unopened)"**, giver Meera, 6 bags, Aliganj 226024.

| Step | Who | Screen and action | Status after | Rice bags available |
|---|---|---|---|---|
| 1 | Asha | Find Help, filter to Lucknow, open the rice | - | 6 |
| 2 | Asha | "Ask for this item", quantity 2, a short message, "Send request" | Waiting for reply (Pending) | 6 (nothing reserved yet) |
| 3 | Meera | Give Help -> "Requests": Asha's request is shown, but her phone is still hidden | Pending | 6 |
| 4 | Meera | "Approve". Asha's phone is now shown so they can arrange the handover | Approved | **4** (2 reserved) |
| 5 | Meera | "I have given it", then confirm | Handed over | 4 |
| 6 | Asha | My Requests -> the request -> "I have received it", then confirm | **Completed** | 4 |

Show the history on the request page: four steps, each with who and when.

## Scenario B: declined request

Listing: **"Woollen blankets"**, giver Test Seva Trust, 10 pieces, Charbagh 226004.

| Step | Who | Action | Status after | Blankets available |
|---|---|---|---|---|
| 1 | Asha | Ask for 3 | Waiting for reply | 10 |
| 2 | Seva Trust | Give Help -> Requests -> "Decline", optional reason (e.g. "Kept for an old-age home"), "Decline request" | **Not approved** (Rejected) | **10** (unchanged: nothing was reserved) |

Asha sees the reason in the history. No buttons are left for anyone.

## Scenario C: problem reported, admin decides

Two separate requests, one for each outcome.

**C1, decided as "Received":** listing **"Atta (wheat flour), 10 kg bags"**, giver Test Seva Trust, 8 bags.

| Step | Who | Action | Status after | Atta bags available |
|---|---|---|---|---|
| 1 | Asha | Ask for 1 | Waiting for reply | 8 |
| 2 | Seva Trust | Approve, then "I have given it" | Handed over | **7** |
| 3 | Asha | "I did not receive it", note (e.g. "Nobody was at the office"), "Report problem" | **Problem reported** (Disputed) | 7 |
| 4 | Admin | Admin -> overview card for problems -> "Requests that need a decision" -> "Review" | Disputed | 7 |
| 5 | Admin | Read the history (Asha's note) and both people's names, areas and phone numbers. Choose "The item was received (request completed)", write a reason, "Close this case", then confirm | **Completed** | 7 |

**C2, decided as "Not received":** listing **"ORS sachets, sealed box"**, giver Meera, 20 sachets. Repeat steps 1-4 asking for 5 (available goes 20 -> **15** at approval), then choose "The item was not received (close the request)" with a reason.

- Final status: **Closed - not received**. Available stays **15**.
- Why 15 and not 20: once the giver marks an item as handed over it counts as given (business rule), so a closed case does not put the quantity back.

Point out:
- The admin's reason appears in the history as "Sahyog team", for both people.
- The case leaves the problems list.
- A member cannot reach this page or call the resolve API (403).
- The admin cannot "close" a request that nobody reported. The API answers 409, and the button only appears when the API allows it.

## Scenario D: organisation verification (optional)

Three organisations are already waiting (see "Ready-made admin data"), so you can go straight to step 3 and approve or reject one of them. Registering one live (steps 1-2) is optional and shows what a waiting organisation sees.

1. In a private window: "Join Sahyog" -> Organisation. Use a new phone number, an organisation name, and a Lucknow address (e.g. Lucknow, Gomti Nagar, 226010).
2. After registering, the screen says "Your organisation is being checked by our team...". Give Help refuses to create a listing (the API answers 403), and asking for an item is refused too. On an item page it sees no phone number: "The phone number is shown once your account can give and ask for items."
3. Admin -> Organisations -> "Organisations waiting to be checked" -> "Approve" -> confirm.
4. In the organisation's window, **reload the page**. The profile is only refreshed when the app starts (known limitation). After that it shows "Verified organisation" and can list items. Its listings show the Verified badge.

This adds one real organisation account to the local database. Only do it if you are happy to keep it.

## Ready-made admin data (no need to log in as other users)

Added on 2026-12-09 with the user's approval, so the admin pages already have work in them. A dry run on a restored copy came first, then a copy-only backup taken immediately before (`Sahyog_before_admin_demo_apply_20261209.bak`, verified, in the same backup folder). One transaction, re-running changes nothing; checksums showed only the rows below changed.

**Admin -> Organisations: 3 waiting** (existing Pune test accounts, changed from individual to organisation; phone, password, roles, area and PIN unchanged):

| Organisation | Contact person | Address |
|---|---|---|
| Test Sakhi Mahila Mandal | Test Sunita Rao, ...5952 | Shop 3, Sai Complex, Wakad Road, Wakad, Pune 411057 |
| Test Annapurna Food Bank | Test Kiran Patil, ...9962 | 14 Datta Mandir Road, Wakad, Pune 411057 |
| Test Gyan Deep Education Trust | Test Ravi Shinde, ...8150 | Second floor, Kalewadi Phata, Wakad, Pune 411057 |

While pending they can log in but cannot list or ask for items and see no givers' phone numbers. Approve one ("Approve") and reject one with a reason to show both outcomes. Their earlier requests (#3 and #4, Approved; #5, Declined) now show the organisation name.

**Admin -> Problems: 4 waiting** (requests #11-#14). Each went the normal way: asked, approved by the giver, marked as given, then the requester reported a problem. The history shows every step and the requester's note.

| Request | Item (giver) | Requester | Qty | Problem reported | Suggested decision in the demo |
|---|---|---|---|---|---|
| #11 | Winter jackets, #10 (Meera) | Test John Dsouza | 2 | Nobody was at the Indira Nagar pickup point | Not received |
| #12 | Sanitary pads, #13 (Seva Trust) | Test Kiran Patil, ...5863 | 3 | Received one pack, not three | Your choice (shows a partial case needs a judgement) |
| #13 | Class 8 NCERT sets, #9 (Seva Trust) | Test Farah Khan | 1 | Got a Class 7 set | Received (the item was handed over, just the wrong one) |
| #14 | Rice, #1 Pune (Meera) | Test John Dsouza | 1 | Says it was never received | Not received |

- Approval reserved the quantity and handover counted it as given, so available went jackets 5 -> 3, pads 15 -> 12, NCERT 4 -> 3, Pune rice 4 -> 3. Resolving a case either way does not change these numbers (business rule).
- These requests also appear in Meera's and Test Seva Trust's "Requests" lists, as "Problem reported".
- The admin overview starts at 3 organisations and 4 problems waiting.
- There are no "Unconfirmed" cases (handovers not confirmed for 7 days): nothing in the database is old enough, and none were faked.
- Decisions made in the demo stay in the database. To get the cases back for another run, the database would have to be restored from the backup above (ask first: it replaces later changes).

## What to say honestly about limitations

- **Public only while the laptop runs.** The app runs in Docker on this laptop and is made public with a free Cloudflare Quick Tunnel (random `trycloudflare.com` address, new each time; steps in `deployment.md`). The Docker database is separate from the local `Sahyog` database and has its own demo dataset (`demo-data.md`).
- **Logging out** only removes the token from this browser; tokens last 7 days and the server has no way to cancel them.
- **Some admin tools are API-only:** password reset, hiding a listing, admin cancel.
- **Not shown on screen at once:**
  - a newly verified organisation sees the change after a page reload;
  - an expired login looks logged in until a reload.
- **Automatic expiry** runs every hour: pending requests expire after 14 days; handovers not confirmed in 7 days go to the admin. It is not visible in a short demo.
- **PIN search is an exact match,** not "near me": there is no GPS or distance search.
- **Not built:** no SMS/OTP phone check, no photos or maps, English only (Hindi is planned).

## Demo data

Added on 2026-12-09 with the user's approval: insert only, after a copy-only backup (`Sahyog_before_demo_20261209.bak` in SQL Server's default backup folder, `...\MSSQL17.SQLEXPRESS\MSSQL\Backup`). Existing users, roles, requests, history and listings 1-7 were checked unchanged afterwards. All are in Uttar Pradesh, district Lucknow. Profiles were not changed (Meera and Test Seva Trust still have Pune profile addresses; only the listings' pickup locations are in Lucknow).

| # | Owner | Title | Category | Quantity | Area, PIN |
|---|---|---|---|---|---|
| 11 | Meera | Rice, 5 kg bags (unopened) | Food | 6 bags | Aliganj, 226024 |
| 10 | Meera | Winter jackets for children (age 6-10) | Clothes | 5 pieces (now 3, see problem #11) | Indira Nagar, 226016 |
| 14 | Meera | ORS sachets, sealed box | Medicines | 20 sachets | Gomti Nagar, 226010 |
| 12 | Test Seva Trust | Atta (wheat flour), 10 kg bags | Food | 8 bags | Hazratganj, 226001 |
| 8 | Test Seva Trust | Woollen blankets | Blankets and Bedding | 10 pieces | Charbagh, 226004 |
| 9 | Test Seva Trust | Class 8 NCERT textbook sets | Books and Study Material | 4 sets (now 3, see problem #13) | Mahanagar, 226006 |
| 13 | Test Seva Trust | Sanitary pads, sealed packs | Hygiene and Sanitary Items | 15 packs (now 12, see problem #12) | Chowk, 226003 |

- The existing "BABY DIAPER" listing (#7, Chinhat 226028) was already correctly in Lucknow and was not changed.
- The existing Pune and Mumbai listings stay as they are, so they show that Sahyog works in more than one place.
- After a full rehearsal, the rice, blankets, atta and ORS have been used. Do the rehearsal on other listings (jackets 3 left, textbooks 3, pads 12), or note the new numbers before the real demo.
