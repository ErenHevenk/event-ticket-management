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

**Status:** superseded by ADR-0100, removed

Until the authentication feature can issue tokens, `tools/dev-token.ps1` mints one for a
seeded account using the same signing key the API reads from user-secrets.

It is deliberately outside the application: no endpoint, no service registration, nothing
compiled into the API. It checks no password and it must never grow one.

The browser half was the `/sign-in` route in `frontend/src/app/features/dev/dev-sign-in`,
which did nothing but accept a pasted token. Same reasoning, same lifetime.

Both are removed in this pull request, which lands the real login endpoint and the real
`/sign-in` screen the temporary route named as its replacement.

## ADR-0100 - Refresh tokens are opaque random values, rotated on every use

**Status:** accepted

`IJwtTokenService.CreateRefreshTokenValue()` returns 64 random bytes, base64url-encoded. Not
a JWT: it carries no claims, and nothing about it can be verified offline. Its only job is
to be looked up in `refresh_tokens`, which is also what makes it revocable - a signed JWT
refresh token would stay valid until it expired even if the row backing it were deleted.

`POST /api/auth/refresh` revokes the presented token and issues a new one in the same
request, rather than letting the same refresh token be used repeatedly until it expires.
A token that is replayed after its rightful owner has already used it once - the shape a
stolen-and-later-used token takes - is then rejected instead of silently accepted, because
the row it names is already revoked. The cost is that a client which loses the response to
a successful refresh (a dropped connection, a crash between the response and writing the
new token to storage) is signed out and has to sign in again; that is judged cheaper than
a refresh token that keeps working indefinitely once it has leaked.

Login failure and refresh failure both raise `InvalidCredentialsException` rather than
`UnauthorizedAccessException`, and both are mapped to `401` in `GlobalExceptionHandler`. The
existing `UnauthorizedAccessException` case answers with a fixed message, "This operation
requires a signed-in user" - correct for `ICurrentUser.RequireUserId()`, wrong for "the
password was incorrect" or "the refresh token was already used". `InvalidCredentialsException`
carries its own message instead of a fixed one, because the two situations are different
facts and a caller debugging a failed sign-in should see the fact that applies.

## ADR-0101 - Refresh rotation is serialized with `IRowLock`, not a plain read-check-write

**Status:** accepted

Rotation used to read the token, check `IsActive`, and save `RevokedAt = now` on the same
tracked entity - check-then-act with nothing atomic about the write. Two requests presenting
the same refresh token at the same instant both read it active and both rotate it, handing
out two fresh pairs for one presented token. Caught in PR #12 review, the same way ADR-0203's
and ADR-0300's races were caught: by reasoning about two callers landing between the read and
the write, not by running the sequential tests.

The fix reuses `IRowLock.OnRefreshTokenAsync`, the same mechanism ADR-0204 already gives the
capacity and venue checks, rather than a database-level conditional update
(`UPDATE ... WHERE revoked_at IS NULL`). That alternative was tried first and reverted: it is
real and it is atomic on PostgreSQL, but EF Core's in-memory provider does not implement
`ExecuteUpdate`/`ExecuteDelete` at all - confirmed against the exact package version this
solution pins, not assumed - so it would fail every existing handler test on the statement
the fix depends on rather than on anything the test is actually about. `IRowLock` is designed
around that exact limitation - see its own remarks - and `FakeRowLock` gives the handler test
a way to assert the lock was taken and committed, which the reverted version had no
equivalent for.

The lock is acquired on the token's id, found by a lookup on its value first; the row is
re-read and re-checked only after the lock is held, so a token that changed between the
lookup and the lock is re-read rather than trusted.

**Not yet re-raced.** `PostgresRowLock.OnRefreshTokenAsync` is the same `SELECT ... FOR
UPDATE` shape ADR-0203 and ADR-0300 already proved against a running container, but this is
a new lockable row and `docs/TESTING.md` asks for every guard to be watched fail before it is
trusted, not inferred from a sibling. Left for whoever picks this up next to run the same way
- two refresh requests for one token, fired before either is awaited - and paste the two
columns into the pull request.

## ADR-0102 - AuditLog is written by a pipeline behavior a handler opts into, not by convention

**Status:** accepted

The entity, the table and the `DbSet` existed from the founding commit with nothing ever
writing to it - easy to leave that way indefinitely, since nothing fails when a row that
should exist does not. The brief asks for a trail of the critical operations and of
external-service failures (§6, §12); this is that trail's writer.

