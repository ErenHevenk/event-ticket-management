# Testing

```bash
dotnet test          # the backend
cd frontend && npm test   # the Angular screens
```

317 backend tests and 73 in the browser. xUnit and NSubstitute on one side where a stub is
easier than a hand-written fake, vitest through `ng test` on the other.

## What is tested where

| Layer | How | Why there |
| --- | --- | --- |
| `Domain/Rules` | plain calls, no setup | they are pure functions; if a rule needs a fixture, it is in the wrong place |
| Handlers | EF Core in-memory provider | the question is what the handler decides, not what SQL it writes |
| The provider client | a stubbed `HttpMessageHandler` | the failure paths need a provider that misbehaves on demand, which a real one will not do politely |
| Database constraints | real PostgreSQL, by hand | see below |
| The Angular screens | vitest through `ng test`, with `HttpTestingController` | the questions are what a screen renders and what it puts on the wire, neither of which needs a browser |

## Constraints are checked against real PostgreSQL

The in-memory provider does not apply check constraints or partial indexes, so a test
against it would pass whether or not the constraint exists. That would be worse than no
test at all.

They are verified against the running container instead:

```bash
docker compose exec -T postgres psql -U eventticket -d eventticket \
  -c "INSERT INTO feedbacks (id, event_id, user_id, rating, comment, created_date)
      VALUES (gen_random_uuid(), '<event>', '<user>', 9, 'nine stars', now());"
```

```
ERROR:  new row for relation "feedbacks" violates check constraint "ck_feedbacks_rating_range"
```

The same was done for the unique index on `(event_id, user_id)` and the partial index
`ux_tickets_event_user_active`. If you add a constraint, do this once and paste the error
into your pull request. A constraint nobody has seen reject a row is a guess.

## Races are checked against real PostgreSQL too

A concurrency guard has the same problem a constraint has: the in-memory provider has no
transactions and no row locks, so a test against it passes whether or not the guard exists.
A sequential test - publish one, then publish the other - passes with no lock at all.

The venue claim (ADR-0203) was checked by firing two publishes for two overlapping drafts in
the same room at the same instant, from one process, both requests started before either was
awaited. Eight trials with the lock, and six with the `SELECT ... FOR UPDATE` removed:

```
with the row lock                without it
  200/409 -> 1 Published           409/200 -> 1 Published
  409/200 -> 1 Published           200/200 -> 2 Published  ** double-booked **
  200/409 -> 1 Published           200/200 -> 2 Published  ** double-booked **
  ... 8 of 8 clean                 ... 5 of 6 double-booked
```

That is what "guaranteed, not merely decided" has to mean before it is written in
`docs/BUSINESS_RULES.md`. If you add a guard of this kind, race it both ways and paste the
two columns into your pull request. A guard nobody has watched fail is a guess.

**Re-race a guard when you touch the code that takes it.** Folding the two locks into
`IRowLock` (ADR-0204) rewrote the code that opens the transaction, so both were run again
afterwards - two publishes into one room, and two participants registering for a one-seat
event:

```
venue claim, 8 trials             capacity, 6 trials
  200/409 -> 1 Published            409/201 -> 1 ticket
  409/200 -> 1 Published            201/409 -> 1 ticket
  200/409 -> 1 Published            201/409 -> 1 ticket
  ... 8 of 8 clean                  ... 6 of 6 clean, none oversold
```

A refactor that "changes no behaviour" is exactly the kind of change that quietly drops a
transaction, and the suite stays green either way.

## The in-memory provider will lie to you about LINQ

It evaluates a query in memory, so anything you write in a `Where` clause "works" there -
including things Npgsql cannot translate, which throw at runtime against the real database.

A green handler test therefore does not prove the query runs. When you change a `Where`,
an `OrderBy` or a projection, exercise the endpoint once against the running container
before opening the pull request.

It is worse than a query that throws, because a query that throws at least tells you. The
dangerous case is one that runs on both sides and quietly means something different.

That happened here. `feedback.Comment.Trim() != ""` went into the summary handler to keep a
blank comment from spending one of the fifty slots sent to the provider. It passed in memory
at once, and a manual check with a comment of spaces came back `NothingToProcess`, so it
looked settled.

It was not. Npgsql renders `Trim()` as `btrim(comment, E' \t\n\r')` - four characters -
while .NET's `Trim()` removes every Unicode space. A comment made of non-breaking spaces
therefore survived the SQL guard and reached the provider, which is the exact outcome the
line existed to prevent. Confirmed against the container: the endpoint answered `Disabled`,
meaning it had a comment to send, where the same row in memory answered `NothingToProcess`.

Two lessons worth more than the fix:

- **Check the whole class, not the one case you thought of.** Spaces passed. Tabs and
  newlines passed. Non-breaking spaces did not, and nothing about the code said which group
  a character belonged to.
- **The suite could not have caught this, and still cannot.** The in-memory provider runs
  .NET `Trim()`, so the buggy version passes all 77 tests - verified by putting it back and
  running them. A test that cannot fail for the right reason is not coverage.

