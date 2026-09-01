# Testing

```bash
dotnet test
```

44 tests at the founding commit. xUnit, and NSubstitute available where a stub is easier
than a hand-written fake.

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
- An end-to-end run through a live provider. It needs a key, costs money, and answers
  differently every time. The stubbed client covers the shapes; the live path is checked by
  hand once per change to the client.

## The Angular suite

```bash
cd frontend
npm test
```

Vitest through `@angular/build:unit-test`, in jsdom. The runner and its dependencies were
already in place at the founding commit; the specs arrived with the first screens. 23 tests.

| What | Spec | Why it is tested there |
| --- | --- | --- |
| The routes | `app.routes.spec.ts` | mounting a lazy guarded route is the only way to find out what it actually renders |
| A shared control | `shared/ui/star-rating/star-rating.spec.ts` | it is used by two screens and is the one control a keyboard user has to be able to operate |
| A screen's behaviour | `features/feedback/participant-feedback-form/*.spec.ts` | what it posts, and what it says back for each status the API can answer with |

Assert against the rendered DOM rather than against component internals. A signal holding
the right value is not the same claim as a participant being able to see it, and the bug
below sat entirely in the gap between those two.

### Route tests are not ceremony

`withComponentInputBinding()` sets **every** input the route has no matching param for to
`undefined`. It does not leave the declared default in place. Point a route straight at a
reusable component and its own defaults are wiped: `input(true, { transform: booleanAttribute })`
arrives as `false`, and a defaulted string arrives empty.

The route still compiles, still resolves, still mounts the component, and the build says
nothing. `/events/:eventId/feedback` shipped like this and rendered an empty grey box where
the form should have been.

So a route needs a host component that declares only what the route really supplies and
passes the rest explicitly, and every route gets a test that mounts it and looks for the
content it is supposed to draw.

### Mutations tried on this suite

- The participant route pointed back at `ParticipantFeedbackForm` directly, the way it was
  before the fix. Two tests went red, and the second named the defect exactly:
  `expected <p class="note"></p> to be null`.
- The `form.invalid` guard in `submit()` replaced with `if (false)`. `refuses to post
  without a rating` went red.
- `comment.trim().length > 0 ? comment.trim() : null` replaced with the raw value, so a
  whitespace-only comment travels to the API. Two tests went red, including `sends no
  comment at all when only whitespace was typed`.

Each was reverted and the suite went green again.
