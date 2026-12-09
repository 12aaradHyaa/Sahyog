# API

Base URL locally: `http://localhost:5213`. Interactive explorer (development only): **http://localhost:5213/scalar**. Machine-readable spec: `/openapi/v1.json`.

All requests and responses are JSON. Enums are strings (`"Pending"`). Logged-in calls send `Authorization: Bearer <token>`.

## Errors
Problem-details JSON, for example:
```json
{ "status": 409, "title": "You have already asked for this item. Please check My Requests." }
```
Validation errors (400) also contain `errors: { "Phone": ["Please enter a valid 10-digit mobile number."] }`.
`401` = not logged in (or the token is invalid or expired), `403` = not allowed (or blocked / organisation not verified), `404` = not found, `409` = conflict (status changed, not enough quantity, duplicate), `429` = too many login attempts.

**Who may call what.** Endpoints marked "-" or "optional" work without a login (Find Help, listing details, reference data, Sahyog Sehat reading, register, login). Everything else needs a valid token (401 otherwise); admin endpoints also need the Admin role (403 otherwise). "participant" means logged in **and** allowed to take part: not blocked, and an organisation must be verified (403 otherwise).

## Endpoints

### Public / reference data
| Method | Path | Notes |
|---|---|---|
| GET | `/api/ping` | `{ status, database }` health check |
| GET | `/api/states` | List of states/UTs |
| GET | `/api/states/{stateId}/districts` | Districts of a state |
| GET | `/api/categories` | Item categories with icon names |

### Accounts
| Method | Path | Auth | Notes |
|---|---|---|---|
| POST | `/api/auth/register` | - | Body: fullName, phone, email?, password, accountType (Individual/Organisation), organisationName?, stateId, districtId, area, pinCode, addressLine?, showFullAddress. Returns `{ token, expiresAt, user }`. |
| POST | `/api/auth/login` | - | Body: phone, password. Returns `{ token, expiresAt, user }`. Register and login share a limit of 100 calls per minute per connection (setting `RateLimits:AuthPerMinute`). |
| GET | `/api/me` | yes | My profile (`canParticipate`, `organisationStatus`, `isAdmin`, ...) |
| PUT | `/api/me` | yes | Update name, email, location, address, showFullAddress (not phone/account type) |
| POST | `/api/me/change-password` | yes | Body: currentPassword, newPassword |

### Listings (Give Help / Find Help)
| Method | Path | Auth | Notes |
|---|---|---|---|
| GET | `/api/resources?search=&categoryId=&stateId=&districtId=&pinCode=&page=&pageSize=` | optional | Find Help. Only active listings with quantity left. Location uses the listing's own location: `pinCode` is an exact match; `stateId` and `districtId` both apply when given. A place is chosen by PIN **or** by state/district: `pinCode` with `stateId`/`districtId` is refused (400), as is an invalid PIN (6 digits, not starting with 0). No location = every place. `pageSize` at most 50. `provider.phone` / `provider.addressLine` are `null` and `contactHidden` is `true` unless the caller is a logged-in participant (or the owner, or an admin). |
| GET | `/api/resources/{id}` | optional | Details, same contact rules as the search. Closed or hidden listings (or a blocked / unverified owner) give 404 to everyone except the owner and admins; a listing with 0 left can still be opened. Owner also gets `pendingRequestCount`; a member gets `myOpenRequestId`. Every listing has a `version` (changes on every save). |
| GET | `/api/resources/mine` | yes | My listings |
| POST | `/api/resources` | participant | Body: categoryId, title, description?, quantity, unit, stateId, districtId, area, pinCode, addressLine? |
| PUT | `/api/resources/{id}` | owner | Same body, plus `version` (from the listing you are editing). If the listing changed since (e.g. a request was approved), answers **409** and nothing is saved. `quantity` is the amount available now (approved quantities are already taken out). |
| POST | `/api/resources/{id}/deactivate` | owner | Close listing; pending requests are rejected |
| POST | `/api/resources/{id}/activate` | owner | Show again (not if hidden by admin) |

