# API contracts

Base URL in development: `http://localhost:5080`. Swagger: `/swagger`.

Every endpoint below needs a bearer token unless it says otherwise. Errors come back as
`ProblemDetails`; the status code mapping is in `docs/ARCHITECTURE.md`.

Each owner keeps their own section current **in the same commit** as the code it describes.

### A `400` carries codes as well as messages

Every validation failure, on every endpoint here, comes back as `ValidationProblemDetails`
with one extra member alongside the standard `errors`:

```json
{
  "status": 400,
  "title": "Validation failed",
  "errors": { "DateOfBirth": ["Date of birth must be 1900 or later, in the past, and at least 13 years ago."] },
  "errorCodes": { "DateOfBirth": ["PROFILE_DATE_OF_BIRTH_IMPLAUSIBLE"] }
}
```

Same keys, same order, one entry per message. **A client that shows the caller anything should
read the codes, not the messages.** FluentValidation is pinned to the invariant culture
(ADR-0012), so `errors` is English on every screen in all six languages - it is there for a
developer reading a response, and putting it in front of a participant is the gap #83 was filed
for. A rule with no code of its own still reports FluentValidation's default
(`NotNullValidator` and friends), so map the codes you know and fall back per field for the
rest. `errorCodes` was added by #158 and is additive: a caller that ignores it reads exactly
what it read before.

---

## Authentication - Intern 1

| Method | Path | Purpose | Needs a token |
| --- | --- | --- | --- |
| `POST` | `/api/auth/register` | create a participant account | no |
| `POST` | `/api/auth/register-organizer` | create an organizer account, unapproved | no |
| `POST` | `/api/auth/login` | exchange credentials for an access and refresh token | no |
| `POST` | `/api/auth/refresh` | rotate a refresh token | no |
| `POST` | `/api/auth/logout` | revoke a refresh token | no |
| `GET` | `/api/auth/me` | the caller's own profile | yes |
| `PUT` | `/api/auth/me` | update the caller's own name, email and profile fields | yes |

The claim names the rest of the application reads are fixed in
`Application/Common/Security/JwtClaimNames.cs`: `sub`, `name`, `email`, `role`. Inbound
claim mapping is switched off in the API, so a token must use exactly those names.

### `POST /api/auth/register`

```json
{ "name": "Pat Participant", "email": "pat@example.com", "password": "Passw0rd1" }
```

Always creates a `Participant` - there is no way to request another role through this
endpoint. Password: at least 8 characters, one uppercase letter, one lowercase letter, one
digit.

`200 OK` with the body shown under `/login` below.

| Status | When |
| --- | --- |
| `400` | a field fails validation |
| `409` | the email is already registered |
| `429` | more than 5 requests from this IP in 15 minutes - see ADR-0312 |

### `POST /api/auth/register-organizer`

```json
{
  "name": "Olivia Organizer",
  "organizationName": "Riverside Events Co.",
  "email": "olivia@example.com",
  "phone": "+90 555 123 45 67",
  "password": "Passw0rd1"
}
```

The organizer counterpart to `/register`: same password rule, same immediate sign-in
(`200 OK` with the body shown under `/login`), same rate limit and status table. Always
creates an `Organizer`, never anything else. The account is created with `isApproved: false`
- see ADR-0316. It can sign in immediately and use everything except submitting an event for
approval, which needs an Admin to approve the account first (`POST /api/organizers/{id}/approve`
below).

`phone`: 7-30 characters, digits, spaces, `+`, `-` and parentheses only.

| Status | When |
| --- | --- |
| `400` | a field fails validation |
| `409` | the email is already registered |
| `429` | more than 5 requests from this IP in 15 minutes - see ADR-0312 |

### `POST /api/auth/login`

```json
{ "email": "pat@example.com", "password": "Passw0rd1" }
```

`200 OK`:

```json
{
  "accessToken": "eyJhbGciOi...",
  "accessTokenExpiresAt": "2026-01-01T12:15:00+00:00",
  "refreshToken": "9c1f4b2a...",
  "refreshTokenExpiresAt": "2026-01-08T12:00:00+00:00"
}
```

| Status | When |
| --- | --- |
| `400` | a field fails validation |
| `401` | the email or password is wrong - the same message either way, so a caller cannot use this endpoint to discover which emails are registered |
| `429` | more than 10 requests from this IP in 5 minutes - see ADR-0312 |

### `POST /api/auth/refresh`

```json
{ "refreshToken": "9c1f4b2a..." }
```

The refresh token is single-use: the presented one is revoked and a fresh pair is issued in
the same request (see ADR-0100), so the response shape is identical to `/login`.

| Status | When |
| --- | --- |
| `400` | the field is missing |
| `401` | the token is unknown, expired, or was already used |

### `POST /api/auth/logout`

```json
{ "refreshToken": "9c1f4b2a..." }
```

`204 No Content`. Idempotent: an unknown or already-revoked token still answers `204`,
because signing out twice is not an error.

### `GET /api/auth/me`

`200 OK`:

```json
{
  "id": "01a05bd7-0000-7000-8000-000000000001",
  "name": "Pat Participant",
  "email": "pat@example.com",
  "role": "Participant",
  "createdDate": "2026-01-01T09:00:00+00:00",
  "dateOfBirth": "1995-06-01",
  "gender": "Female",
  "nationality": "UnitedKingdom",
  "nationalIdNumberMasked": "•••• 8901",
  "isProfileComplete": true,
  "organizationName": null,
  "phone": null,
  "isApproved": true
}
```