The fix stops asking SQL the question. The query now filters only `null` and `""`, which
mean the same thing in every provider, and `string.IsNullOrWhiteSpace` decides whitespace in
.NET after the rows are materialised. That is also what makes the automated test meaningful:
it now exercises the filter that actually decides.

If you find yourself relying on a translated string function to enforce a rule, move the rule
to .NET or check every input class against the container. Do not assume the translation
shares .NET's definition of anything.

## Break it before you trust it

A test asserting that something does **not** happen proves nothing until it has failed.
Green is the default state of a test that checks the wrong thing.

Every negative suite here has been mutation-checked:

- `FeedbackRules.HasAttendingTicket` widened to accept `Cancelled`. Three tests went red,
  including the handler test.
- The `HttpRequestException` catch in `GeminiAiService` disabled. One test went red,
  `Reports_a_dead_provider_instead_of_throwing`.
- `AiPromptFactory` stopped flattening line breaks. Two tests went red, the two that say a
  caller-supplied field cannot fake the structure of the prompt.
- The organizer check replaced with `if (false)` in all three handlers that make it -
  `SummarizeAiFeedbacksCommandHandler`, `GetEventFeedbacksQueryHandler` and
  `GetEventFeedbackSummaryStatsQueryHandler`. Each one's
  `Refuses_an_organizer_who_does_not_run_this_event` went red, and only that one.
- The `string.IsNullOrWhiteSpace` filter in `SummarizeAiFeedbacksCommandHandler` removed.
  `Leaves_out_ratings_that_came_without_a_comment` went red.
- The capacity check in `RegisterForEventCommandHandler` replaced with `if (false)`.
  `Refuses_registration_once_capacity_is_full` went red.
- The ownership check in `GetTicketDetailsQueryHandler` replaced with `if (false)`.
  `Refuses_to_return_somebody_elses_ticket` went red.
- The ownership check in `CancelTicketCommandHandler` replaced with `if (false)`.
  `Refuses_to_cancel_somebody_elses_ticket` went red.
- The status check in `CancelTicketCommandHandler` replaced with `if (true)`, so it always
  refuses. `Cancels_an_active_ticket` went red, proving the guard is not a tautology that
  happens to let the accepted case through by accident.
- The `id`-changed guard in `TicketDetailPage` removed, so a response always applies
  regardless of which id it was requested for. `does not let a stale response overwrite the
  ticket after the id changes` went red.
- The uniqueness check in `GenerateUniqueTicketNumberAsync` replaced with a constant `false`,
  so every draw is accepted without asking the database. Both tests that depend on a
  collision actually happening went red: `Draws_again_when_the_ticket_number_is_already_taken`
  (it kept the colliding number instead of retrying) and
  `Gives_up_after_exhausting_its_attempts_at_a_unique_ticket_number` (nothing ever collided,
  so it never gave up).

Each was reverted and the suite went green again.

One mutation deliberately did **not** go red, and it is the useful one: restoring the
original `Comment.Trim() != ""` query left all 77 tests green. The in-memory provider cannot
tell the two versions apart. When a mutation you expect to fail does not, that is a finding
about the suite, not a licence to skip the change - write down what the tests cannot see.

The screen suites were checked the same way:

- `overlaps` was widened to closed ranges. `leaves back-to-back bookings alone` went red.
- `Completed` was given a transition it does not have. Two tests went red, one in the model
  and one in the grid that draws buttons from it.
- The grid was made to print its own error text instead of the one the API sent.
  `shows the message the API wrote rather than one of its own` went red.

All reverted, green again.

Check-in (Intern 4), same ritual:

- `TicketRules.CanBeCheckedIn` made to return `true` for every status. `Refuses_a_cancelled_ticket`
  and `Refuses_a_ticket_that_has_already_been_used` went red.
- `EventRules.AllowsCheckIn` made to return `true` for `Draft`. `Refuses_when_the_event_is_not_admitting`
  went red.
- `TicketRules.OccupiesSeat` widened to accept `Cancelled`. `A_cancelled_ticket_does_not_count_as_issued`
  went red.

Do this for your own negative tests before opening the pull request, and say in the
description which mutation you tried and which tests caught it.

## Culture

Never assert on a validation message string without pinning the culture in that test.
FluentValidation localises its built-in messages, and `tr-TR` machines produce different
text from `en-US` ones - that is exactly the bug ADR-0012 records. None of the tests here
assert on message text; they assert on the exception type and on which field failed.

## What is deliberately not covered

- Controllers. They bind, send and return a status code; there is nothing in them to break
  that the handler tests do not already cover.
- **The rendered pixels.** There is no browser on the machines this was written on. The screen
  tests assert structure and requests; whether the result looks right is still a job for a
  person with a browser open.
- Screens that do not exist yet. Each owner covers their own as they land. The event screens
  and the ticket screens (`TicketApiService`, `MyTicketsPage`, `TicketDetailPage`,
  `RegisterButton`) use `TestBed` with `provideZonelessChangeDetection` and
  `HttpTestingController`, the same shape as the backend's fakes: real component and real
  template, a stubbed network.
- An end-to-end run through a live provider. It needs a key, costs money, and answers
  differently every time. The stubbed client covers the shapes; the live path is checked by
  hand once per change to the client.