### Requests
| Method | Path | Who | Notes |
|---|---|---|---|
| POST | `/api/requests` | participant | Body: resourceId, quantity, message?. 201 with the new request. Visitors get 401, non-participants 403; also 409 for a second open request on the same item, 400 for too much quantity, own item or a 6th pending request. |
| GET | `/api/requests/mine?filter=Open\|Closed\|All` | requester | My Requests |
| GET | `/api/requests/incoming?filter=&resourceId=` | giver | Requests for my listings |
| GET | `/api/requests/{id}` | requester, giver, admin | Includes `history`. Anyone else gets 404 (not 403), so request numbers cannot be probed. |
| POST | `/api/requests/{id}/approve` | giver | Reserves quantity |
| POST | `/api/requests/{id}/reject` | giver | Body: `{ note? }` |
| POST | `/api/requests/{id}/handed-over` | giver | "I have given it" |
| POST | `/api/requests/{id}/cancel` | requester (pending/approved) or giver (approved, note required) | Restores quantity if approved |
| POST | `/api/requests/{id}/received` | requester | "I have received it" -> Completed |
| POST | `/api/requests/{id}/not-received` | requester | Body: `{ note? }` -> Disputed |

Every request response contains `viewerRole` (Requester/Provider/Admin) and **`allowedActions`**: the exact buttons to show (`approve`, `reject`, `handed-over`, `cancel`, `received`, `not-received`, `admin-cancel`, `admin-resolve`).

### Sahyog Sehat
| Method | Path | Who | Notes |
|---|---|---|---|
| GET | `/api/sehat/current` | anyone (no login) | The featured article `{ id, category, title, content, publishedAt, updatedAt, isFeatured }`. **204 No Content** when nothing is published. Drafts are never returned. |
| GET | `/api/admin/sehat` | admin | `{ featured, draft }` (either may be null) for the editor |
| POST | `/api/admin/sehat` | admin | Body: `category` (`HomemadeRecipes` / `HealthFactsAndNews` / `InspiringStories` / `WellnessTips`), `title` (5-150), `content` (20-10000, plain text). Saves a **draft**. 409 if a draft already exists. |
| PUT | `/api/admin/sehat/{id}` | admin | Same body. Edits the draft or the featured article (shown at once). 409 for a replaced article. |
| POST | `/api/admin/sehat/{id}/publish` | admin | Draft becomes the featured article; the previous one stops being shown. 409 if already published. |

Members get 403 and visitors 401 on `/api/admin/sehat`.

### Admin (role Admin)
| Method | Path | Notes |
|---|---|---|
| GET | `/api/admin/summary` | Counts for the dashboard |
| GET | `/api/admin/users?search=&organisationStatus=Pending&blocked=&page=&pageSize=` | Users / organisations waiting. Never contains passwords or tokens. |
| POST | `/api/admin/users/{id}/verify-organisation` | |
| POST | `/api/admin/users/{id}/reject-organisation` | Body: `{ note }` (required, shown to the organisation) |
| POST | `/api/admin/users/{id}/block` | Body: `{ note }` (required) |
| POST | `/api/admin/users/{id}/unblock` | |
| POST | `/api/admin/users/{id}/reset-password` | Body: `{ newPassword }` |
| POST | `/api/admin/resources/{id}/hide` | Body: `{ note }` (required) |
| GET | `/api/admin/requests?status=&needsReview=true&page=&pageSize=` | All requests; needsReview = Disputed + Unconfirmed |
| POST | `/api/admin/requests/{id}/cancel` | Body: `{ note }` (required) |
| POST | `/api/admin/requests/{id}/resolve` | Body: `{ itemWasReceived, note }` (note required). Only for Disputed or Unconfirmed requests (409 otherwise). `true` -> Completed, `false` -> ClosedNotReceived; quantity is not given back. |

## Example: log in and ask for an item
```http
POST /api/auth/login
{ "phone": "98765 43210", "password": "my-password" }

-> 200 { "token": "eyJ...", "user": { "displayName": "Asha", "canParticipate": true, ... } }

POST /api/requests
Authorization: Bearer eyJ...
{ "resourceId": 12, "quantity": 2, "message": "For my two children" }

-> 201 { "id": 40, "status": "Pending", "allowedActions": ["cancel"], ... }
```