**The mechanism.** `IAuditTrail.Record(action, entityName, entityId, actorUserId?)` is where a
handler says what happened, injected the same way `ICurrentUser` already is. Nothing is
written when `Record` is called - it only appends to an in-memory list for the request.
`AuditLoggingBehavior<TRequest,TResponse>`, registered in the MediatR pipeline the way
`ValidationBehavior` already is, calls the handler, and only if it returns without throwing
does it turn whatever was recorded into `AuditLog` rows and save them. A refused command -
the wrong role, a conflict, a validation failure - throws before reaching this, so nothing is
recorded for an operation that did not actually happen. The write is its own
`SaveChangesAsync`, wrapped in a catch that logs and swallows: the operation the trail
describes has already committed by the time this runs, so a trail that fails to write about
it must not turn that success into a failure the caller sees.

**Why opt-in, not automatic.** The alternative was a behavior that logged every command by
itself, keyed off the request's type name. That answers a different question than the one
asked - "which operations are critical" has to be a decision written down somewhere, and a
blanket logger makes that decision by accident, one row per request, most of them nobody
would ever read. `IAuditTrail` on its own makes no decision either; the decision is made once
per handler, at the line that calls `Record`, next to the write it is describing.

**Why not a marker interface on the command.** A first draft had commands implement
`IAuditableRequest<TResponse>` and pull the entity id back out of the response. Register's
response is a token pair, not the new user - the id the trail wants is not in it, and getting
it there would mean widening a DTO that already ships to the browser for a concern the
browser has no reason to know about. Recording from inside the handler, where the entity
already exists as a variable, sidesteps the question entirely.

**Why the actor can be overridden.** `ICurrentUser.UserId` is right for almost everything -
the signed-in caller is the one who did it. Registration is the one operation in this module
where that is wrong: it happens before there is a token to be signed in with, and the actor
is the account being created, not nobody. `Record`'s optional `actorUserId` exists for exactly
that one shape of exception, not as a general escape hatch.

**Applied so far:** `RegisterCommand` (`UserRegistered`) and `UpdateCurrentUserCommand`
(`UserProfileUpdated`) - the two operations in this module that change a `User` row outside
of token housekeeping. `LoginCommand`, `RefreshCommand` and `LogoutCommand` were left out on
purpose: routine, and a row every time somebody signs in is exactly the noise the brief's
"not a row per request" reading warns against.

**What this does not cover yet.** The behavior runs pipeline-wide the moment it is
registered, the same as validation does - a handler in any module gets a trail the instant it
calls `Record`, with no further wiring. Publishing an event, cancelling a ticket, admitting
someone at the door and an assist call failing all read as critical by the same test this
module's two operations were picked with, but marking another intern's handler is that
intern's call to make, not this branch's to make for them. Left for whoever owns each of
those to add one `Record` call where the brief already asks for one.

## ADR-0200 - Case-insensitive search lowercases the term invariantly, the column in the database

**Status:** accepted

A search term is folded with `ToLowerInvariant()`; the column beside it stays `ToLower()`.
The test assembly is pinned to the invariant culture in `TestSupport/InvariantCultureForTests`.

The two sides look inconsistent and are not. The term is lowercased by .NET, on the culture
of whatever machine the API runs on - and on a tr-TR machine `"ISTANBUL".ToLower()` is
`"ıstanbul"` with a dotless i, which matches nothing in the database. The column is never
touched by .NET at all: EF translates it to PostgreSQL's own `lower()`, which has no
culture. `ToLowerInvariant()` has no SQL translation, so it cannot be used on that side.

This was not theoretical. The first venue search test failed on exactly this, on a Turkish
Windows machine, before the rule above was written down.

The test pin is a separate problem with the same cause: the handler tests run on the EF
in-memory provider, so the column side is executed by .NET after all. Without the pin, a
suite that is green in Ankara can be red in Berlin, or the reverse. ADR-0012 pinned
FluentValidation for the same reason.

Applies to every list endpoint that grows a search box, not only venues.

## ADR-0201 - A draft does not reserve its venue; publishing does

**Status:** accepted

`EventRules.HoldsTheVenue` counts an event as occupying its room in every status except
`Draft` and `Cancelled`. The double-booking check therefore ignores drafts, and publishing
is where the room is actually claimed.

