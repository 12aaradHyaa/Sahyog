# Requirements

## Purpose
Connect people and organisations who have essential items (food, medicines, clothes, ...) with people who need them, and record every hand-over so the process is transparent.

Design principle: **if someone can use WhatsApp, they can use Sahyog.** Big buttons, everyday words, few choices per screen.

## Roles

| Role | Who | Can do |
|---|---|---|
| **Visitor** (not logged in) | Anyone | Browse and search listings (words, category, exact PIN or state/district), open a listing, read Sahyog Sehat. Sees item, quantity, category, locality, district, state, PIN and the Verified badge. Cannot see phone numbers or full addresses, and cannot ask for items (asked to log in or join, then brought back to the item). |
| **Member** | Anyone who registers (individual) | Give Help (list items), Find Help, ask for items, approve/reject requests for own items, confirm handovers. |
| **Organisation** | NGO, hospital, etc. registering as an organisation | Same as a member **after an admin verifies it**. Before that it can only view/edit its profile. Shows a "Verified" badge. |
| **Admin** | Platform staff (first admin created from configuration) | Verify/reject organisations, block/unblock users, resolve disputes, write and publish Sahyog Sehat (all with screens). Reset passwords, hide listings, see all requests and cancel suspicious requests: API only, no screen yet. Admins do **not** approve every request. |

There are only two technical roles (`Member`, `Admin`). "Organisation" is an account type with a verification status.

## Accounts
- Login with **mobile number + password**. Phone is required and unique; email is optional.
- Numbers are stored as `+91XXXXXXXXXX`, so any common format works ("98765 43210", "+91-98765-43210", "09876543210").
- Password: at least 8 characters. Account locks for 5 minutes after 5 wrong tries.
- No SMS OTP in Version 1. `PhoneNumberConfirmed` / `EmailConfirmed` fields are ready for it.
- Forgotten password: an admin sets a new one (self-service reset is a future feature).
- Registration asks for state + district (fixed lists), area, PIN code. Organisations must also give their name and full address.
- The profile location is only the account's own address. It is **not** used as a Find Help filter; each listing has its own pickup location.
- After logging in (or, for a person, joining) from an item page, the user is brought back to that item. A new organisation goes to its profile, which says it is being checked.

## Contact privacy rules

| Information | Visitor | Logged-in member who can take part | Giver, after approving a request |
|---|---|---|---|
| Listing: item, quantity, category, district, area, PIN | Yes | Yes | Yes |
| Giver's phone number | No | Yes | Yes |
| Organisation's full address | No | Yes | Yes |
| Individual giver's full address | No | Only if they chose "show my full address" (off by default) | Same |
| Requester's phone number | No | No | Yes, only to that giver, once approved: Approved, Handed over, Completed, Disputed, Unconfirmed, Closed - not received (`SharesRequesterContact` in `Domain/Enums.cs`). Hidden again if cancelled. Admins can always see it. |

These rules are applied **on the server**; hidden data is never sent to the browser (it is not in the API's JSON at all, so it cannot be found in the page source or the network tab). A logged-in account that cannot take part yet (organisation waiting for verification or rejected, or a blocked account) is treated like a visitor for contact details. Admins see contact details. Automated tests read the raw API responses to check this (`VisitorPrivacyTests`).

## Request life cycle

```
Pending --(giver approves)--> Approved --("I have given it")--> HandedOver --("I have received it")--> Completed
   |                             |                                  |
   |-(giver rejects)--> Rejected |-(cancelled)--> Cancelled         |-("I did not receive it")--> Disputed --> admin
   |-(requester cancels)-> Cancelled  (quantity restored)           |-(7 days, no reply)--------> Unconfirmed --> admin
   |-(14 days, no reply)--> Expired
   |-(listing closed)--> Rejected

Admin decides Disputed/Unconfirmed: Completed  or  ClosedNotReceived (reason required)
```

Business rules:
1. Quantity is **reserved when the giver approves** and **restored if the request is cancelled before handover**.
2. After handover the quantity counts as given, even if later disputed.
3. One **open** request (Pending/Approved/HandedOver) per member per listing (also enforced by a unique database index).
4. A request cannot ask for more than is available; approval re-checks it. Two simultaneous approvals cannot double-book (SQL Server rowversion).
5. A member can have at most **5 pending** requests at once.
6. Members cannot request their own items.
7. Giver can cancel an approved request (reason required).
8. Pending requests the giver never answers **expire after 14 days**. Handed-over requests not confirmed within **7 days become Unconfirmed** for admin review; they are **never completed automatically** (hourly background job).
9. **Late confirmation:** the receiver can still tap "I have received it" on an Unconfirmed request; it becomes Completed and the step is recorded in the history like any other.
10. **Closing a listing** automatically rejects its **Pending** requests only. **Approved** requests carry on and their reserved quantity stays reserved (nothing is released silently).
11. Every status change is stored in `RequestStatusHistory` with who/when/why.

## Scope (MoSCoW)

**Must have (Version 1)**: registration/login/profile; Give Help (create/edit/close listings); Find Help open to visitors (search and category filters; a place chosen either by exact PIN code or by state/district, never both; starts with all locations and never uses the user's profile location; zero-quantity listings hidden); request (login required); approve/reject; handover + receipt confirmation; dispute flow; My Requests; basic admin (organisations, users, requests, disputes); Docker deployment with a public URL (**not done yet**: see `architecture.md`, "Deployment").

**Should have**: health awareness corner, built as **Sahyog Sehat** (one featured plain-text article at a time, four categories, written and published by admins; readable by everyone, including visitors), admin password reset (done in the API, no screen), listing hide by admin (done in the API, no screen).

**Nice to have / later**: Hindi (code is ready for translations), maps (latitude/longitude columns exist, unused), SMS OTP, self-service password reset, listing photos, CI/CD, rich text articles.

## Non-functional
- Mobile-first, large tap targets, high contrast, simple English.
- Passwords hashed by ASP.NET Core Identity; JWT auth; server-side authorization and validation.
- Security limits (confirmed by the user 2026-12-04):
  - Login lasts **7 days** (JWT expiry).
  - **5 wrong passwords lock the account for 5 minutes** (Identity lockout).
  - Login/registration limited to **100 attempts per minute per connection** (high enough for evaluators sharing college Wi-Fi).
  - Max **5 pending requests** per member.
- Errors returned as friendly messages; internal details never exposed.
- Zero hosting cost.
