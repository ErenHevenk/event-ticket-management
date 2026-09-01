# Testing

```bash
dotnet test
```

113 tests after venue/category landed on `develop` and the check-in suite
joined it. xUnit, and NSubstitute available where a stub is easier than a hand-written fake.

## What is tested where

| Layer | How | Why there |
| --- | --- | --- |
| `Domain/Rules` | plain calls, no setup | they are pure functions; if a rule needs a fixture, it is in the wrong place |
| Handlers | EF Core in-memory provider | the question is what the handler decides, not what SQL it writes |
| The provider client | a stubbed `HttpMessageHandler` | the failure paths need a provider that misbehaves on demand, which a real one will not do politely |
| Database constraints | real PostgreSQL, by hand | see below |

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

## Break it before you trust it

A test asserting that something does **not** happen proves nothing until it has failed.
Green is the default state of a test that checks the wrong thing.

Both negative suites here were mutation-checked at the founding commit:

- `FeedbackRules.HasAttendingTicket` was widened to accept `Cancelled`. Three tests went
  red, including the handler test. Reverted, green again.
- The `HttpRequestException` catch in `GeminiAiService` was disabled. One test went red -
  `Reports_a_dead_provider_instead_of_throwing`. Reverted, green again.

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
- The Angular application. Worth adding when the screens exist.
- An end-to-end run through a live provider. It needs a key, costs money, and answers
  differently every time. The stubbed client covers the shapes; the live path is checked by
  hand once per change to the client.