`dateOfBirth`, `gender`, `nationality` and `nationalIdNumberMasked` are `null` until the
profile is completed. `nationalIdNumberMasked` is never the number in full - see ADR-0104.
`gender` is one of `Female` / `Male` / `PreferNotToSay`; `nationality` is one of
`UnitedKingdom` / `Turkiye` / `Deutschland` / `Russia` / `Italia` / `Other` - the same
vocabulary the dashboard (#79) charts by, not an open list.

`organizationName` and `phone` are set only by `/register-organizer`, `null` for every other
role. `isApproved` is meaningful only for an `Organizer` - see ADR-0316 - and is `true` for
every other role.

### `PUT /api/auth/me`

```json
{
  "name": "Pat Participant",
  "email": "pat@example.com",
  "dateOfBirth": "1995-06-01",
  "gender": "Female",
  "nationality": "UnitedKingdom",
  "nationalIdNumber": "12345678901"
}
```

Not in the original planned surface; added alongside the feature since editing your own
name and email is the obvious counterpart to reading them. `200 OK` with the same body as
`GET /api/auth/me`.

`dateOfBirth`, `gender` and `nationality` may be `null` to leave that field unset.
`nationalIdNumber` behaves differently: `null` or blank **leaves the stored value
unchanged** rather than clearing it, since `GET` never returns it in full and there is
nothing genuine for a client to send back unedited otherwise (ADR-0104).

**`dateOfBirth` is floored at 1900** as well as being in the past and at least 13 years ago
(`ProfileRules.EarliestDateOfBirth`). A typo guard, not a claim about lifespan.

**`nationalIdNumber` is checked against `nationality`**, because ADR-0019 §5 calls this field
"TC kimlik **or** passport number" and the two formats do not overlap - see
`docs/BUSINESS_RULES.md` for the ruling and why it stops at shape rather than verifying a
checksum. Sending a number therefore requires a `nationality` in the same request or already on
file; `Turkiye` means exactly 11 digits, anything else 6 to 20 letters and digits.

| Status | When | `errorCodes` |
| --- | --- | --- |
| `400` | a date of birth before 1900, in the future, or under 13 years ago | `PROFILE_DATE_OF_BIRTH_IMPLAUSIBLE` |
| `400` | a `nationalIdNumber` with no `nationality` to interpret it | `PROFILE_NATIONALITY_REQUIRED_FOR_ID_NUMBER` |
| `400` | a `Turkiye` number that is not 11 digits | `PROFILE_TURKISH_IDENTITY_NUMBER_FORMAT` |
| `400` | a passport number outside 6-20 letters and digits | `PROFILE_PASSPORT_NUMBER_FORMAT` |
| `400` | any other field failing validation | FluentValidation's own default |
| `409` | the new email is already used by a different account | - |

### `POST /api/auth/me/password`

```json
{ "currentPassword": "OldPassw0rd", "newPassword": "NewPassw0rd" }
```

Not in the original planned surface either, same reasoning as `PUT /api/auth/me`. Requires
the current password - the access token proves who is asking, not that they still know it -
so a stolen but still-valid token cannot silently lock the real owner out. `204 No Content`.

| Status | When |
| --- | --- |
| `400` | the new password fails validation |
| `401` | the current password is wrong |

### `POST /api/auth/forgot-password`

```json
{ "email": "pat@example.com" }
```

`204 No Content` **whether or not the address is registered** - see ADR-0103. Nothing in the
response says which; the only difference an unknown address makes is that no row is written
and no mail is sent. Rate limited to 3 requests per 15 minutes per client IP.

| Status | When |
| --- | --- |
| `400` | the field is missing or not a valid email |
| `429` | the caller has already made 3 requests in the last 15 minutes |

### `POST /api/auth/reset-password`

```json
{ "token": "9c1f4b2a...", "newPassword": "NewPassw0rd" }
```

The token from the link the forgot-password email carries. Single-use - see ADR-0103.
`204 No Content`.

| Status | When |
| --- | --- |
| `400` | the new password fails validation |
| `401` | the token is unknown, expired, or was already used |

---

## Organizer accounts

| Method | Path | Purpose | Needs a token |
| --- | --- | --- | --- |
| `GET` | `/api/organizers` | the organizer directory, pending first | yes, Admin |
| `POST` | `/api/organizers/{id}/approve` | let the account submit events for approval | yes, Admin |

A separate queue from `GET /api/events/pending-approval` and its neighbours below - approving
an **organizer account** and approving one of their **events** are two different decisions.
See ADR-0316.

### `GET /api/organizers`

Query: `isApproved` (omit to see everybody), `page` (default 1), `pageSize` (default 20, max
100). Ordered pending-first, then newest-registered-first within each group.

`200 OK`:

```json
{
  "items": [
    {
      "id": "01a05bd7-0000-7000-8000-000000000002",
      "name": "Olivia Organizer",
      "organizationName": "Riverside Events Co.",
      "email": "olivia@example.com",
      "phone": "+90 555 123 45 67",
      "createdDate": "2026-09-22T09:00:00+00:00",
      "isApproved": false
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1,
  "hasPrevious": false,
  "hasNext": false
}
```

| Status | When |
| --- | --- |
| `400` | a field fails validation |
| `403` | the caller is not an Admin |

### `POST /api/organizers/{id}/approve`

No body. `200 OK` with the same shape as one item above, `isApproved: true`. Idempotent - an
already-approved account answers `200` and does nothing, rather than erroring.

| Status | When |
| --- | --- |
| `403` | the caller is not an Admin |
| `403` | `{id}` is not an Organizer account |
| `404` | no such account |

---

## Events, venues, categories - Intern 2

### `GET /api/events`

The participant-facing list, soonest first. **Anonymous.** No token is needed - this is the
catalogue, and it is the first thing a visitor sees. Drafts are excluded by the query itself,
so rule 1 does not depend on the caller passing a filter, or on there being a caller.

Query: `search` (matches the title, ignoring case), `categoryId`, `venueId`, `city`,
`status`, `startingFrom`, `startingBefore` (both compared against the event's start),
`timeframe`, `minPrice`, `maxPrice`, `page` (default 1), `pageSize` (default 20, max 100).

`city` names one of the 81 provinces (ADR-0210), and any spelling of one is accepted:
`city=Istanbul`, `city=İstanbul`, `city=istanbul` and `city=ISTANBUL` are the same query, so
links written against the form documented here before #97 keep working. It is a filter chosen
from a list, not a search - `city=Ista` matches nothing, and neither does `city=Konyaaltı`,
which is a real place and a district of Antalya rather than a province.

A value that names no province is **`400`**, not an empty page - the same shape as an inverted
date or price range, and for the same reason: no event can ever be in Atlantis, so an empty
list would read as an answer instead of a typo. `GET /api/cities` is the list.

`timeframe` is `Upcoming` or `Past`, and it splits on the event's **end date, not its
status** (ADR-0020 §7). `Upcoming` is everything that has not finished, an event running right
now included; `Past` is everything that has. Left out, both sides are listed.

Status is a different question and the two simply AND, which is the point of keeping them
apart: `status=Completed&timeframe=Upcoming` is a real and non-empty query - a transition can
lag, so an event can read `Completed` before its end date arrives. A cancelled event is not
on this list at all, so `status=Cancelled` is refused rather than answered with an empty page.

The boundary is half-open, the same convention as venue occupancy (ADR-0202): an event owns
`[startDate, endDate)`, so at exactly `endDate` it is already past. That is why a talk may
start at noon in a room a workshop vacated at noon, and the split agrees with it.

`minPrice` and `maxPrice` are **inclusive** bounds in lira, and either may stand alone. A
range rather than named bands, which #107 left open: band thresholds have to be chosen before
there is any spread of real prices to choose them from, and a band that turns out wrong is
worse than a plain range because it looks like somebody decided it. Bands are a range with the
numbers filled in by the caller, so a panel can still offer them without a second parameter.

**`maxPrice=0` is how you ask for free events**, and it works because free is a price of zero
rather than a separate concept (ADR-0020 §3). There is deliberately no `free=true` — it would
be a second way to say the same thing, and the two would eventually disagree.

| Status | When |
| --- | --- |
| `400` | a negative bound, or `maxPrice` below `minPrice` |
| `400` | a `timeframe` that is neither `Upcoming` nor `Past` |

An inverted range is refused rather than answered with an empty page, the same as the date
range above and for the same reason: it can only ever be empty, so answering it would hide the
mistake instead of reporting it.


`200 OK`:

```json
{
  "items": [
    {
      "id": "01a05bd7-0000-7000-8000-000000000030",
      "title": "Angular and .NET Meetup",
      "categoryId": "01a05bd7-0000-7000-8000-000000000020",
      "categoryName": "Software",
      "venueId": "01a05bd7-0000-7000-8000-000000000010",
      "venueName": "Main Auditorium",
      "startDate": "2026-10-15T10:00:00+00:00",
      "endDate": "2026-10-15T14:00:00+00:00",
      "registrationStartDate": "2026-09-15T00:00:00+00:00",
      "registrationEndDate": "2026-10-15T10:00:00+00:00",
      "capacity": 100,
      "price": 0,
      "status": "Published",
      "rejectionReason": null,
      "coverImageUrl": "https://cdn.example.com/events/meetup-cover.jpg",
      "posterImageUrl": "https://cdn.example.com/events/meetup-poster.jpg"
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1,
  "hasPrevious": false,
  "hasNext": false
}
```

| Status | When |
| --- | --- |
| `400` | `status=Draft`, `status=PendingApproval`, `status=Cancelled`, an inverted date range, or a page size over 100 |

A cancelled event is gone from the catalogue. The row stays in the database - tickets, the
audit trail, the room being free again all still need it - but it is not listed, and asking
for `status=Cancelled` is refused the same way `status=Draft` is.

### `GET /api/events/cities`

The provinces something is actually on in, in the canonical list's own order. **Anonymous.**

What the events list's city filter offers. Deliberately **not** `GET /api/venues`, which the
filter used to be built from: that is the admin's catalogue, it holds rooms nothing is booked
in, and reading it needs an account - so the filter came out empty for anybody signed out.
This answers the question the filter actually asks and exposes strictly less: a city name that
already appears on an event anybody can open.

A **draft's** city is not in here, and neither is a submitted one's, and neither is a
cancelled one's. Same visibility rule the list applies, and it matters more quietly here: a
draft is absent from the list either way, but its province appearing in the filter would say
somebody is running something there.

No query parameters: it answers the same thing for every caller, which is what lets it be read
without an account.

`200 OK`:

```json
[
  { "ordinal": 7, "name": "Ankara", "slug": "ankara" },
  { "ordinal": 8, "name": "Antalya", "slug": "antalya" },
  { "ordinal": 40, "name": "İstanbul", "slug": "istanbul" }
]
```

Same shape as `GET /api/cities`, so a screen reads both the same way - a subset of that list
rather than a different idea of what a province is. `name` is what `GET /api/events?city=`
expects back. An empty array is a normal answer: nothing is published yet.

Display order belongs to the caller. The events list sorts these with Turkish collation, which
is where the language is known - a bare sort puts Çanakkale and İstanbul after Zonguldak.

### `GET /api/events/trending`

The most-favourited **published** events, most first - the "other people's favourites" row on
My favourites and the "most liked events" row on the cart. **Anonymous.**

A signed-in caller's own favourites are excluded: the point of this list is what OTHER
participants like, not a mirror of the caller's own favourites screen. Nothing is excluded for
an anonymous caller - there is no caller to exclude for.

Only `Published` events can appear, however many people favourited them before or after -
nothing here can be bought, so nothing unpublished belongs in a list built to sell tickets.

Query: `take` (default 12, clamped to 1-50 rather than refused - a caller asking for an
unreasonable number gets a reasonable one back).

`200 OK`:

```json
[
  {
    "id": "01a05bd7-0000-7000-8000-000000000030",
    "title": "Angular and .NET Meetup",
    "categoryName": "Software",
    "categorySlug": "software",
    "venueName": "Main Auditorium",
    "venueCity": "İstanbul",
    "startDate": "2026-10-15T09:00:00+00:00",
    "price": 25,
    "coverImageUrl": "https://cdn.example.com/events/meetup-cover.jpg",
    "favouriteCount": 4
  }
]
```

`favouriteCount` is what the list is sorted by, and the figure the carousel shows as social
proof ("4 people favourited this"). An empty array is a normal answer: nobody has favourited
anything published yet, or the caller has already favourited everything anyone else has -
either way the carousel that calls this hides itself rather than showing an empty row.

### `GET /api/events/mine`

The events the caller runs, **drafts and cancelled events included**, newest first - the
organizer's grid. **Organizer or Admin.** An admin gets every event, called-off ones too.
`status=Cancelled` filters this list; it is refused on the public catalogue instead.

The organizer is taken from the token, so there is no id to pass and none to tamper with.

Query: `search`, `status`, `page`, `pageSize`. Same shape as the list above.

### `GET /api/events/{id}`

One event in full. **Anonymous**, with one exception.

`200 OK`:

```json
{
  "id": "01a05bd7-0000-7000-8000-000000000030",
  "title": "Angular and .NET Meetup",
  "description": "Hands-on sessions on Angular 22 and .NET 10.",
  "coverImageUrl": "https://cdn.example.com/events/meetup-cover.jpg",
  "posterImageUrl": "https://cdn.example.com/events/meetup-poster.jpg",
  "organizerId": "01a05bd7-0000-7000-8000-000000000002",
  "organizerName": "Olivia Organizer",
  "categoryId": "01a05bd7-0000-7000-8000-000000000020",
  "categoryName": "Software",
  "categorySlug": "software",
  "venueId": "01a05bd7-0000-7000-8000-000000000010",
  "venueName": "Main Auditorium",
  "venueAddress": "Teknopark Istanbul, Pendik, Istanbul",
  "venueCapacity": 250,
  "startDate": "2026-10-15T10:00:00+00:00",
  "endDate": "2026-10-15T14:00:00+00:00",
  "registrationStartDate": "2026-09-15T00:00:00+00:00",
  "registrationEndDate": "2026-10-15T10:00:00+00:00",
  "capacity": 100,
  "price": 249.50,
  "status": "Draft",
  "rejectionReason": null,
  "requiredAttendeeFields": ["FirstName", "Gender", "Surname"],
  "createdDate": "2026-09-01T07:30:01.52+00:00"
}
```

| Status | When |
| --- | --- |
| `404` | no such event, **or it is a draft / pending approval and the caller is not its organizer or an admin**, **or it is cancelled and the caller neither manages it nor holds a non-cancelled ticket** |

A draft answers `404` rather than `403` on purpose: a `403` would confirm that a draft with
that id exists. A cancelled event is off the catalogue, but it is still answered to the
organizer who called it off, an Admin, and a participant who still holds a seat. Everybody
else, including an anonymous caller, gets the same `404` an unknown id gets.

A caller with no token gets that same `404`, not the `401` a missing token usually produces.
Either code on its own gives nothing away; the two differing would, because then a draft id
and an unknown id could be told apart by anyone who tried both.

### `POST /api/events`

Creates an event as a **Draft**. **Organizer or Admin.** The organizer is taken from the
token, so there is no organizer id in the body, and the status is not accepted either.

```json
{
  "venueId": "01a05bd7-0000-7000-8000-000000000010",
  "categoryId": "01a05bd7-0000-7000-8000-000000000020",
  "title": "Angular and .NET Meetup",
  "description": "Hands-on sessions.",
  "coverImageUrl": "https://cdn.example.com/events/meetup-cover.jpg",
  "posterImageUrl": "https://cdn.example.com/events/meetup-poster.jpg",
  "startDate": "2026-10-15T10:00:00+00:00",
  "endDate": "2026-10-15T14:00:00+00:00",
  "registrationStartDate": "2026-09-15T00:00:00+00:00",
  "registrationEndDate": "2026-10-15T10:00:00+00:00",
  "capacity": 100,
  "price": 249.50,
  "requiredAttendeeFields": ["Gender", "Nationality"]
}
```

`201 Created` with the event, and a `Location` header pointing at `GET /api/events/{id}`.

| Status | When |
| --- | --- |
| `400` | empty title, title over 250, description over 8000, **a missing or blank `coverImageUrl` or `posterImageUrl`, or either over 1000**, capacity below 1, an event that ends before it starts, registration still open after the start, a negative price or one with more than two decimal places, or an attendee detail outside the vocabulary |
| `403` | the caller is not an Organizer or an Admin |
| `404` | no such venue, or no such category |
| `409` | the capacity exceeds the venue, or the venue is already taken for those hours |

Rule 3 is written as a bar on publishing and is checked at submission, where the room is
claimed. It is checked here too,
so an organizer is told now rather than after filling in a draft that can never leave Draft.

### `PUT /api/events/{id}`

Rewrites the details. **Its organizer, or an Admin.** The status is not changed here.

Same body as the create, without the id. `requiredAttendeeFields` must match what the event
already collects unless it is still a `Draft` - see below.

| Status | When |
| --- | --- |
| `400` | the same field rules as the create |
| `403` | the caller does not run this event |
| `404` | no such event, venue or category |
| `409` | not editable, the capacity exceeds the venue, the capacity is below the tickets already held, the venue is taken, or the attendee details would change on an event that is no longer a `Draft` |

A `Completed` or `Cancelled` event is not rewritten: one is a record of what happened and
the other is closed.

The capacity may not drop below the tickets already held. Held means `Active` or
`CheckedIn` - a cancelled ticket returned its seat and does not keep the capacity up.


### The two photographs

**Both are required, on create and on update** (ADR-0212). They are two different pictures,
not one at two sizes:

- `coverImageUrl` - the wide banner across the top of the event page
- `posterImageUrl` - the portrait artwork beside the description

```json
"coverImageUrl": "https://cdn.example.com/events/meetup-cover.jpg",
"posterImageUrl": "https://cdn.example.com/events/meetup-poster.jpg"
```

Both are on the list shape as well as the detail one - scalar columns, so no join per row,
unlike `requiredAttendeeFields`. A card shows the cover; the poster is there so the page the
card opens does not read the row again.

**An update that blanks one is a `400`, not a silent null.** The two rules are separate, so
the response names the photograph that is missing rather than saying "an image is required" on
a form that has two of them. A value of nothing but whitespace is refused the same way - it is
not trimmed into an empty column.

Each is at most 1000 characters. URLs rather than uploads: decided on #194.

### The ticket price

**This is the field #108, #109 and #110 build against.** Every event carries one, and it is on
the list shape as well as the detail one — a scalar column, so no join per row, unlike
`requiredAttendeeFields`.

```json
"price": 249.50
```

| | |
| --- | --- |
| Type | `numeric(10,2)` in the database, `decimal` in C#, a JSON number on the wire |
| Range | `>= 0`. **Zero means free** |
| Nullable | **No.** "We do not know the price" is not true of any event |
| Currency | Turkish lira, always. There is no currency field (ADR-0020 §2) |

**Zero is free, and free is not a special case — including in the flow.** A free event is put
in the cart and checked out like any other; its total simply comes to zero, and the payment step
confirms the order rather than collecting a card (ADR-0507, which withdrew ADR-0020 §3's
separate free-event path). Every event that existed before this field was added has `price: 0`,
which is what keeps every flow that works today working.

**No endpoint changed for that.** `POST /api/checkout` already issued a zero-priced line, and
`POST /api/events/{id}/tickets` stays — it is free registration's own endpoint, still called
directly by the register button. What changed is which one the participant's screen calls
(#110/#161).

**Never floating point.** `decimal` and `numeric(10,2)` everywhere, because money that does not
add up exactly becomes a total nobody can reconcile — and the reconciling happens on the live
dashboard and the organizer reports, two modules away from where the mistake would be made.

**A ticket does not read this to find out what it cost.** It carries its own `pricePaid`,
written when it was issued (ADR-0020 §1, Intern 3's column). Joining to the event instead would
mean an organizer raising the price in March silently rewrites what somebody paid in January,
and the revenue figures change without a row being touched. Same seam as the attendee details,
failing the same way.

**Formatting belongs to the client.** The API sends a number; the symbol, the grouping and the
decimal separator follow the chosen language.

| Status | When |
| --- | --- |
| `400` | a negative price, or more than two decimal places |

Two decimal places are rejected rather than rounded: `10.005` silently becoming `10.01` is a
price the organizer never typed and would never be told about.

### The attendee details an event collects

**This is the shape #78 and #79 read.** Every event carries a set of attendee details that
registration must collect. The organizer chooses it on the event form; it is the only thing
that causes a participant to be asked for any of them.

The vocabulary is fixed and closed:

| Value | Collected as | Notes |
| --- | --- | --- |
| `FirstName` | text | always collected |
| `Surname` | text | always collected |
| `DateOfBirth` | a date | **not an age.** The age is derived where it is shown, and the dashboard's age-band chart is gated on this member |
| `Gender` | a small enum, including a "prefer not to say" | |
| `Nationality` | a fixed list of the six languages' nationalities plus `Other` (ADR-0019) | |
| `IdNumber` | text, **write-only** | a TC kimlik or passport number; see below |

`requiredAttendeeFields` appears on `GET /api/events/{id}` and on the body of `POST` and
`PUT /api/events`. It is **not** on the list shapes - `GET /api/events` and
`GET /api/events/mine` - because a list row has no use for it and it costs a join per row.
Ask for the event.

**Reading it.** Treat it as a set: ask whether a field is in it, not where. The order is
stable but is the stored name's, not the vocabulary's, so it comes back alphabetically:
`["FirstName", "Gender", "IdNumber", "Nationality", "Surname"]`.

**Writing it.** Send the fields you want. Anything outside the vocabulary is `400`, whether
it arrives as an unknown number or an unknown string.

`FirstName` and `Surname` are **always collected**, and are added to whatever you send, so:

- an absent or empty `requiredAttendeeFields` stores `["FirstName", "Surname"]`, never nothing;
- the set is never empty, and both names are always in it;
- sending them explicitly changes nothing, and sending one twice stores it once.

They are not optional because a ticket bought for a friend has no profile to take a name
from, and a ticket with nobody's name on it is of no use at the door. The form shows them
ticked and locked.

**The set is fixed once the event leaves `Draft`** - see ADR-0207. Submission is the seam,
the same one that claims the venue (ADR-0206), because it is the last moment the organizer
is the only person affected. A `PUT` that would change the set on anything but a `Draft` is
`409`:

| Status | When |
| --- | --- |
| `409` | the `PUT` changes the set and the event is no longer a `Draft` |

Re-sending the **same** set is not a change, so an organizer renaming a published event is
not refused - order and duplicates are ignored in that comparison. A rejected event returns
to `Draft` and its set becomes editable again, which is what makes "collect an ID number
too" something an Admin can ask for and an organizer can act on.

**The ID number is the sensitive one**, and three things about it are settled (ADR-0019):

- **Never collected unless the event asked for it.** Not collected-and-hidden - never sent,
  never stored. Ticking this box is the only thing in the system that causes anyone to be
  asked for one.
- **Masked in responses**, last four digits only, and never read back unmasked by the API.
- **Never charted, never logged or in the audit trail, and not in the CSV export**
  (ADR-0303).

### The four lifecycle actions an organizer has

All four answer `200 OK` with the event, and all four are **its organizer, or an Admin**.

| Method | Path | Moves it to |
| --- | --- | --- |
| `POST` | `/api/events/{id}/submit-for-approval` | `PendingApproval` |
| `POST` | `/api/events/{id}/close-registration` | `RegistrationClosed` |
| `POST` | `/api/events/{id}/complete` | `Completed` |
| `POST` | `/api/events/{id}/cancel` | `Cancelled` |

**There is no organizer-facing publish endpoint.** An event reaches `Published` only through
an Admin approving it - `POST /api/events/{id}/approve`, documented under Intern 4 below.
ADR-0016 is the decision; this table is what it looks like from the organizer's side.

The transitions the lifecycle allows:

```
Draft               -> PendingApproval, Cancelled
PendingApproval     -> Published, Draft, Cancelled     (the first two are an Admin's)
Published           -> RegistrationClosed, Completed, Cancelled
RegistrationClosed  -> Completed, Cancelled
Completed           -> nothing
Cancelled           -> nothing
```

Anything else is `409`, including a transition to the status the event is already in, and
including `Draft -> Published` for **everyone, an Admin included** - an Admin who wrote an
event submits it and then approves it.

There is exactly one way back to `Draft`, and it is an Admin rejecting a submission. A
published event has been seen by participants and still cannot return.

| Status | When |
| --- | --- |
| `403` | the caller does not run this event |
| `404` | no such event |
| `409` | the transition is not allowed, or - for submit - the event exceeds its venue or the venue is taken |

**Submitting is the moment an event claims its venue**, not approving - see ADR-0206. A draft
holds nothing, so two organizers may both be sketching the same evening; whichever submits
first takes the room and the second is refused, to the organizer who can still move it rather
than later to an Admin who cannot. Cancelling gives the room back, and so does a rejection,
because the event lands in `Draft`.

A rejected event carries `rejectionReason` on both the detail and the list shapes until it is
submitted again, which clears it.

Venue occupancy treats each event as `[start, end)`, so a workshop ending at 12:00 and a
talk starting at 12:00 do not collide. That is how a room is actually used.

### `GET /api/cities`

The 81 provinces of Türkiye, in the order the Ministry lists them. **Anonymous.** It is the events list's city
filter, and a catalogue anybody can read but nobody can narrow is only half a front door. Not
paged: it fills a picker and it is 81 rows.

Reference data the product ships, so this is the whole of it - there is no POST, PUT or
DELETE, and there will not be (ADR-0210). `slug` is on the wire so a screen can match what
somebody is typing without re-implementing the Turkish folding rules.

`200 OK`:

```json
[
  { "ordinal": 1, "name": "Adana", "slug": "adana" },
  { "ordinal": 4, "name": "Ağrı", "slug": "agri" },
  { "ordinal": 38, "name": "Iğdır", "slug": "igdir" },
  { "ordinal": 39, "name": "Isparta", "slug": "isparta" },
  { "ordinal": 40, "name": "İstanbul", "slug": "istanbul" }
]
```

Those five are worth reading together: `Iğdır` and `Isparta` begin with a dotless capital I
and `İstanbul` with a dotted one, and all three fold to a slug beginning `i`. That is the
whole reason the slug is computed by a character table rather than by `ToLower`.

### `GET /api/venues`

The venue list, alphabetical. **Any signed-in user** - an organizer cannot be offered a
venue selector otherwise.

Query: `search` (matches name or address, ignoring case), `page` (default 1), `pageSize`
(default 20, max 100).

`search` does **not** look at `city`, even though every venue carries one. Searching
"Istanbul" finds the venues with it in their name or address and no others. The city filter
on the events list is a different thing - `GET /api/events?city=` - and that one does.

`200 OK`:

```json
{
  "items": [
    {
      "id": "01a05bd7-0000-7000-8000-000000000010",
      "name": "Main Auditorium",
      "address": "Teknopark Istanbul, Pendik, Istanbul",
      "city": "İstanbul",
      "capacity": 250
    }
  ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1,
  "hasPrevious": false,
  "hasNext": false
}
```

A search that matches nothing is an empty page, not a `404`.

### `GET /api/venues/{id}`

One venue, with the capacity the event form checks an event against. **Any signed-in user.**

`200 OK`:

```json
{
  "id": "01a05bd7-0000-7000-8000-000000000010",
  "name": "Main Auditorium",
  "address": "Teknopark Istanbul, Pendik, Istanbul",
  "city": "İstanbul",
  "capacity": 250
}
```

| Status | When |
| --- | --- |
| `404` | no such venue |

### `POST /api/venues`

Adds a venue. **Admin only** - venues are a base definition.

```json
{
  "name": "Rooftop Terrace",
  "address": "Kadıköy, İstanbul",
  "city": "İstanbul",
  "capacity": 80
}
```

**`city` must name one of the 81 provinces** (ADR-0210). Any spelling of one is accepted -
`istanbul`, `ISTANBUL` and `Istanbul` all mean İstanbul - and the **canonical name is what
gets stored**, so the response and every later read carry `İstanbul` whatever was sent.
`GET /api/cities` is the list. Anything else is a `400` with its own message, separate from
"a city is required": those are different mistakes.

`201 Created` with the venue, and a `Location` header pointing at `GET /api/venues/{id}`.

| Status | When |
| --- | --- |
| `400` | empty name, address or city, name over 200 or address over 500 characters, capacity below 1 |
| `400` | a `city` that names no province |
| `403` | the caller is not an Admin |

Two venues may share an address - one building, two rooms, which is what the seed data
looks like - so nothing is rejected as a duplicate.

### `PUT /api/venues/{id}`

Corrects a venue. **Admin only.** The venue comes from the route, so the body carries no id.

```json
{
  "name": "Main Hall",
  "address": "Teknopark İstanbul, Pendik, İstanbul",
  "city": "İstanbul",
  "capacity": 200
}
```

`city` is required here as well, and carries the same province rule as the create - a body
that leaves it out is a `400` before any capacity rule is reached.

| Status | When |
| --- | --- |
| `400` | the same field rules as the create, including the province list |
| `403` | the caller is not an Admin |
| `404` | no such venue |
| `409` | the new capacity is below an event already standing at this venue |

That `409` is business rule 3 held from the other side. The rule stops an event exceeding
its venue at submission time; the same pair of numbers can also be broken afterwards by
shrinking the venue, which would strand an event that was legal when it was published. A
`Cancelled` event is not standing there any more and does not pin the capacity; every other
status does.

### `GET /api/categories`

The whole category vocabulary, alphabetical. **Anonymous**, for the same reason as
`GET /api/cities`: it fills the participant list's filter bar as well as the event form's
dropdown. Not paged - paging it would only make both harder to use.

`200 OK`:

```json
[
  { "id": "01a05bd7-0000-7000-8000-000000000020", "name": "Cinema", "slug": "cinema" },
  { "id": "01a05bd7-0000-7000-8000-000000000021", "name": "Yoga on the roof", "slug": null }
]
```

The ten the product ships are the vocabulary ADR-0020 §8 named — **Stand-up · Festival ·
Concert · Nature walk · Theatre · Workshop · Sports · Exhibition · Cinema · Conference** — and
each carries a `slug`. Anything an Admin adds has `slug: null`.

That distinction is the point (ADR-0208): the ten are interface text that happens to live in a
table, so a screen resolves `category.{slug}` and they read in the viewer's language. A
category somebody typed is data they chose, shown exactly as typed, in one language. Nothing
else in the schema tells the two apart.

```json
{ "id": "…", "name": "Nature walk", "slug": "nature-walk" }
{ "id": "…", "name": "Yoga on the roof", "slug": null }
```

`categorySlug` rides along on the event shapes beside `categoryName` for the same reason.
Clients should resolve the slug and fall back to the name — a slug this build has no label for
is what a newer server talking to an older client looks like, and the name is always right.


### `POST /api/categories`

Adds a category. **Admin only.**

```json
{ "name": "Design" }
```

| Status | When |
| --- | --- |
| `400` | empty name, or over 100 characters |
| `403` | the caller is not an Admin |
| `409` | a category with that name already exists |

Names are compared ignoring case and surrounding space, so `software` collides with an
existing `Software`. The stored name keeps the casing it was given, because that is how it
reads on a badge.

### `PUT /api/categories/{id}`

Renames a category. **Admin only.** Events already filed under it keep pointing at it.

```json
{ "name": "Live Music" }
```

| Status | When |
| --- | --- |
| `400` | empty name, or over 100 characters |
| `403` | the caller is not an Admin |
| `404` | no such category |
| `409` | another category already holds that name |

Correcting only the casing of a category's own name is not a collision with itself.

---

## Tickets - Intern 3

### `POST /api/events/{eventId}/tickets`

Claims one seat per attendee in the body and issues one ticket each, **all or none** - the
event row is locked for the whole request (ADR-0300), so the capacity and personal-cap counts
this reads cannot be invalidated by another registration racing it, self or friends, this
caller or another.

```json
{
  "attendees": [
    { "firstName": "Pat", "surname": "Participant", "dateOfBirth": "1995-04-01", "gender": "Female", "nationality": "UnitedKingdom", "idNumber": null },
    { "firstName": "Alex", "surname": "Friend", "dateOfBirth": null, "gender": null, "nationality": null, "idNumber": null }
  ]
}
```

Every attendee field is optional at this layer's type, but not at this layer's behaviour for
two of them: `nationality` and `idNumber` are refused with a `409` when the event's own
`requiredAttendeeFields` (see the events section above) asks for one and this attendee did
not send it - ADR-0022. `firstName`/`surname`/`dateOfBirth`/`gender` are not re-checked here;
the attendee form already enforces those client-side and nothing downstream depends on the
server also refusing a gap in them the way it does for the two ADR-0019 §5 covers.
**`attendees` absent or `[]` claims a single, unattributed seat** - what this endpoint did
before attendee details existed, so a caller that has not been updated keeps working exactly
as it did: `{}` and `{"attendees": []}` and no body at all are equivalent.

**`Idempotency-Key` header, optional (ADR-0313).** The same mechanism `POST /api/checkout`
carries, scoped independently of it - a key sent here claims a row separate from the same value
sent to checkout. No screen sends one on this endpoint yet; the header is accepted and honoured
regardless.

On this endpoint, that single default entry is the **only** one filled in from the caller's own
profile - checkout reaches the same fill through the entry its order marks with `selfIndex`
(see `POST /api/checkout` below), by the same rule (`SelfAttendee`). If the
event asks for `nationality` or an `idNumber` and the caller's profile already holds it, it is
taken from there and snapshotted onto the ticket, rather than the caller being asked again for
something they have already given (#155). Two limits on that, both deliberate:

- **Only fields this event asked for.** A profile value for a field the event did not select is
  not copied and not stored - ADR-0019 §5, where the organizer's selection is the only thing
  that causes anything to be collected.
- **Only the entry the caller did not send.** Any attendee in an `attendees` array is taken at
  face value and refused with a `409` if it is short, including when the caller sends their own
  details explicitly. A sent entry may be a friend, who has no profile to read, and the caller's
  identity number is never borrowed for somebody else's ticket.

`idNumber` is written and **never read back** - see the response shape below.

`201 Created`, an array with one entry per attendee, in the same order they were sent:

```json
[
  {
    "id": "01a05bdf-feb0-7b9d-bc8f-da03a07e6d9b",
    "eventId": "01a05bd7-0000-7000-8000-000000000001",
    "eventTitle": "Angular and .NET Meetup",
    "eventStartDate": "2026-10-01T09:00:00+00:00",
    "eventCategory": "Software",
    "eventCoverImageUrl": "https://cdn.example.com/events/cover.jpg",
    "venueName": "Main Auditorium",
    "venueAddress": "Teknopark Istanbul, Pendik, Istanbul",
    "venueCity": "Istanbul",
    "ticketNumber": "EVT-2026-482913",
    "attendeeName": "Pat Participant",
    "attendeeDateOfBirth": "1995-04-01",
    "attendeeGender": "Female",
    "attendeeNationality": "UnitedKingdom",
    "attendeeIdNumberMasked": null,
    "qrCodeImage": "data:image/png;base64,iVBORw0KGgo...",
    "status": "Active",
    "createdDate": "2026-09-01T07:30:01.52+00:00",
    "pricePaid": 0,
    "purchaseId": null
  }
]
```

`eventCategory` is the category's name, not its id - the ticket screen uses it to pick which
scene plays before the ticket reveals (ADR-0305), and a name is what that needs, not a second
lookup. `venueName`/`venueAddress`/`venueCity` are where to go - added so the ticket screen
does not send someone looking up the venue on a second screen while holding this one. Note for
anyone rendering `venueAddress` next to `venueCity`: the seeded venues' own address already
ends in the city, so concatenating them blindly reads "Istanbul, Istanbul" - append the city
only when the address does not already end with it. `eventCoverImageUrl` is the event's cover -
the wide banner, not the poster (#198, ADR-0309's addendum): the ticket stub's photo panel is a
fixed wide/short rectangle built to be recognised at a glance, and the poster's portrait artwork
would crop to a thin sliver of itself in a strip that shape. Read live from `Event.CoverImageUrl`,
not snapshotted, so an organizer correcting a wrong cover fixes every outstanding ticket for that
event at once. **Never null** - both of an event's photographs are required (ADR-0212).

`attendeeName` is the snapshot if there is one, the account holder's own name otherwise - a
ticket issued before attendee details existed still answers with a name. `attendeeIdNumberMasked`
is **last four digits only, or null**, never the raw
value (ADR-0019 §5) - it is not on this shape at all unmasked, at any point.

`pricePaid` is what this ticket cost, snapshotted at issue time - `0` for every ticket this
endpoint can currently produce, since a priced event refuses registration below (see
`EVENT_NOT_FREE`). `purchaseId` groups tickets bought together in one checkout; always `null`
here, since nothing this endpoint issues comes from one (ADR-0307). Both exist now so checkout
(#108, below) needed no shape change on this response when it landed - only a nonzero value
in it.

| Status | When |
| --- | --- |
| `400` | `attendees` carries more entries than the personal cap allows (`TicketRules.MaxTicketsPerPersonPerEvent`, 10) - a party above it can never succeed regardless, closing the one door that used to accept an unbounded array; the real personal-cap and capacity checks still happen below, under the event row lock, and count what the caller already holds elsewhere too |
| `401` | no token |
| `403` | the caller is not a Participant |
| `404` | no such event |
| `409` | **the caller's own profile is missing a date of birth or gender** - see `isProfileComplete` on `GET /api/auth/me` and ADR-0104; **an attendee is missing a nationality or ID number the event requires** (`MISSING_REQUIRED_ATTENDEE_FIELD` - ADR-0022); registration is not open (draft, closed, cancelled, or outside the window - `REGISTRATION_NOT_OPEN`); the event is not free (`EVENT_NOT_FREE` - buy a ticket from checkout instead, see ADR-0020 §3 and ADR-0307); the whole party does not fit the remaining seats (`NOT_ENOUGH_SEATS_FOR_PARTY`, or `FULLY_BOOKED` when zero seats remain); the party would pass ten tickets for this participant at this event (`PERSONAL_CAP_EXCEEDED`); the same attendee details already occupy a held ticket at this event, including two people in the same party (`DUPLICATE_ATTENDEE`); or an `Idempotency-Key` was reused for a different body (`IDEMPOTENCY_KEY_REUSED`) or is still in flight (`IDEMPOTENCY_KEY_IN_FLIGHT`) - see ADR-0313 |
| `429` | more than 10 requests from this caller in 1 minute - see ADR-0312 |

#### Every 409 about the event says which event

A `409` from this endpoint carries **`eventId`** on the `ProblemDetails`, alongside `errorCode`
where there is one:

```json
{
  "title": "Conflict",
  "status": 409,
  "detail": "Only 2 seat(s) are left for this event; you asked for 3.",
  "errorCode": "NOT_ENOUGH_SEATS_FOR_PARTY",
  "eventId": "01a05bd7-0000-7000-8000-000000000001"
}
```

Redundant for this endpoint - the caller put the id in the URL. It is here for **checkout**,
which registers a cart of several events in one call: a cart line holds no seat (ADR-0020 §4),
so any one of them can be refused between adding and paying, and without the id "Registration
is not open for this event" identifies the reason and not the row. All six event-scoped
refusals carry it: registration not open, the event is not free, fully booked, not enough
seats, personal cap, and a missing required attendee field.

**The profile gate deliberately does not.** It is a fact about the caller rather than about any
event - it is checked before the event row is even read - and in a multi-line purchase it
refuses the whole thing, not one line. A client that sees a `409` with no `eventId` should treat
it as applying to the request, not to a row.

**Every event-scoped refusal now carries a code** (`#186`): `REGISTRATION_NOT_OPEN` and
`FULLY_BOOKED` joined the other three once the checkout screen (#110) made them ordinary rather
than exotic - a cart line holds no seat, so an event closing or filling up between adding it and
paying is the expected case, not the strange one, and a screen translating three of five 409s
while passing the other two through in the server's English was the gap #83 was filed for.
`register-button.ts` keys on `FULLY_BOOKED` now, not on the sentence - the messages are free to
reword.

### `POST /api/checkout`

Buys every line of an order at once, **all or none** (ADR-0020 §5, ADR-0310, #108) - the paid
twin of `POST /api/events/{eventId}/tickets` above, sharing its window/deferred-fields/
personal-cap/capacity rules rather than re-deciding them. Every event in the order is locked
for the whole request, not one at a time (ADR-0310) - a line failing after another has already
passed leaves nothing from either one saved.

```json
{
  "lines": [
    {
      "eventId": "01a05bd7-0000-7000-8000-000000000001",
      "attendees": [
        { "firstName": "Pat", "surname": "Participant", "dateOfBirth": "1995-04-01", "gender": "Female", "nationality": "UnitedKingdom", "idNumber": null }
      ]
    },
    {
      "eventId": "01a05bd7-0000-7000-8000-000000000002",
      "selfIndex": 0,
      "attendees": [
        { "firstName": "Pat", "surname": "Participant", "dateOfBirth": "1995-04-01", "gender": "Female", "nationality": null, "idNumber": null },
        { "firstName": "Alex", "surname": "Friend", "dateOfBirth": null, "gender": null, "nationality": null, "idNumber": null }
      ]
    }
  ],
  "captchaToken": null
}
```

`captchaToken` is a seam, not a live field (ADR-0311) - optional, and nothing this app's own
frontend sends today populates it. The only `ICaptchaVerifier` registered anywhere answers
every token, including a missing one, the same way: verified.

One line per event, at most once each - a second line for an event already in the order is
rejected with a `400`, not silently combined. Each line needs one `attendees` entry per ticket
it buys - unlike registration, an empty `attendees` is not "one unattributed seat": checkout has
no caller old enough to need that fallback, so an empty or oversized line (over the ten-ticket
bound `CartRules.MaxQuantityPerLine`/`TicketRules.MaxTicketsPerPersonPerEvent` share, ADR-0310)
is a `400`. The cart (`GET /api/cart`) is where a line's quantity came from on screen, but this
endpoint does not read the cart to decide anything - it buys exactly the attendees it was sent,
and clears the matching cart lines afterward (below), not before.

**`Idempotency-Key` header, optional (ADR-0313).** A caller who sends one and resubmits the
identical request with the same header value gets back the first attempt's own result instead
of buying a second time - the checkout screen generates a fresh one per attempt
(`crypto.randomUUID()`) and resends it for every retry of that attempt. Absent, this endpoint
behaves exactly as it did before this header existed. Scoped to the caller and this endpoint -
the same value sent by a different user, or to `POST /api/events/{eventId}/tickets`, claims an
independent key.

`nationality`/`idNumber` are still refused per-attendee with `409 MISSING_REQUIRED_ATTENDEE_FIELD`
when that line's event asks for them and an attendee did not send one, exactly as registration
does - with one exception, the entry `selfIndex` marks.

**`selfIndex` (optional) says which of a line's `attendees` is the caller themselves** (#155,
ADR-0507). For that entry only, a `nationality` or `idNumber` the line's event asks for and the
entry left empty is taken from the caller's own profile and snapshotted onto the ticket - the
only way the ID number reaches it without being typed, since `GET /api/auth/me` answers with a
mask (ADR-0104). What the entry sent wins; a field the event did not ask for is never taken
(ADR-0019 §5); and every entry `selfIndex` does not point at is taken exactly as sent, however
much it looks like the caller - a friend may share a name. Omitted or `null` means nobody on the
line is the caller. It is an index rather than a flag on each attendee, so a line has at most
one by the shape of the request.

`201 Created`, every ticket from every line, same shape as registration's response, sharing one
`purchaseId`:

```json
[
  { "id": "...", "eventId": "01a05bd7-0000-7000-8000-000000000001", "...": "...", "pricePaid": 45.00, "purchaseId": "01a05be0-0000-7000-8000-0000000000aa" },
  { "id": "...", "eventId": "01a05bd7-0000-7000-8000-000000000002", "...": "...", "pricePaid": 30.00, "purchaseId": "01a05be0-0000-7000-8000-0000000000aa" },
  { "id": "...", "eventId": "01a05bd7-0000-7000-8000-000000000002", "...": "...", "pricePaid": 30.00, "purchaseId": "01a05be0-0000-7000-8000-0000000000aa" }
]
```

`pricePaid` is that ticket's own event's price - never the same figure copied across every
line of the order.

| Status | When |
| --- | --- |
| `400` | a line's `attendees` is empty or over ten; the same event appears on two lines; a line's `selfIndex` does not point at one of its own `attendees` |
| `401` | no token |
| `403` | the caller is not a Participant |
| `404` | a line's event does not exist |
| `409` | the same causes as registration's table above, `EVENT_NOT_FREE` excluded - checkout is the paid door, so a free event reaching it is not this endpoint's refusal to make; also `CAPTCHA_VERIFICATION_FAILED`, unreachable today since the only registered verifier always agrees (ADR-0311); an `Idempotency-Key` already used for a different request body (`IDEMPOTENCY_KEY_REUSED`); an `Idempotency-Key` whose first attempt is still being handled (`IDEMPOTENCY_KEY_IN_FLIGHT`) - see ADR-0313 |
| `429` | more than 10 requests from this caller in 1 minute - see ADR-0312 |

**The first line that fails is the one the `409` names**, via the same `eventId` +
`errorCode` shape registration's own conflicts already carry (`RegistrationConflicts.ForEvent`,
unchanged) - not an array of every line that would have failed. "First" means the order events
are locked in (ascending id, ADR-0310), not the order the request listed its lines in, so two
requests differing only in line order fail identically. Nothing about the other lines is
touched, dropped, or reduced - the whole order rolls back together, so the caller's cart still
holds every line exactly as it did before the attempt and can retry once the named line is
fixed.

**Cart lines this checkout just bought are removed in the same transaction.** Scoped to the
order's own events - a cart line for an event that was not part of this checkout is never
touched by it. A caller reading `GET /api/cart` after a `201` never sees a line that already
became a ticket; after a `409`, the cart is untouched, including the lines that would have
succeeded.

### `GET /api/tickets/mine`

Every ticket the caller holds, newest first. No QR image - `GET /api/tickets/{id}` returns
that for the one ticket the participant actually opens.

`200 OK`:

```json
[
  {
    "id": "01a05bdf-feb0-7b9d-bc8f-da03a07e6d9b",
    "eventId": "01a05bd7-0000-7000-8000-000000000001",
    "eventTitle": "Angular and .NET Meetup",
    "eventStartDate": "2026-10-01T09:00:00+00:00",
    "eventCoverImageUrl": "https://cdn.example.com/events/cover.jpg",
    "eventStatus": "Completed",
    "ticketNumber": "EVT-2026-482913",
    "attendeeName": "Pat Participant",
    "status": "Active",
    "createdDate": "2026-09-01T07:30:01.52+00:00"
  }
]
```

`attendeeName` is new - the same snapshot-or-fallback name as the registration response, added
so a list grouped by event (My tickets, once the screen catches up) can tell whose ticket is
whose without a second request per row.

`eventCoverImageUrl` is new too - the cover, not the poster, the same choice `GET /api/events`'s
own list rows and `GET /api/favourites` already made for a card-shaped row (ADR-0212). Never
null; both of an event's photographs are required.

`eventStatus` is new too - so My Tickets can offer a "leave a review" link straight from a
ticket's own card once its event is `Completed`, rather than sending the participant to the
event page to find it. Only enough to decide whether the invitation belongs on the card; the
submit itself still goes through `POST /api/feedback`'s own eligibility check (a held ticket,
one review per participant), the same as the event page's own link already does.

### `GET /api/tickets/{id}`

One ticket with its QR image. **Only the participant who holds it.**

Same shape as one entry of the registration response above.

| Status | When |
| --- | --- |
| `403` | the caller does not hold this ticket |
| `404` | no such ticket |

### `POST /api/tickets/{id}/cancel`

Gives the ticket back. The seat is available again immediately for a direct registration or
checkout - nothing is issued automatically (ADR-0314; a waitlist that did this was removed).

`204 No Content`.

| Status | When |
| --- | --- |
| `403` | the caller does not hold this ticket |
| `404` | no such ticket |
| `409` | the ticket is already `Cancelled` or already `CheckedIn` |

### `GET /api/events/{eventId}/attendees/export`

Every ticket for the event as a CSV file - **the organizer who runs it, or an Admin.** Cancelled
tickets are included, told apart by their `Status` column, not filtered out. See ADR-0303.

`200 OK`, `Content-Type: text/csv`, `Content-Disposition: attachment; filename="attendees-<event-title-slug>.csv"`.
Not JSON - the first endpoint in this API to answer with a file:

```
Ticket number,Name,Email,Status,Registered,Checked in
EVT-2026-482913,Pat Participant,participant1@eventticket.local,Active,2026-09-01 07:30:01 UTC,
EVT-2026-482914,Robin Participant,participant2@eventticket.local,CheckedIn,2026-09-01 07:31:04 UTC,2026-10-01 09:05:12 UTC
```

| Status | When |
| --- | --- |
| `403` | the caller does not organize this event and is not an Admin |
| `404` | no such event |

### `GET /api/organizer-reports`

Totals across every event the caller runs - **Organizer or Admin.** An admin gets a report
across every event in the system, the same ownership rule `GET /api/events/mine` already
applies. Cancelled events stay off this report: they are off the catalogue, and a zeroed
totals row would be a tombstone rather than a figure. The organizer grid still lists them.

`200 OK`:

```json
{
  "totalEvents": 2,
  "totalTicketsIssued": 12,
  "totalCheckedIn": 5,
  "totalCapacity": 20,
  "overallOccupancyRatePercentage": 41.7,
  "averageRating": 4.25,
  "totalFeedbackCount": 4,
  "totalGrossRevenue": 0.00,
  "events": [
    {
      "eventId": "01a05bd7-0000-7000-8000-000000000030",
      "eventTitle": "Angular and .NET Meetup",
      "status": "Completed",
      "capacity": 20,
      "ticketsIssued": 10,
      "checkedInCount": 5,
      "occupancyRatePercentage": 25.0,
      "averageRating": 4.25,
      "feedbackCount": 4,
      "grossRevenue": 0.00
    },
    {
      "eventId": "01a05bd7-0000-7000-8000-000000000031",
      "eventTitle": "Just Announced",
      "status": "Draft",
      "capacity": 30,
      "ticketsIssued": 0,
      "checkedInCount": 0,
      "occupancyRatePercentage": 0.0,
      "averageRating": null,
      "feedbackCount": 0,
      "grossRevenue": 0.00
    }
  ],
  "categories": [
    {
      "categoryId": "01a05bd7-0000-7000-8000-000000000010",
      "categoryName": "Cinema",
      "categorySlug": "cinema",
      "ticketsSold": 10,
      "grossRevenue": 0.00
    }
  ]
}
```

`averageRating` is `null`, not `0`, on a row **and in the totals**, when nothing has been rated
yet - not the same claim as a one-star average. `overallOccupancyRatePercentage` is computed
only over events that have left `Draft`, so a brand-new organizer's unpublished events do not
drag the figure down; it is the checked-in count over the capacity of those events summed
first and divided once, not a mean of each event's own row, for the same reason
`averageRating` is weighted by review rather than by event. `totalCapacity` is that same
denominator - the counted capacity, not every event's - so `100 * totalCheckedIn /
totalCapacity` reproduces `overallOccupancyRatePercentage` rather than asking a caller to
trust a number it cannot check. See ADR-0304.

`totalGrossRevenue` and each row's `grossRevenue` are `decimal` (ADR-0020 §1). They sum
`Ticket.PricePaid` for tickets that still occupy a seat (`TicketRules.OccupiesSeat`: Active
and CheckedIn), read through `TicketRevenueSource` (ADR-0307). **A cancelled ticket is not
revenue** — this feature has no refunds, and a cancelled paid ticket must not keep inflating
the total. The figure is `0.00` for a free event and for every event today (checkout, the only
path that can set a nonzero `PricePaid`, has not merged yet - see ADR-0307), which is also the
honest answer for a free event (ADR-0020 §3): zero is shown, not omitted. Never
`Event.Price × count`. One currency, no currency field (ADR-0020 §2); the frontend formats TRY
in the chosen language.

`categories` is a table, not a pie: money does not slice the way gender does. Rows are
ordered by category name. Tickets sold on a category row is the same OccupiesSeat count as
`ticketsIssued` on the event rows it rolls up.

`categorySlug` is on each row for the same reason it is on the event shapes (ADR-0208). The
screen resolves `category.{slug}` and falls back to `categoryName`, so the ten we ship read
in the viewer's language and anything an Admin typed reads as typed.

---

## Favourites - Intern 3

A participant's own standing list of events they have marked, independent of anything else on
this ticket (#106). **Favouriting is not registering** - it checks nothing about the event's
window or capacity, and claims no seat. A full event, one that has already happened, both
favourite the same way, and a favourited event that later sells out is still favourited.

**It does check Rule 1.** A draft or a submission still awaiting a decision does not exist as
far as a participant is concerned (`docs/BUSINESS_RULES.md`), and `POST` answers with the
whole favourites list - the event's own title, venue and dates included - so favouriting one
would be a second way past the 404 the event list and detail already give it. `GET
/favourites/mine` needs no matching check of its own: `EventRules.CanTransitionTo` has no edge
from a visible status back to `Draft` or `PendingApproval`, so a favourite that was legal when
it was made cannot go on to leak something hidden.

### `POST /api/events/{eventId}/favourite`

Marks the event as a favourite. `200 OK` with the caller's whole favourites list afterwards -
not `204 No Content` - the same choice `POST /api/cart/{eventId}` already made and for the same
reason: a screen holding the list can simply replace what it has, and needs no second request
to know the add landed. Shape: see `GET /api/favourites/mine` below.

| Status | When |
| --- | --- |
| `401` | no token |
| `403` | the caller is not a Participant |
| `404` | no such event, or one Rule 1 hides (a draft, a submission awaiting a decision) |
| `409` | already one of the caller's favourites |

### `DELETE /api/events/{eventId}/favourite`

Un-favourites it. `404` if it was not favourited - there is nothing to say "already removed"
about, the same way `DELETE /api/cart/{eventId}` answers.

`200 OK` with the caller's whole (now-shorter) favourites list, for the same reason as `POST`
above.

### `GET /api/favourites/mine`

Every event the caller has favourited, most recently favourited first.

`200 OK`:

```json
[
  {
    "eventId": "01a05bd7-0000-7000-8000-000000000001",
    "eventTitle": "Angular and .NET Meetup",
    "categoryName": "Software",
    "categorySlug": null,
    "venueName": "Main Auditorium",
    "startDate": "2026-10-01T09:00:00+00:00",
    "endDate": "2026-10-01T13:00:00+00:00",
    "price": 0.00,
    "status": "Published",
    "imageUrl": "https://cdn.example.com/events/meetup-cover.jpg",
    "createdDate": "2026-09-09T11:00:00+00:00"
  }
]
```

Carries the event's own title, category, venue, dates, price, status and image - the same
reasoning `EventListItemDto` already gives for not making the screen fetch each one separately.
`imageUrl` is the event's **cover**: a favourite is a card, and a card shows the banner
(ADR-0212). The field keeps its name; whether it should be renamed to match the events shapes
is this endpoint's owner's call. It is no longer ever null.
`categorySlug` is null for an Admin-typed category, the same as everywhere else it appears
(ADR-0208). No pagination: a participant's own favourites are not expected to reach a size
where one matters.

**Not embedded on the event list or detail shapes.** `EventListItemDto`/`EventDetailDto` are
readable anonymously (#166, #172) and carry nothing about who is asking - adding an
`isFavourited` flag there would mean every event-list response either knows the caller's
identity or lies about it for a signed-out visitor. The screen reads this endpoint once and
keeps its own set of favourited ids instead.

---

## Check-in and dashboard - Intern 4

### The approval queue

**Admin only.** An organizer who submitted the event still cannot let it through themselves -
that is the whole of ADR-0016. Approving does not take a venue lock and does not re-check
occupancy: the room was claimed at submit (ADR-0206).

### `GET /api/events/pending-approval`

Every event in `PendingApproval`, soonest first. The **detail** shape, so the queue can show
who submitted it and what they wrote without a second fetch.

Query: `page` (default 1), `pageSize` (default 20, max 100).

`200 OK` with `PagedResult<EventDetailDto>`. An empty queue is an empty page, not a `404`.

| Status | When |
| --- | --- |
| `400` | page below 1, or pageSize outside 1–100 |
| `401` | no token |
| `403` | the caller is not an Admin |

### `POST /api/events/{id}/approve`

`PendingApproval → Published`. No body. Answers `200 OK` with the event.

| Status | When |
| --- | --- |
| `403` | the caller is not an Admin, **including the organizer who submitted it** |
| `404` | no such event |
| `409` | the event is not `PendingApproval` |

Writes `EventApproved`. Does not touch the venue, and does not clear a room: a published
event still holds it. Tells the organizer through `IEmailSender` (ADR-0017). A transport
that cannot send does not fail this request: the decision is already committed, and a
`500` here would skip the audit row and make a retry answer `409`.

### `POST /api/events/{id}/reject`

`PendingApproval → Draft`. The reason is required, non-empty, and at most 500 characters
(`events.rejection_reason`). Answers `200 OK` with the event, now a draft carrying
`rejectionReason`.

```json
{ "reason": "The room is too small for this." }
```

| Status | When |
| --- | --- |
| `400` | missing, empty, or over-long reason |
| `403` | the caller is not an Admin |
| `404` | no such event |
| `409` | the event is not `PendingApproval` |

Writes `EventRejected`. Landing in Draft gives the room back, the same way cancelling does.
A later resubmit clears `rejectionReason`. The reason also goes to the organizer through
`IEmailSender`. A failed send does not fail this request, for the same reason as approve.

### `POST /api/check-ins`

Validates a QR token and admits the holder. **Staff or Admin.** The scanner is taken from
the token; there is no staff id in the body.

The same field also accepts the human-readable ticket number, so a door with a dead camera
can still type what is printed on the ticket.

```json
{ "qrToken": "qr-token-000001" }
```

`201 Created`:

```json
{
  "id": "01a05bdf-feb0-7b9d-bc8f-da03a07e6d9b",
  "ticketId": "01a05bd7-0000-7000-8000-000000000011",
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "eventTitle": "Angular and .NET Meetup",
  "ticketNumber": "EVT-2026-000001",
  "participantName": "Pat Participant",
  "checkedInDate": "2026-09-01T18:30:01.52+00:00"
}
```

| Status | When |
| --- | --- |
| `400` | empty or over-long code |
| `401` | no token |
| `403` | the caller is not Staff or Admin |
| `404` | no ticket with that QR token or ticket number |
| `409` | cancelled, already checked in, or the event is not admitting (`Draft` / `Cancelled`) |

A `409` may carry `errorCode` on the ProblemDetails extensions:

| `errorCode` | Meaning |
| --- | --- |
| `TICKET_CANCELLED` | the ticket was handed back |
| `TICKET_ALREADY_CHECKED_IN` | this ticket already came through the door |
| `EVENT_NOT_ADMITTING` | the event is `Draft` or `Cancelled` |

Two scanners racing on the same ticket: the loser is also `409`. The unique index on
`check_ins.ticket_id` and the `xmin` token on `tickets` are what make that true; the
handler check is what makes an ordinary second scan a readable message rather than a 500.

A successful admission also broadcasts `DashboardUpdated` and `CheckInRecorded` to the
event's SignalR group. A dropped socket does not fail the HTTP call.

### `GET /api/events/{eventId}/dashboard`

The current counters, for the first paint of the live dashboard. **The organizer of that
event, or an Admin.** Subsequent updates are the same shape over SignalR.

`200 OK`:

```json
{
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "eventTitle": "Angular and .NET Meetup",
  "totalCapacity": 250,
  "totalTicketsIssued": 220,
  "checkedInCount": 173,
  "remainingAttendees": 47,
  "occupancyRatePercentage": 69.2,
  "recentCheckIns": [
    {
      "checkInId": "...",
      "participantName": "Pat Participant",
      "ticketNumber": "EVT-2026-000173",
      "checkedInDate": "2026-09-01T18:30:01.52+00:00"
    }
  ]
}
```

`totalTicketsIssued` counts seats that are still held (`Active` + `CheckedIn`). A cancelled
ticket gave its seat back, so it is not issued. `remainingAttendees` is issued minus
checked-in (people with a ticket who have not yet come through the door).
`occupancyRatePercentage` is checked-in / capacity, rounded to one decimal: how full the
room is, not how sold-out the event is. `recentCheckIns` is the newest 20, newest first.

| Status | When |
| --- | --- |
| `403` | the caller is not this event's organizer and not an Admin |
| `404` | no such event |

The live half is in `docs/SIGNALR_CONTRACTS.md`.

### `GET /api/events/{eventId}/dashboard/distributions`

Gender, age and nationality counts for the live dashboard pies. **The organizer of that
event, or an Admin.** Same gate as the counters.

These numbers describe **everyone holding a seat**, not who has been checked in. They are
accurate **as of this request**. Registration does not broadcast today (`DashboardUpdated`
still fires on admission only), so the pies do not move until Intern 3 and Intern 4 agree
that they should — say so in `docs/SIGNALR_CONTRACTS.md` if that changes.

A chart is present **only when that metric is among the fields this event asked
registration to collect** (Situation 101). An event that never asked for nationality has
no nationality chart — not an empty one, not a "no data" card. An event that asked for
nothing returns `"charts": []`, and the dashboard draws no area at all.

The identity number is never in this payload. If a future source can return it, that is a
bug in the source, not a missing filter here.

`200 OK`:

```json
{
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "charts": [
    {
      "metric": "Gender",
      "title": "Gender",
      "slices": [
        { "key": "Female", "label": "Female", "count": 12 },
        { "key": "Male", "label": "Male", "count": 8 },
        { "key": "PreferNotToSay", "label": "Prefer not to say", "count": 2 }
      ]
    },
    {
      "metric": "Age",
      "title": "Age",
      "slices": [
        { "key": "Age25to34", "label": "25–34", "count": 14 },
        { "key": "Age35to44", "label": "35–44", "count": 8 }
      ]
    },
    {
      "metric": "Nationality",
      "title": "Nationality",
      "slices": [
        { "key": "Turkiye", "label": "Türkiye", "count": 11 },
        { "key": "UnitedKingdom", "label": "United Kingdom", "count": 6 },
        { "key": "Other", "label": "Other", "count": 5 }
      ]
    }
  ]
}
```

`metric` is `Gender`, `Age` or `Nationality`. Charts appear in that order when all three
were asked for. Zero-count vocabulary entries are omitted from `slices`. A collected
metric with nobody registered yet is still a chart, with `"slices": []`.

Age is derived from date of birth at aggregation time, in bands: Under 18, 18–24, 25–34,
35–44, 45–54, 55+. Gender includes "prefer not to say" as its own slice. Nationality is
one entry per language the app offers - `UnitedKingdom`, `Turkiye`, `Deutschland`, `Russia`,
`Italia`, `France` - in that order, plus `Other`. It tracks `languages.ts`, so a new language
adds a nationality here in the same change (ADR-0019).

Until Intern 3's ticket snapshots exist, collected metrics still appear as charts
with an empty `slices` array — "nobody registered yet", not Situation 101. An event
that only asked for names (or an identity number) still answers `"charts": []`.

| Status | When |
| --- | --- |
| `403` | the caller is not this event's organizer and not an Admin |
| `404` | no such event |

### `GET /api/events/{eventId}/dashboard/revenue`

Tickets still holding a seat, and what they paid. **The organizer of that event, or an
Admin.** Same gate as the counters.

These numbers describe **everyone holding a seat**, not who has been checked in. They are
accurate **as of this request**. Registration does not broadcast today (`DashboardUpdated`
still fires on admission only), so the figure does not move — the same answer the pies
already give. Say so on the screen.

`ticketsSold` is `TicketRules.OccupiesSeat` (Active + CheckedIn). A cancelled ticket is
not sold and is not revenue. `grossRevenue` sums `Ticket.PricePaid` for those same rows,
read through `TicketRevenueSource` (ADR-0307), never `Event.Price × count` (ADR-0020 §1).
The money is `0.00` for a free event (ADR-0020 §3) and for every event today, since checkout
- the only path that can set a nonzero `PricePaid` - has not merged yet: the card shows zero,
it does not disappear.

`200 OK`:

```json
{
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "ticketsSold": 20,
  "grossRevenue": 0.00
}
```

| Status | When |
| --- | --- |
| `403` | the caller is not this event's organizer and not an Admin |
| `404` | no such event |

---

## Feedback - Intern 5

### `POST /api/events/{eventId}/feedback`

Leaves a rating and an optional comment. **Participant only.** The reviewer is taken from
the token; there is no user id in the body.

```json
{ "rating": 5, "comment": "The hands-on part was the best bit." }
```

`201 Created`:

```json
{
  "id": "01a05bdf-feb0-7b9d-bc8f-da03a07e6d9b",
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "userId": "01a05bd7-1f84-7474-90db-855b58f9b867",
  "userName": "Pat Participant",
  "rating": 5,
  "comment": "The hands-on part was the best bit.",
  "createdDate": "2026-09-01T07:30:01.52+00:00"
}
```

| Status | When |
| --- | --- |
| `400` | rating outside 1-5, or a comment over 2000 characters |
| `401` | no token |
| `403` | the caller is not a Participant, or held no ticket for this event |
| `404` | no such event |
| `409` | the event is not `Completed`, or this participant has already reviewed it |

A whitespace-only comment is stored as no comment.

### `GET /api/events/{eventId}/feedback`

The comment list, newest first. **The organizer of that event, or an Admin.**

Query: `page` (default 1), `pageSize` (default 20, max 100).

`200 OK`:

```json
{
  "items": [ { "id": "...", "userName": "Pat Participant", "rating": 5, "comment": "...", "createdDate": "..." } ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1,
  "hasPrevious": false,
  "hasNext": false
}
```

| Status | When |
| --- | --- |
| `403` | the caller is not this event's organizer and not an Admin |
| `404` | no such event |

### `GET /api/events/{eventId}/feedback/summary`

Counts and average. **The organizer of that event, or an Admin.**

`200 OK`:

```json
{
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "totalCount": 1,
  "averageRating": 5,
  "ratingDistribution": { "1": 0, "2": 0, "3": 0, "4": 0, "5": 1 }
}
```

Every star from 1 to 5 is present even at zero, so a chart keeps its shape. With no
feedback at all, `totalCount` is 0 and `averageRating` is 0 - not null.

### `GET /api/events/{eventId}/feedback/public`

The reviews underneath the event page. **Open to anonymous callers** - no token needed, and a
token changes nothing about what comes back.

Query: `page` (default 1), `pageSize` (default 20, max 100) - they page the comments, not the
numbers.

`200 OK`:

```json
{
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "totalCount": 3,
  "averageRating": 4.33,
  "ratingDistribution": { "1": 0, "2": 0, "3": 1, "4": 0, "5": 2 },
  "comments": {
    "items": [
      {
        "id": "01a05bdf-feb0-7b9d-bc8f-da03a07e6d9b",
        "authorName": "Pat Participant",
        "rating": 5,
        "comment": "The hands-on part was the best bit.",
        "createdDate": "2026-09-01T07:30:01.52+00:00"
      }
    ],
    "page": 1,
    "pageSize": 20,
    "totalCount": 2,
    "totalPages": 1,
    "hasPrevious": false,
    "hasNext": false
  }
}
```

| Status | When |
| --- | --- |
| `400` | `page` below 1, or `pageSize` outside 1-100 |
| `404` | no such event, **or** an event nobody has approved and the caller is not its organizer or an Admin |

**This is a narrower shape than the organizer's list above, deliberately.** There is no
`userId` on a public review and there is not going to be one - see ADR-0509. Adding it here
would publish a durable handle to a person to callers with no account.

**The two counts answer different questions.** `totalCount` is how many people rated the event,
and it is what `averageRating` is computed over. `comments.totalCount` is how many of them also
wrote something, and only those are in `comments.items` - a rating on its own is in the average
and is not a card on the page. So `totalCount: 3` beside two comments is correct, not a
paging bug.

Newest first. Every star from 1 to 5 is present even at zero, and with no feedback at all
`totalCount` is 0 and `averageRating` is 0 - not null.

An unapproved event answers `404` here to everybody who cannot manage it, including a caller
with no token, who gets that same `404` rather than the `401` a missing token would otherwise
produce - exactly as `GET /api/events/{id}` does, and for the same reason (Rule 1).

---

## Cart - Intern 5

The caller's own cart. **Participant only.** Every action acts on the caller's cart and none of
them takes a user id, so there is no shape of call that reads or edits somebody else's.

**Every action returns the whole cart**, not the line it touched. A client that reassembles the
cart from a single line gets it wrong the first time two tabs are open, and one projection means
the shape cannot drift between what you read and what you get back after changing it.

**A cart line holds no seat** (ADR-0020 §4). Nothing here is reserved or counted against
capacity. The seat is claimed at checkout, under the event row lock, and a line can therefore be
sitting in a cart for an event that filled up an hour ago.

**A cancelled event drops out of the cart.** The line is not kept with a `Cancelled` status
for the participant to notice; totals omit it. The cart row may still exist until something
clears it, but every read of the cart pretends it is not there.

**The money is computed on the server, never sent by the client.** `unitPrice` is read from the
event and `lineTotal` is that times the quantity; a cart that took a price from the browser would
be a place to buy a ticket for a price you chose yourself.

**A line does not hold a price any more than it holds a seat.** The figure is the event's price
*now*, re-read on every call, so an organizer raising a price changes what a line already sitting
in a cart says it will cost. It is a quote, not a promise: the price is fixed at checkout and
snapshotted onto the ticket as `PricePaid`. Snapshotting it here would let a cart hold yesterday's
price open indefinitely, which is a discount nobody granted.

The cart body, shared by every response:

```json
{
  "lines": [
    {
      "eventId": "01a05bd7-0000-7000-8000-000000000030",
      "eventTitle": "Autumn Live Session",
      "categoryName": "Concert",
      "venueName": "Main Auditorium",
      "venueCity": "Istanbul",
      "eventStartDate": "2026-11-10T10:00:00+00:00",
      "eventEndDate": "2026-11-10T14:00:00+00:00",
      "eventStatus": "Published",
      "quantity": 2,
      "unitPrice": 150.00,
      "lineTotal": 300.00,
      "requiredAttendeeFields": ["FirstName", "Surname", "DateOfBirth"],
      "updatedDate": "2026-09-07T08:42:33.406907+00:00"
    }
  ],
  "totalQuantity": 2,
  "totalPrice": 300.00
}
```

`totalQuantity` is **tickets, not lines** - three lines of two is six, and six is the number a
participant recognises as what is in their cart. Lines come back most recently touched first,
and changing a quantity counts as touching.

`totalPrice` is the sum of the line totals, added up on the server for the same reason each line
is: a client that adds them up itself will disagree with the server the first time a price
changes between two calls, and the figure it shows is the one the participant will argue with.
A free event is a price of zero (ADR-0020 §3), not a missing field.

### `GET /api/cart`

`200 OK` with the cart. An empty cart is `{"lines": [], "totalQuantity": 0}` rather than a 404 -
not having added anything yet is not an error.

Each line carries `categorySlug` beside `categoryName`, for the same reason the event shapes do:
the line shows the category, and a category the product ships reads in the chosen language while
one an Admin typed is shown as typed (ADR-0208). Without the slug the basket printed the stored
name, so the same event read *"Sinema"* on the tile that led to it and *"Cinema"* once it was in
the cart (#169).

Each line also carries `requiredAttendeeFields`: what **that line's own event** collects for
every attendee, the same set and the same order `GET /api/events/{id}` answers with, never
empty (the two names are always in it). It is here because **checkout draws its attendee forms
from the cart it just read** (ADR-0508) - the alternative was one `GET /api/events/{id}` per
line to learn one small set, which is a round trip per line and lets the forms disagree with
the lines they were drawn for when the cart changes between the two calls. Like `unitPrice`, it
is what the event asks for *now*: a cart line holds no more of a claim on a field selection
than it does on a seat, and the set an event's tickets are actually issued against is fixed at
checkout, by the event, not by this.

### `POST /api/cart`

Adds an event, or **increases** the line already there.

```json
{ "eventId": "01a05bd7-0000-7000-8000-000000000030", "quantity": 2 }
```

`200 OK` with the whole cart.

| Status | When |
| --- | --- |
| `400` | a quantity below 1 or above 10 |
| `404` | no such event |
| `409` | registration is not open, or the line would exceed 10 |
| `429` | more than 30 requests from this caller in 1 minute - see ADR-0312 |

**Both 409s carry an `errorCode`**, so a translated screen reads the reason rather than printing
the server's English sentence at a participant (#191). `detail` is unchanged, and a caller that
ignores `errorCode` reads exactly what it read before.

| `errorCode` | When | Also carries |
| --- | --- | --- |
| `REGISTRATION_NOT_OPEN` | the event is not published, or is outside its registration window | `eventId` |
| `CART_LINE_QUANTITY_EXCEEDED` | the line would go past 10 | `cartLineQuantity`, what the line already holds |

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.10",
  "title": "Conflict",
  "status": 409,
  "detail": "A cart line holds at most 10 tickets, and this one already holds 9.",
  "errorCode": "CART_LINE_QUANTITY_EXCEEDED",
  "cartLineQuantity": 9
}
```

`REGISTRATION_NOT_OPEN` is deliberately the **same code** registration and checkout give for
the same rule — one refusal with one spelling, whichever door it arrives through. The
`cartLineQuantity` number travels because the wording needs it: a screen that has to translate
this sentence cannot say what the line already holds unless it is told.

**The 409 refuses; it does not clamp.** Adding four to a line of eight is refused with a message
naming what the line already holds, rather than quietly becoming ten - a cart that holds a number
you did not ask for has lied to you about your own order.

Ten mirrors ADR-0019's ten tickets per person per event. It is **input validation, not that
rule**: the real cap counts tickets the person already holds and is checked at checkout, under
the lock (#108).

### `PUT /api/cart/{eventId}`

**Sets** a line's quantity to exactly this number, for a participant editing it directly.

```json
{ "quantity": 3 }
```

`200 OK` with the whole cart.

| Status | When |
| --- | --- |
| `400` | a quantity below 1 or above 10 |
| `404` | that event is not in the caller's cart |
| `429` | more than 30 requests from this caller in 1 minute - see ADR-0312, the same `Cart` policy `POST /api/cart` shares |

Zero is not "remove the line" - `DELETE` is its own verb, so a stepper that reaches zero calls
it rather than relying on a quantity meaning something else.

**Registration is not re-checked here, on purpose.** A line whose window closed while it sat in
the cart can still be reduced or removed; refusing would leave "start again" as the only way out
of a stale line, and a participant who still wants two of the five would lose the other three
as well.

### `DELETE /api/cart/{eventId}`

Takes one event out of the cart. `200 OK` with the whole cart, `404` if that event is not in it,
`429` past the same `Cart` policy's 30-per-minute (ADR-0312).

There is no empty-the-whole-cart endpoint yet: checkout will clear what it bought, and until
there is a checkout nothing needs one.

---

## Assists - Intern 5

Two things hold for both endpoints:

1. **Neither accepts a prompt.** The caller sends the named fields of the form it is on and
   the backend decides what is actually asked. There is no way to route free text to the
   provider.
2. **A failed assist is still `200 OK`.** Asking for help and not getting it is an ordinary
   outcome, not a broken request. The body says what happened; the screen shows a note and
   the form keeps working. A `5xx` here would be a lie.

The response in both cases:

```json
{ "success": false, "text": null, "failureReason": "Timeout" }
```

| `failureReason` | Meaning |
| --- | --- |
| `Disabled` | no provider key is configured on this server |
| `Timeout` | the provider did not answer inside the deadline |
| `ProviderError` | an error, an unreadable answer, a refused prompt, or an open circuit |
| `RateLimited` | the provider asked us to slow down |
| `EmptyResponse` | the provider answered successfully with no text |
| `NothingToProcess` | there was nothing to send, e.g. a summary with no comments |

### `POST /api/ai/event-description`

Drafts a description from what the organizer has filled in. **Organizer or Admin.**
Nothing is saved: the text goes back to the form to be edited, accepted or discarded.

```json
{
  "title": "Angular and .NET Meetup",
  "category": "Software",
  "targetAudience": "Junior Developers",
  "durationHours": 4,
  "notes": "Hands-on sessions on Angular 22 and .NET 10"
}
```

| Field | Rule |
| --- | --- |
| `title` | required, max 200 |
| `category` | required, max 100 |
| `targetAudience` | optional, max 200 |
| `durationHours` | optional, 1-24 |
| `notes` | optional, max 1000 |

`400` when those are broken; `200` in every other case, success or not.

### `POST /api/ai/events/{eventId}/feedback-summary`

Summarises the comments on one event. **The organizer of that event, or an Admin.**

At most the 50 newest non-empty comments are sent. The originals are untouched and stay
readable in full through the list endpoint above.

| Status | When |
| --- | --- |
| `403` | the caller is not this event's organizer and not an Admin |
| `404` | no such event |
| `200` | everything else, including every assist failure |
