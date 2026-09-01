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

### `DashboardUpdated`

Sent after anything that changes an event's counters. Shape to be fixed by Intern 4;
the indicators the brief asks for are total capacity, tickets issued, checked in, remaining,
and occupancy rate.

### `CheckInRecorded`

Sent after one successful admission, for the live feed. Shape to be fixed by Intern 4.

## The rule that matters

A broadcast that fails is logged and swallowed. `SignalREventNotifier` does this
deliberately: by the time it runs, the check-in is already committed, and a dropped socket
must not turn a successful admission into an error at the door. The dashboard catches up on
its next refresh.
