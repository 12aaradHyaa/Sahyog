# Demo data for the Docker database

The Docker database (`sahyog_sqldata`) starts with only the admin and reference data. `scripts/seed-demo-data.mjs` fills it with a realistic Lucknow (and one Pune) dataset, so the app looks used and every important workflow can be shown, including the admin's work.

It never touches the local `.\SQLEXPRESS` `Sahyog` database (see "Safety").

**Passwords are not in this file.** Every demo account uses `DEMO_USER_PASSWORD` from `.env`; the admin uses `ADMIN_PASSWORD` from `.env`. A local-only list of the logins with the demo password is in `demo-accounts.local.md` (repo root, ignored by git).

## How it works

The script is a small Node.js program that uses the **app's own API through nginx**, exactly like a person clicking in the website:
- accounts are created with `POST /api/auth/register`, listings with `POST /api/resources`;
- each request goes through its real steps: ask (`POST /api/requests`), the giver approves and marks it given, the receiver reports "I did not receive it", or the giver declines;
- the admin verifies one organisation and publishes the Sehat article through the admin API.

So every business rule applies (validation, quantities reserved on approval, who may do what), and every request history entry is genuine: written by the real status change, at the real time, by the real person. Nothing is written to the database directly.

## Running it

From the repository root, with the Docker stack running (`docker compose up -d`):
```
node scripts/seed-demo-data.mjs
```
Needs Node.js (already installed for the frontend) and, in `.env`: `ADMIN_PHONE`, `ADMIN_PASSWORD` (the existing admin; only used to log in) and `DEMO_USER_PASSWORD` (at least 8 characters).

The script prints one line per account, listing, request and article ("created", "already exists", or "left as it is") and ends with the admin overview counts.

## Safe to run again (idempotent)

| Item | How the script avoids duplicates |
|---|---|
| Accounts | Logs in first; registers only if the login fails. If the phone exists with another password, it stops without changing anything. |
| Verified organisation (Seva Trust) | Verifies only while it is still waiting. |
| Listings | Creates a listing only if its owner has none with the same title. Existing listings are never edited. |
| Requests | Looks for the requester's request on that listing. If none: creates it. If it exists: only moves it forward along its normal path; a request changed during a demo (for example a problem the admin decided) is left as it is. |
| Sehat article | Publishes it only if no article is published yet; never replaces one. |

Restarting Docker does not run the script, and running it again after a demo does not undo the demo (organisations the admin approved stay approved, decided problems stay decided). Tested: two runs in a row, a run after admin decisions, and a container restart all left the data unchanged.

## Safety

- It only talks to `http://localhost`, and stops unless the answer carries the `Server: nginx` header of the Docker web container. The development API (`dotnet run`, port 5213, the local SQL Server) has no nginx, so the script refuses it.
- It never deletes or edits existing data; it only adds data and moves its own requests forward.
- It never prints passwords.

## The dataset

### Accounts

| Login | Name | Account | Place |
|---|---|---|---|
| `ADMIN_PHONE` | Sahyog Admin | Admin (unchanged) | |
| 9000000101 | Asha Devi | Individual | Aliganj, Lucknow 226024 |
| 9000000102 | Meera Joshi | Individual | Aliganj, Lucknow 226024 |
| 9000000103 | John Dsouza | Individual | Indira Nagar, Lucknow 226016 |
| 9000000104 | Farah Khan | Individual | Gomti Nagar, Lucknow 226010 |
| 9000000105 | Kiran Patil | Individual | Wakad, Pune 411057 |
| 9000000201 | Ravi Kumar, **Seva Trust** | Organisation, **Verified** | Charbagh, Lucknow 226004 |
| 9000000202 | Sunita Rao, **Sakhi Mahila Mandal** | Organisation, **waiting** | Wakad, Pune 411057 |
| 9000000203 | Anil Verma, **Annapurna Food Bank** | Organisation, **waiting** | Hazratganj, Lucknow 226001 |
| 9000000204 | Ravi Shinde, **Gyan Deep Education Trust** | Organisation, **waiting** | Mahanagar, Lucknow 226006 |

The phone numbers are made up and only used as login names. Do not press Call or WhatsApp on them during a demo.

### Listings (13)

