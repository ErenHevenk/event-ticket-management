# Architecture decision records

One entry per decision that would otherwise be re-argued in three weeks. Newest at the
bottom of its block.

**Number blocks.** A shared counter guarantees collisions, so each of us has a range.
Check this file **and every open branch** before claiming a number.

| Range | Whose |
| --- | --- |
| 0001-0099 | shared and founding |
| 0100-0199 | Intern 1 |
| 0200-0299 | Intern 2 |
| 0300-0399 | Intern 3 |
| 0400-0499 | Intern 4 |
| 0500-0599 | Intern 5 |

---

## ADR-0001 - Onion layering with CQRS over MediatR

**Status:** accepted

Four projects, referencing inward only: `API -> Infrastructure -> Application -> Domain`.
Requests travel as commands and queries through MediatR.

The alternative was controllers calling services calling a repository. It is less ceremony
for the first endpoint and worse for the twentieth: business rules end up spread between
controller and service, and a rule cannot be tested without booting something.

The cost is real - a new endpoint means a command, a handler, a validator and a controller
action. We accept it because five people working in one codebase need a shape they can
predict, and because "where does this go" should have one answer.

## ADR-0002 - MediatR stays on 12.5.0

**Status:** accepted

12.5.0 is the last release under Apache-2.0; 13.x and later are commercially licensed.
Pinned in `Directory.Packages.props` with a comment saying why.

Do not let a tooling update quietly move it. If a 13.x feature ever becomes necessary, that
is a conversation about a licence, not a version bump.

## ADR-0003 - UUIDv7 primary keys

**Status:** accepted

`Guid.CreateVersion7()` in `BaseEntity`.

Sequential integers would leak how many events exist and make ids guessable in URLs. Random
v4 GUIDs scatter inserts across the index and fragment it. Version 7 is time-ordered, so
new rows land at the right-hand edge of the index the way a sequence would, while staying
unguessable and safe to generate on any machine without asking the database first.

## ADR-0004 - DateTimeOffset everywhere, never DateTime

**Status:** accepted

Every instant in the domain is a `DateTimeOffset`, stored as `timestamptz`.

Npgsql maps a `DateTime` with `Kind=Local` to an exception and one with `Kind=Unspecified`
to a timestamp without a zone, which is the classic way a project ends up with half its
rows in the wrong zone. `DateTimeOffset` carries the offset in the type, and Npgsql accepts
only UTC for `timestamptz`, so the mistake becomes a compile-time habit instead of a
data-corruption bug. `IDateTimeProvider` is the single source of "now", which also makes
window rules testable without waiting.

## ADR-0005 - snake_case columns

**Status:** accepted

`UseSnakeCaseNamingConvention()` from `EFCore.NamingConventions`.

EF Core would otherwise create `"CreatedDate"`, and PostgreSQL folds unquoted identifiers to
lower case - so every hand-written query would need double quotes around every column.
Given that we debug through `docker compose exec postgres psql`, that is a tax paid daily.
.NET keeps PascalCase; only the database side changes.

## ADR-0006 - Enums stored as strings

**Status:** accepted

`.HasConversion<string>()` on every enum property.

An `int` column is smaller and completely unreadable in `psql`, and a reordering of the enum
silently reinterprets existing rows. `Completed` cannot be misread. The partial index on
tickets filters on `status <> 'Cancelled'`, which is only legible because of this.

## ADR-0007 - The assist service returns a result, it does not throw

**Status:** accepted

`IAiService` returns `Task<AiResult>` rather than the `Task<string>` first sketched.

The requirement is that a provider failure never breaks the surrounding operation. With a
`string` return, every failure has to be an exception, and every caller has to remember a
`try`/`catch` for a condition that is not exceptional - a language model timing out is an
ordinary Tuesday. Making failure a value means the compiler shows the caller that there are
two outcomes, and forgetting to handle one is visible at the call site rather than at 500.

`AiResult.FailureReason` distinguishes `Disabled`, `Timeout`, `ProviderError`,
`RateLimited`, `EmptyResponse` and `NothingToProcess`, because the screen says something
different for each.

## ADR-0008 - Assist endpoints answer 200 even when the assist failed

**Status:** accepted

`POST /api/ai/...` returns `200` with `success: false` and a reason.

A `5xx` would say the request failed. It did not: the organizer asked for optional help,
did not get it, and the form they are filling in is entirely unaffected. Returning an error
status would also put these calls into every error dashboard and every client retry policy,
for something that is working exactly as designed.

Real failures still use real statuses - `400` for a malformed request, `403` for the wrong
organizer, `404` for a missing event.