The alternative was to let a draft hold the room from the moment it is created. It reads
as the safer option and it is worse: a draft is private to its organizer, so a room would
be blocked by something nobody else can see, and an abandoned draft would hold a Saturday
evening until somebody went looking for why.

The consequence is deliberate. Two organizers may both draft the same evening in the same
room, and both drafts are legal. Whichever publishes first takes it; the second gets a 409
naming the event in the way. That is a real refusal an organizer can act on, at the moment
it means something, rather than a warning weeks earlier about a plan that may not happen.

Cancelling gives the room back, which is the other half of the same decision. Completing
does not: a completed event still occupies the hours it occupied, so `HoldsTheVenue` accepts
it. "The event has happened" is not "the room is free that evening", and nothing later
should read it that way.

One consequence is stricter than "a draft is just a sketch", and it is deliberate: creating
a draft into a slot that is already taken is refused too, not only publishing it. Letting an
organizer fill in a whole draft that can never leave Draft is not kindness. The rule the
refusal enforces is still the publish-time one; this only moves the telling earlier.

## ADR-0202 - Venue occupancy treats an event as a half-open range

**Status:** accepted

`EventRules.Overlaps` uses `startA < endB && startB < endA`, so `[start, end)`.

A workshop that ends at 12:00 and a talk that starts at 12:00 do not collide. Closed ranges
would refuse the second booking, and a room used back to back all day is the normal case,
not the exception.

The check exists twice and cannot be written once: the rule is a pure function, and the
query in `VenueAvailability` has to be an expression PostgreSQL can run. Two handler tests
pin them together - `Back_to_back_bookings_are_allowed` and `A_draft_does_not_reserve_the_room`
both fail if the query drifts from the rule. That pairing is the point; without it the
duplication is a bug waiting to happen.

## ADR-0203 - The venue claim is serialized on the venue row, not only checked

**Status:** accepted

> Superseded in part by **ADR-0204**: the interface described below is now `IRowLock.OnVenueAsync`.
> The decision - a row lock on the venue - is unchanged.

`IVenueScheduleLock` takes `SELECT ... FOR UPDATE` on the **venue** row inside a
transaction that covers the conflict query and the status write. Publishing always takes
it; an update takes it when the event already holds the room.

Without it the claim is check-then-act. Two organizers publishing overlapping drafts into
one room at the same instant both read "no conflict" and both write `Published`, and the
409 the handler is so careful about never fires. The sequential test does not catch it and
the in-memory provider never would.

**Why the venue row and not the events.** Two publishes into one room are two different
event rows; there is no row they both touch except the venue. Locking the events would
serialize nothing.

**Why not an exclusion constraint.** `EXCLUDE USING gist (venue_id WITH =, tstzrange(start_date, end_date) WITH &&)`
filtered to the occupying statuses is stronger - it would hold against a hand-written
`INSERT` as well. It also needs a migration and `btree_gist`, and migrations are the one
thing that genuinely breaks when two people add one at once. The row lock closes the race
the application can actually lose today. The constraint is the better answer when somebody
is adding a migration anyway; this ADR is where to start that conversation.

**Why a second interface.** `IEventCapacityLock` (ADR-0300) is the same mechanism pointed at
a different row, and the two are worth folding into one abstraction. Not from here: that one
is Intern 3's, it landed first, and rebuilding another intern's module to save a file is
exactly what `docs/TEAM_SYNC.md` asks us not to do. The fold is mine to open once this has
landed too, and it is a small branch - one interface, two implementations, two fakes.

## ADR-0204 - The two row locks are one interface

**Status:** accepted

`IEventCapacityLock` (ADR-0300) and `IVenueScheduleLock` (ADR-0203) were the same mechanism
written twice: open a transaction, take `SELECT ... FOR UPDATE` on one row, commit or roll
back. Two interfaces, two scope interfaces, two Postgres implementations, two fakes, and two
service registrations - differing only in a table name.

They are now `IRowLock`, with a method per lockable row:

```csharp
Task<IRowLockScope> OnEventAsync(Guid eventId, CancellationToken cancellationToken);
Task<IRowLockScope> OnVenueAsync(Guid venueId, CancellationToken cancellationToken);
```

**A method per row rather than a table name and an id.** `AcquireAsync("venues", id)` would
be shorter and worse: which rows this application serializes on is worth being able to read
off the interface, each one has a different reason that belongs next to it, and a table name
assembled from a string is how an injection gets in. Only the id is a parameter.