| # | Listing | Giver | Category | Started with | Available | Why |
|---|---|---|---|---|---|---|
| 1 | Rice, 5 kg bags (unopened) | Meera | Food | 6 bags | 6 | Live demo: successful request |
| 2 | ORS sachets, sealed box | Meera | Medicines | 20 sachets | 20 | Spare for a live problem case |
| 3 | Woollen blankets | Seva Trust | Blankets and Bedding | 10 pieces | 10 | Live demo: declined request |
| 4 | Atta (wheat flour), 10 kg bags | Seva Trust | Food | 8 bags | 8 | Spare for a live problem case |
| 5 | Folding wheelchair (used, good condition) | Seva Trust | Medical Equipment | 1 piece | 1 | Has a declined request |
| 6 | Winter jackets (adult, washed) | Meera | Clothes | 5 pieces | 3 | Problem case (2 given) |
| 7 | Baby diapers, size M | Meera | Baby Care | 3 packs | 3 | Request waiting for the giver |
| 8 | Toor dal, 1 kg packets | Meera | Food | 10 packets | 9 | Problem case (1 given) |
| 9 | Steel water bottles (new) | Meera | Household Items | 12 pieces | 11 | Approved request (1 reserved) |
| 10 | Sanitary pads, packs of 8 | Seva Trust | Hygiene and Sanitary Items | 15 packs | 12 | Problem case (3 given) |
| 11 | Class 8 NCERT book sets | Seva Trust | Books and Study Material | 4 sets | 3 | Problem case (1 given) |
| 12 | Notebooks, single line (new) | Seva Trust | Books and Study Material | 30 pieces | 28 | Completed request (2 given) |
| 13 | School bags (good condition) | Kiran | Books and Study Material | 4 pieces | 4 | A Pune listing |

Available = started with minus what was reserved (approved) or given (handed over). Checked for every listing.

### Requests (8), each with its real history

| # | Requester | Listing | Qty | Status | History (who) |
|---|---|---|---|---|---|
| 1 | John Dsouza | Winter jackets | 2 | **Problem reported** | asked (John), approved, given (Meera), "nobody was at the Indira Nagar pickup point" (John) |
| 2 | Kiran Patil | Sanitary pads | 3 | **Problem reported** | asked (Kiran), approved, given (Seva Trust), "received only one pack, not three" (Kiran) |
| 3 | Farah Khan | Class 8 NCERT sets | 1 | **Problem reported** | asked (Farah), approved, given (Seva Trust), "given a Class 7 set, not Class 8" (Farah) |
| 4 | John Dsouza | Toor dal | 1 | **Problem reported** | asked (John), approved, given (Meera), "never received it" (John) |
| 5 | Asha Devi | Notebooks | 2 | Completed | asked, approved, given, received |
| 6 | Asha Devi | Steel water bottles | 1 | Approved | asked, approved (Asha now sees Meera's phone, and Meera sees Asha's) |
| 7 | Farah Khan | Baby diapers | 2 | Waiting for reply | asked |
| 8 | Kiran Patil | Folding wheelchair | 1 | Not approved | asked, declined with a reason (Seva Trust) |

There are no "Unconfirmed" cases: those need 7 real days without confirmation, and no dates were faked.

### Sahyog Sehat

Published (Wellness Tips): "Staying warm and safe this winter".

### Admin overview after seeding

3 organisations waiting, 4 problems, 2 open requests, 13 active listings, 10 accounts, 1 completed request.

## Demonstrating with the admin account

Log in at the site with `ADMIN_PHONE` / `ADMIN_PASSWORD`. Open **Admin** (in the top bar; on a phone it is the small "Admin" button at the top right).

1. **Overview**: the cards show 3 organisations and 4 problems waiting, and 10 accounts.
2. **Organisations**: three are waiting, with contact person, phone, address and date joined.
   - **Approve** Gyan Deep Education Trust and confirm. It disappears from the list; it can now list items and gets the Verified badge. (Log in as 9000000204 in a private window and reload to show the change.)
   - **Reject** Annapurna Food Bank: write a reason ("Please send your registration certificate"), press Reject. The organisation sees the reason on its profile and still cannot give or ask.
   - Leave Sakhi Mahila Mandal waiting, to show the badge count going down from 3 to 1.
3. **Problems**: four cases. Press **Review** on one to see the full history with the receiver's note and both people's details.
   - Winter jackets (John): choose "The item was not received", write a reason, **Close this case**. Status becomes "Closed, not received".
   - Class 8 NCERT (Farah): choose "The item was received" (it was handed over, just the wrong class) with a reason. Status becomes "Completed".
   - Point out: the available quantity does not change either way (3 jackets, 3 sets), because handed-over items count as given. The admin's reason appears in both people's history as "Sahyog team".
4. **Users**: search "Kiran" or a phone number; show block/unblock (block needs a reason) if wanted.
5. **Sahyog Sehat**: the published article is shown; you can write a new draft and publish it.

Member scenarios (successful and declined requests, live problem reports) are in `demo-guide.md`; use the Docker accounts above instead of the local "Test ..." accounts: Asha as receiver, Meera and Seva Trust as givers, listings #1 (rice), #3 (blankets), #2 and #4 for a live problem.

## Starting again

Decisions made in a demo stay in the database. To get the waiting organisations and problems back, the Docker database has to be emptied and seeded again:
```
docker compose down -v
docker compose up -d
node scripts/seed-demo-data.mjs
```
`down -v` deletes the whole Docker database, including anything added through the app. The admin is created again from `.env` with the same password. Do this only when you are sure.
