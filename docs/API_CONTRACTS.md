# API contracts

Base URL in development: `http://localhost:5080`. Swagger: `/swagger`.

Every endpoint below needs a bearer token unless it says otherwise. Errors come back as
`ProblemDetails`; the status code mapping is in `docs/ARCHITECTURE.md`.

Each owner keeps their own section current **in the same commit** as the code it describes.

---

## Authentication - Intern 1

Not implemented yet. Planned surface:

| Method | Path | Purpose |
| --- | --- | --- |
| `POST` | `/api/auth/register` | create a participant account |
| `POST` | `/api/auth/login` | exchange credentials for an access and refresh token |
| `POST` | `/api/auth/refresh` | rotate a refresh token |
| `POST` | `/api/auth/logout` | revoke a refresh token |
| `GET` | `/api/auth/me` | the current profile |

The claim names the rest of the application reads are fixed in
`Application/Common/Security/JwtClaimNames.cs`: `sub`, `name`, `email`, `role`. Inbound
claim mapping is switched off in the API, so a token must use exactly those names.

Until this exists, `tools/dev-token.ps1` mints a token for a seeded account.

---

## Events, venues, categories - Intern 2

Not implemented yet. Planned surface:

| Method | Path | Purpose |
| --- | --- | --- |
| `GET` | `/api/events` | list, search, filter, paginate |
| `GET` | `/api/events/{id}` | one event |
| `POST` | `/api/events` | create as draft |
| `PUT` | `/api/events/{id}` | update |
| `POST` | `/api/events/{id}/publish` | publish |
| `GET` `POST` `PUT` | `/api/venues` | venue management |
| `GET` `POST` `PUT` | `/api/categories` | category management |

---

## Tickets - Intern 3

### `POST /api/events/{eventId}/tickets`

Claims a seat and issues a ticket. **Participant only.** The event row is locked for the
duration of the transaction, so the capacity count this reads cannot be invalidated by
another registration racing it - see ADR-0300.

`201 Created`:

```json
{
  "id": "01a05bdf-feb0-7b9d-bc8f-da03a07e6d9b",
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "eventTitle": "Angular and .NET Meetup",
  "eventStartDate": "2026-10-01T09:00:00+00:00",
  "ticketNumber": "EVT-2026-482913",
  "qrCodeImage": "data:image/png;base64,iVBORw0KGgo...",
  "status": "Active",
  "createdDate": "2026-09-01T07:30:01.52+00:00"
}
```

| Status | When |
| --- | --- |
| `401` | no token |
| `403` | the caller is not a Participant |
| `404` | no such event |
| `409` | registration is not open (draft, closed, cancelled, or outside the window), the event is full, or this participant already holds a ticket for it |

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
    "ticketNumber": "EVT-2026-482913",
    "status": "Active",
    "createdDate": "2026-09-01T07:30:01.52+00:00"
  }
]
```

### `GET /api/tickets/{id}`

One ticket with its QR image. **Only the participant who holds it.**

Same shape as the registration response above.

| Status | When |
| --- | --- |
| `403` | the caller does not hold this ticket |
| `404` | no such ticket |

### `POST /api/tickets/{id}/cancel`

Gives the ticket back. The seat is available again immediately.

`204 No Content`.

| Status | When |
| --- | --- |
| `403` | the caller does not hold this ticket |
| `404` | no such ticket |
| `409` | the ticket is already `Cancelled` or already `CheckedIn` |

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
