# API contracts

Base URL in development: `http://localhost:5080`. Swagger: `/swagger`.

Every endpoint below needs a bearer token unless it says otherwise. Errors come back as
`ProblemDetails`; the status code mapping is in `docs/ARCHITECTURE.md`.

Each owner keeps their own section current **in the same commit** as the code it describes.

---

## Authentication - Intern 1

| Method | Path | Purpose | Needs a token |
| --- | --- | --- | --- |
| `POST` | `/api/auth/register` | create a participant account | no |
| `POST` | `/api/auth/login` | exchange credentials for an access and refresh token | no |
| `POST` | `/api/auth/refresh` | rotate a refresh token | no |
| `POST` | `/api/auth/logout` | revoke a refresh token | no |
| `GET` | `/api/auth/me` | the caller's own profile | yes |
| `PUT` | `/api/auth/me` | update the caller's own name and email | yes |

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
  "createdDate": "2026-01-01T09:00:00+00:00"
}
```

### `PUT /api/auth/me`

```json
{ "name": "Pat Participant", "email": "pat@example.com" }
```

Not in the original planned surface; added alongside the feature since editing your own
name and email is the obvious counterpart to reading them. `200 OK` with the same body as
`GET /api/auth/me`.

| Status | When |
| --- | --- |
| `400` | a field fails validation |
| `409` | the new email is already used by a different account |

---

## Events, venues, categories - Intern 2

### Events

Not implemented yet. Planned surface:

| Method | Path | Purpose |
| --- | --- | --- |
| `GET` | `/api/events` | list, search, filter, paginate |
| `GET` | `/api/events/{id}` | one event |
| `POST` | `/api/events` | create as draft |
| `PUT` | `/api/events/{id}` | update |
| `POST` | `/api/events/{id}/publish` | publish |
| `POST` | `/api/events/{id}/cancel` | cancel |

### `GET /api/venues`

The venue list, alphabetical. **Any signed-in user** - an organizer cannot be offered a
venue selector otherwise.

Query: `search` (matches name or address, ignoring case), `page` (default 1), `pageSize`
(default 20, max 100).

`200 OK`:

```json
{
  "items": [
    {
      "id": "01a05bd7-0000-7000-8000-000000000010",
      "name": "Main Auditorium",
      "address": "Teknopark Istanbul, Pendik, Istanbul",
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

| Status | When |
| --- | --- |
| `404` | no such venue |

### `POST /api/venues`

Adds a venue. **Admin only** - venues are a base definition.

```json
{ "name": "Rooftop Terrace", "address": "Kadikoy, Istanbul", "capacity": 80 }
```

`201 Created` with the venue, and a `Location` header pointing at `GET /api/venues/{id}`.

| Status | When |
| --- | --- |
| `400` | empty name or address, name over 200 or address over 500 characters, capacity below 1 |
| `403` | the caller is not an Admin |

Two venues may share an address - one building, two rooms, which is what the seed data
looks like - so nothing is rejected as a duplicate.

### `PUT /api/venues/{id}`

Corrects a venue. **Admin only.** The venue comes from the route, so the body carries no id.

```json
{ "name": "Main Hall", "address": "Teknopark Istanbul, Pendik, Istanbul", "capacity": 200 }
```

| Status | When |
| --- | --- |
| `400` | the same field rules as the create |
| `403` | the caller is not an Admin |
| `404` | no such venue |
| `409` | the new capacity is below an event already standing at this venue |

That `409` is business rule 3 held from the other side. The rule stops an event exceeding
its venue at publish time; the same pair of numbers can also be broken afterwards by
shrinking the venue, which would strand an event that was legal when it was published. A
`Cancelled` event is not standing there any more and does not pin the capacity; every other
status does.

### `GET /api/categories`

The whole category vocabulary, alphabetical. **Any signed-in user.** Not paged - it fills a
dropdown and a filter bar, and paging it would only make both harder to use.

`200 OK`:

```json
[
  { "id": "01a05bd7-0000-7000-8000-000000000020", "name": "Business" },
  { "id": "01a05bd7-0000-7000-8000-000000000021", "name": "Music" }
]
```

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

Not implemented yet. Planned surface:

| Method | Path | Purpose |
| --- | --- | --- |
| `POST` | `/api/events/{eventId}/tickets` | register and receive a ticket |
| `GET` | `/api/tickets/mine` | the tickets of the current user |
| `GET` | `/api/tickets/{id}` | one ticket with its QR image |
| `POST` | `/api/tickets/{id}/cancel` | give a ticket back |

---

## Check-in and dashboard - Intern 4

Not implemented yet. Planned surface:

| Method | Path | Purpose |
| --- | --- | --- |
| `POST` | `/api/check-ins` | validate a QR token and admit the holder |
| `GET` | `/api/events/{eventId}/dashboard` | the current counters |

The live half is in `docs/SIGNALR_CONTRACTS.md`.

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
