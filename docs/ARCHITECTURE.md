# Architecture

## The dependency rule

Four projects, and references point inward only:

```
EventTicket.API
    -> EventTicket.Infrastructure
        -> EventTicket.Application
            -> EventTicket.Domain
```

`Domain` references nothing at all - no EF Core, no ASP.NET, no NuGet package. If something
needs to be added there, that is a signal worth discussing before doing it.

The practical consequence: a business rule can be unit tested without a database, and
swapping PostgreSQL for something else, or SignalR for something else, touches one layer.

## What belongs where

### Domain

Entities, enums, and the rules as pure functions in `Domain/Rules`.

The rules take everything they need as arguments and return a `bool`. They are the single
answer to a question like "may this participant leave feedback", so a handler, a read model
and a test cannot each answer it slightly differently.

```csharp
public static bool IsRegistrationOpen(Event @event, DateTimeOffset now) =>
    @event.Status is EventStatus.Published
    && now >= @event.RegistrationStartDate
    && now <= @event.RegistrationEndDate;
```

### Application

One folder per feature under `Features/`, and inside it `Commands/` and `Queries/`, each
command or query with its handler and its validator beside it. Finding everything about
"submit feedback" means opening one folder.

```
Features/Feedback/
    Commands/SubmitFeedback/
        SubmitFeedbackCommand.cs
        SubmitFeedbackCommandValidator.cs
        SubmitFeedbackCommandHandler.cs
    Queries/GetEventFeedbacks/
    Queries/GetEventFeedbackSummaryStats/
    Dtos/
```

`Common/Interfaces` holds what Application needs from the outside world and refuses to
depend on directly: `IApplicationDbContext`, `ICurrentUser`, `IDateTimeProvider`,
`IEventNotifier`, `IAiService`, `IPasswordHasher`, `IQrCodeGenerator`.

Handlers decide. They do not know about HTTP status codes; they throw
`NotFoundException`, `ForbiddenAccessException` or `ConflictException` and let the API layer
turn those into responses.

### Infrastructure

Everything that touches the outside world, implementing the interfaces above:

- `Persistence` - the `DbContext`, one `IEntityTypeConfiguration` per entity, migrations, the seeder.
- `RealTime` - the SignalR hub and the notifier that pushes to it.
- `Ai` - the language model client, its options, and the prompt factory.
- `Services` - the clock, password hashing, QR rendering.
- `Reminders` - `EventReminderWorker`, the one `BackgroundService`: a timer that sends
  `SendDueEventRemindersCommand` in a scope of its own, so even work nobody requested goes
  through a handler (ADR-0213).

### API

The composition root, and nothing else. A controller binds a request, sends it through
MediatR, and gives the result a status code. If a controller starts making decisions, those
decisions belong in a handler.

## Cross-cutting pieces

### Validation

`ValidationBehavior` runs every registered FluentValidation validator before the handler
sees the request. A handler can therefore read its own properties without re-checking shape,
and validation holds even when the browser skips it.

Shape is validated (a rating is between 1 and 5, a page size is sane). State is not - "has
this user already reviewed this event" needs the database and belongs in the handler.

### Errors

`GlobalExceptionHandler` maps every exception to a `ProblemDetails` response in one place:

| Thrown | Status |
| --- | --- |
| `FluentValidation.ValidationException` | 400 with a field-keyed error dictionary |
| `UnauthorizedAccessException` | 401 |
| `ForbiddenAccessException` | 403 |
| `NotFoundException` | 404 |
| `ConflictException` | 409 |
| Unique index violation (`23505`) | 409 |
| Check constraint violation (`23514`) | 400 |
| `DbUpdateConcurrencyException` | 409 |
| anything else | 500, with the real error in the log and nothing leaked to the caller |

The last three rows matter: they are what a lost race looks like. Two participants
registering for the final seat at the same instant both pass the handler check, and the
database refuses the loser. That surfaces as 409, not 500.

### Identity

The API validates tokens; it does not issue them - that belongs to the authentication
feature. The claim names both sides agree on are in
`Application/Common/Security/JwtClaimNames.cs`, and inbound claim mapping is switched off so
what is written there is what arrives.

`ICurrentUser` reads the caller from the validated token. No handler takes a user id from a
request body, which is what stops a caller from acting as somebody else.

### The assist boundary

`IAiService` lives in Application. The HTTP client, the key, the request shape and the
wording of every prompt live in Infrastructure. Nothing above Infrastructure knows which
provider is configured.

Two properties hold for every implementation:

1. **It builds its own prompt.** The browser sends the named fields of the form it is on.
   `AiPromptFactory` decides what is actually asked. There is no endpoint that forwards
   caller-supplied prompt text.
2. **It does not throw for a provider problem.** A timeout is an ordinary outcome, so
   failure is an `AiResult` the caller reads. Creating an event and reading feedback keep
   working with the provider unreachable, out of quota, or switched off.

With no key configured, `DisabledAiService` is registered instead of the real client. The
application still starts, still runs, and the assist buttons report themselves unavailable.

## Where the guarantees actually live

Application code checks a rule so the caller gets a meaningful answer. The database enforces
it so a race cannot get past it. Both, not either:

| Rule | Checked in | Enforced by |
| --- | --- | --- |
| One review per user per event | `SubmitFeedbackCommandHandler` | unique index on `(event_id, user_id)` |
| Rating between 1 and 5 | `SubmitFeedbackCommandValidator` | `ck_feedbacks_rating_range` |
| One seat-holding ticket per user per event | ticket handler | partial unique index `ux_tickets_event_user_active` |
| One check-in per ticket | check-in handler | unique index on `check_ins.ticket_id` |
| Positive capacity | event validator | `ck_events_capacity_positive` |