**Why this was not done when the second lock was written.** ADR-0203 said it: rebuilding
another intern's module while both changes sit in open pull requests is what
`docs/TEAM_SYNC.md` asks us not to do. Both have landed, so this is the moment, and it is
the branch that ADR promised.

**What it bought beyond one less file.** The two fakes were not equivalent - one counted what
it was asked to do and one was a no-op - so the capacity path had no test saying the handler
took the lock at all. One shared fake made that assertion cheap, and it is now made on both
paths, including that a *refused* handler holds the lock and never commits.

No behaviour changed. Both races were re-run against the real container after the fold; the
numbers are in `docs/TESTING.md`.

## ADR-0300 - Capacity is guarded with a row lock, not an optimistic counter

**Status:** accepted

> Superseded in part by **ADR-0204**: the interface described below is now `IRowLock.OnEventAsync`.
> The decision - a row lock on the event - is unchanged.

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

## ADR-0400 - Check-in is one transaction, and the database is the last word on a double scan

**Status:** accepted

`ValidateAndCheckInCommand` writes the `CheckIn` row and sets `Ticket.Status` to `CheckedIn`
in a single `SaveChanges`. The door is told 409 by the handler when the ticket is already
`Cancelled` or `CheckedIn`; two scanners hitting the same Active ticket at the same instant
are stopped by the unique index on `check_ins.ticket_id` and by `xmin` on `tickets`.

A SignalR push that fails after that commit is logged and swallowed. The person is already
in the room; a dropped dashboard socket must not turn the admission into an error at the
gate. The organizer screen reloads the counters on its next `GET` or on reconnect.

## ADR-0500 - A route points at a page component, never at a shared one

**Status:** accepted

`provideRouter` runs with `withComponentInputBinding()`. For any input the route has no
matching parameter, query value or data entry, Angular assigns `undefined`. It does not skip
the input and it does not leave the declared default in place.

So a route aimed straight at a reusable component silently erases that component's defaults.
`input(true, { transform: booleanAttribute })` arrives as `booleanAttribute(undefined)`,
which is `false`. A defaulted string arrives empty. TypeScript does not object, because the
input is typed correctly and the router injects `undefined` at runtime.

Nothing reports it. The route resolves, the guard passes, the component mounts, the build is
clean and the console is silent. Only the pixels are wrong. This shipped once already:
`/events/:eventId/feedback` drew an empty grey box instead of the feedback form, and it took
opening the page in a browser to notice.

Each route therefore gets a small page component that declares only the inputs the route
genuinely supplies, and passes everything else on explicitly. `ParticipantFeedbackPage` and
`EventDescriptionDraftPage` are the examples. The cost is about ten lines per route.

Only the component the router instantiates is affected. A component used as a child is fine:
its parent template passes its inputs, and the router never touches it.

Two alternatives were rejected. Dropping `withComponentInputBinding()` and injecting
`ActivatedRoute` everywhere puts boilerplate in every screen to solve a problem that appears
in a few. Making every shared component tolerate `undefined` in its transforms spreads
router-specific defensiveness into components that should not know the router exists, and it
has to be remembered for every input anyone ever adds.

`docs/TEAM_SYNC.md` carries the rule; this records why it is not worth simplifying away.

## ADR-0501 - CI runs both suites on every pull request

**Status:** accepted

`docs/TEAM_SYNC.md` asks for a green suite before a pull request is opened, but nothing
checked it. "The tests pass" reached the reviewer as a claim, and the reviewer's only way to
verify it was to check the branch out and run it themselves, which nobody does every time.

A GitHub Actions workflow now runs `dotnet build` and `dotnet test`, and `npm test` and
`npm run build`, on every pull request to `develop`.

Both jobs run on every pull request, with no path filters. A filtered job that does not run
reports no status, and a reviewer cannot tell that apart from a job still in progress; the
few wasted minutes are worth more than that ambiguity.

The build does not run with `-warnaserror`. `Directory.Build.props` does not set
`TreatWarningsAsErrors`, and TEAM_SYNC keeps "clean, warnings included" as something a human
reads. Making it a hard gate here would be a stricter policy than the team agreed to, decided
by whoever happened to write the workflow.

`@angular/build:unit-test` fails outright when no spec matches its patterns, so a repository
with a configured runner and no specs cannot have a green frontend job. `frontend/src/app/app.spec.ts`
exists to keep that floor in place, so the workflow does not depend on another branch merging
first.

Whether a failing check should block merging is a repository setting, not a file, and is left
to the repository owner.
