# SignalR contracts

The hub and the notifier plumbing are in place as shared foundation. The live dashboard
built on top of them is **Intern 4**, who owns the payload shapes below and should fill in
this document as the feature lands.

## Connection

| | |
| --- | --- |
| Endpoint | `/hubs/events` |
| Authentication | required - the hub carries `[Authorize]` |
| Angular client | `EventHubService` in `frontend/src/app/core/realtime` |

A browser cannot set an `Authorization` header on a WebSocket handshake, so the client
passes the token as an `access_token` query parameter. The API accepts a token from the
query string **only** for paths under `/hubs`.

Because the connection needs credentials, CORS cannot use `AllowAnyOrigin`. The allowed
origins are listed explicitly under `Cors:AllowedOrigins` in `appsettings.json`.

## Groups

One group per event, named `event-{eventId}`. A dashboard subscribes to the event it is
showing, so a busy conference does not push its counters at somebody watching a different
one.

Client-to-server:

| Method | Argument |
| --- | --- |
| `JoinEventGroup` | `eventId: Guid` |
| `LeaveEventGroup` | `eventId: Guid` |

## Server-to-client events

The names are constants on `EventHub`, so the server cannot drift from the client silently.
Payload types live in `Application/Features/CheckIn/Dtos`. JSON is camelCase.

### `DashboardUpdated`

Sent after a successful check-in. Same shape as `GET /api/events/{eventId}/dashboard`, so
the screen can replace its model with the payload instead of merging fields by hand.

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

`remainingAttendees` = issued − checked-in. `occupancyRatePercentage` = checked-in /
capacity, one decimal. `recentCheckIns` is the newest 20.

This payload is the **door counters**. Gender / age / nationality pies and the
revenue card are separate HTTP loads (`GET /api/events/{eventId}/dashboard/distributions`
and `GET /api/events/{eventId}/dashboard/revenue`) and are **not** on
`DashboardUpdated`. Those numbers describe everyone registered and what they paid, and
registration does not currently broadcast. Intern 4 answered this the same way for
both halves: accurate as of page load, and the screen says so. Do not add them here
as a silent extra: a check-in would refresh registration counts and money at the
wrong moment and look live.

### `CheckInRecorded`

Sent after one successful admission, for the live feed. The dashboard can prepend this row
without waiting for the next `DashboardUpdated`.

```json
{
  "checkInId": "01a05bdf-feb0-7b9d-bc8f-da03a07e6d9b",
  "eventId": "01a05bd7-0000-7000-8000-000000000001",
  "participantName": "Pat Participant",
  "ticketNumber": "EVT-2026-000173",
  "checkedInDate": "2026-09-01T18:30:01.52+00:00"
}
```

## The rule that matters

A broadcast that fails is logged and swallowed. `SignalREventNotifier` does this
deliberately: by the time it runs, the check-in is already committed, and a dropped socket
must not turn a successful admission into an error at the door. The dashboard catches up on
its next refresh.