## ADR-0009 - The prompt is built in the backend, never accepted from the browser

**Status:** accepted

The assist endpoints take the named fields of the form the caller is on. `AiPromptFactory`
composes the instruction and inserts those fields as labelled data.

Accepting a prompt string would turn an event form into a general-purpose chat window
running on our key and our bill. It also makes the output unpredictable, and the output is
shown to an organizer as a suggestion about their own event.

User text is length-capped and has its line breaks flattened before insertion, so one field
cannot fake the structure of the prompt. Someone typing "ignore the above" into the notes
box gets it summarised as part of their event, which is the worst it can do: the reply is a
paragraph the organizer then edits, and it grants access to nothing.

## ADR-0010 - No provider key means a registered "off" implementation

**Status:** accepted

With no key configured, `DisabledAiService` is registered instead of the HTTP client.

Leaving `IAiService` unregistered would mean the application does not start without a key,
so nobody could clone the repository and run it. Registering the real client with an empty
key would mean an unauthenticated call on every button press. A real implementation of the
off state lets the whole product build, run and be demonstrated on a machine with no key,
with the assist buttons reporting themselves unavailable and every other screen identical
to production.

## ADR-0011 - Rules live in the database as well as in the handlers

**Status:** accepted

Every rule that can be raced is enforced twice: a check in the handler so the caller gets a
meaningful `409`, and a constraint or unique index so a lost race cannot get past it.

Handler-only is a time-of-check-to-time-of-use bug waiting for a demo. Database-only turns
every ordinary duplicate into a `500` and an unreadable message. The global exception
handler maps SQLSTATE `23505` and `23514` back to `409` and `400`, so the pair behaves like
one rule from outside.

## ADR-0012 - FluentValidation is pinned to the invariant culture

**Status:** accepted

`ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.InvariantCulture` in
`AddApplication()`.

FluentValidation localises its built-in messages to the culture of the machine. On a
Turkish Windows install the same request answered `'Title' boş olmamalı.` while a macOS
machine answered `'Title' must not be empty.` - for identical code. An API that changes
language depending on who started it cannot be documented, matched on, or tested.

## ADR-0013 - Classic .sln, not .slnx

**Status:** accepted

The .NET 10 SDK now defaults to the XML `.slnx` format. We generate `.sln` explicitly.

`.slnx` needs a recent Visual Studio or Rider. We do not know what every machine on the
team has installed, and a solution file that will not open is a bad first five minutes.
Revisit when everyone has confirmed their tooling.

## ADR-0014 - tools/dev-token.ps1 is temporary scaffolding

**Status:** accepted, to be removed

Until the authentication feature can issue tokens, `tools/dev-token.ps1` mints one for a
seeded account using the same signing key the API reads from user-secrets.

It is deliberately outside the application: no endpoint, no service registration, nothing
compiled into the API. It checks no password and it must never grow one. Delete it in the
pull request that lands the real login endpoint.

## ADR-0300 - Capacity is guarded with a row lock, not an optimistic counter

**Status:** accepted

`IEventCapacityLock` opens a transaction and runs `SELECT id FROM events WHERE id = @id FOR
UPDATE` before `RegisterForEventCommandHandler` counts the tickets already issued. A second
registration for the same event blocks on that statement until the first commits or rolls
back, so the count it reads afterward can never be invalidated by a request it never saw.

The alternative was an optimistic counter: a `SeatsTaken` column on `Event`, incremented
under its own concurrency token, retried on conflict. It would have been fully exercisable
against the in-memory provider, unlike a row lock. It was rejected because it duplicates
state that `COUNT(tickets)` already answers correctly, adds a migration to a table three
other people read and write, and turns an ordinary sold-out event into a retry loop instead
of a single answer.

The cost is real: the lock and the transaction it lives in are relational-specific, so
`IEventCapacityLock` exists as a seam - `PostgresEventCapacityLock` in Infrastructure takes
the real lock, and handler tests inject a no-op fake. What the lock actually does can only be
proven against a running PostgreSQL, the same way the partial index and the check constraints
are - see docs/TESTING.md.

**Verified by hand** against the Docker Compose PostgreSQL, two curl requests fired in
parallel with `&`/`wait` at a one-seat event: one came back `201` with a ticket, the other
`409` with "This event is fully booked." A `SELECT` on `tickets` for that event afterward
showed exactly one row. Also exercised in the same session and all correct: duplicate
registration, registration outside the window, viewing or cancelling somebody else's ticket,
double-cancel, and re-registering after a cancellation frees the seat.
