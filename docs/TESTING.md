# Testing

```bash
dotnet test          # the backend
cd frontend && npm test   # the Angular screens
```

408 backend tests and 188 in the browser. xUnit and NSubstitute on one side
where a stub is easier than a hand-written fake, vitest through `ng test` on the other.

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

**The waitlist promotion (ADR-0302) reuses the capacity lock rather than adding a new one.**
Checked the same way: a one-seat-short event, two participants waitlisted, two of its tickets
cancelled at the same instant.

```
with the lock                              without it
  204/204 -> both waiters promoted           204/409 -> ** one waiter promoted, the other
  (one cancel visibly waited ~2s behind         still waiting forever; the 409'd request's
  the other's transaction rather than           own cancel rolled back entirely - its ticket
  running concurrently)                         stayed Active, uncancelled **
```

Only one trial each, not the six-to-eight of the checks above - this is a bonus feature and
the shape of the race is identical to capacity's, already proven repeatable there. Worth
recording plainly: the first attempt at the "without it" column came back clean by accident -
both requests happened to run far enough apart in wall-clock time that neither read the
waitlist before the other had already committed and removed the entry it promoted. Widening
an artificial delay between the read and the write (temporary, for this measurement only) is
what made the window reliably overlap. A race that doesn't reproduce on the first try is not
evidence it isn't there.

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

### The organizer report, checked against the container

`GET /api/events/reports` was the next thing to lean on this, because almost none of it is a
plain `Where`: a `GroupBy` on a composite key, a second `GroupBy` feeding an aggregate, an
`IN (subquery)` from an unpaged query reused twice, and a `SUM` that has to survive matching
no rows at all. All of that passes in memory whether or not Npgsql can render it.

Run against the container on the development database, signed in as the seeded organizer:

| Checked | Answer |
| --- | --- |
| The six seeded events | `200`, and the arithmetic is checkable by hand - 1 of 25 is 4% fill, 1 of 2 is 50%, 1 of 120 rounds to 0.8% |
| `?search=zzznotfound` - no rows at all | `200` with zeroes, not an exception. This is the `SUM` over an empty set: it is `NULL` in SQL, and the `(int?)` cast is what keeps it from throwing |
| `?pageSize=1` | one row in `items`, `totals.eventCount` still 6 and `totals.capacity` still 457 - the claim ADR-0205 is built on, end to end |
| `?status=Published` | totals follow the filter: 3 events, capacity 322 |
| A participant's token | `403`. No token: `401`. `?pageSize=500`: `400` |

The row numbers were also reconciled against Intern 4's dashboard for the same event, which
is the check that matters most, because the two screens read the same tickets:

```
dashboard : totalCapacity 2, totalTicketsIssued 1, checkedInCount 0, occupancyRate 0%
report    : capacity 2, seatsTaken 1, checkedIn 0, fill 50%, turnout 0%
```

Same counts underneath, and the two percentages differ because they are different questions -
see ADR-0205. **Not** verified against the container: a non-zero `checkedIn`, because the
development database had no check-ins and manufacturing one would have meant altering data
somebody else was using. The `CheckedIn` bucket is the same grouped query as the `Active` one
that did run, and the arithmetic on it is unit-tested.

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
- `WaitlistRules.IsFull` loosened from `>=` to `>`. Three tests went red: the boundary case
  in `WaitlistRulesTests`, and the two `JoinWaitlistCommandHandlerTests` that depend on a
  seat-for-seat-full event actually counting as full.
- The FIFO ordering in `CancelTicketCommandHandler`'s promotion query flipped from
  `OrderBy(CreatedDate)` to `OrderByDescending`. `Cancelling_promotes_the_oldest_waiting_participant`
  went red - it promoted the newest waiter instead of the oldest.
- The `EventRules.IsRegistrationOpen` guard added around the promotion in
  `CancelTicketCommandHandler` (see ADR-0302's addendum - caught in review, before merge) replaced
  with `if (true)`. All four new tests went red:
  `Cancelling_does_not_promote_into_an_event_no_longer_taking_registrations` for
  `RegistrationClosed`, `Completed` and `Cancelled`, and
  `Cancelling_does_not_promote_once_the_registration_window_has_closed` - each showed a second,
  stray `Active` ticket in the collection where only the cancelled one should be.
- `AiAuditActions.ForOutcome` made to return an action for every outcome, so a successful
  assist and an unconfigured one both reach the trail. All three "records nothing" tests went
  red, and only those.
- The `IAuditTrail.Record` call in `SubmitFeedbackCommandHandler` moved above the three guards,
  so a refused review is recorded as if it happened. `Records_nothing_when_the_review_is_refused`
  went red, and so did `Records_the_review_in_the_audit_trail` - it recorded the event id
  rather than the review's, which is the second thing that goes wrong when a `Record` moves.
- The `IAuditTrail.Record` call in `RegisterForEventCommandHandler` moved above the duplicate-
  registration and capacity guards. `Records_nothing_when_registration_is_refused` went red -
  a refusal now recorded an entry with `Guid.Empty` as the ticket id, since no ticket exists
  yet at that point in the method. `Records_the_registration_in_the_audit_trail` went red too,
  for the same reason as the feedback case above: a successful call now produced two entries,
  the stray early one plus the real one.
- The `IAuditTrail.Record` call in `CancelTicketCommandHandler` moved above the ownership and
  status guards. `Records_nothing_when_the_cancellation_is_refused` went red, and
  `Records_the_cancellation_in_the_audit_trail` went red alongside it - a successful cancel now
  produced two entries instead of one.

- The request token in `OrganizerFeedbackPanel.load` replaced with a constant, so any
  response applies whichever load it belongs to. `ignores a response for the event it has
  already navigated away from` went red.
- The panel's summary error made to write the list error too, which is what a single shared
  error signal amounted to. `still shows the comments that did load` went red.
- The panel's page reset removed, so a new event keeps the page number of the old one.
  `starts a different event at page one` went red - **after** the test was corrected; see
  below.
- The empty-page branch of the comments template made unreachable. `says so when a page comes
  back with nothing on it` went red.
- `EmptyResponse` no longer distinguished from a failure with no reason. `reports an empty
  assist answer as empty rather than as a generic failure` went red.
- The root redirect made unconditional again and the `**` route removed. Two route tests went
  red, one for each.

Each was reverted and the suite went green again.

## Two mutations that stayed green, which is why the step exists

Both were tests of mine, and both looked fine until something was deliberately broken under
them.

**A test that asserted the wrong thing.** `starts a different event at page one` flushed a
response *claiming* to be page 3 and then checked the next request asked for page 1. But
`currentPage` is only written by the pager, so it had never left 1: removing the reset changed
nothing and the test stayed green. It now pages forward through the UI first, and the same
mutation turns it red.

**A test that could not fail at all.** A spec asserted that a read-only star renders smaller
than an interactive one, by reading `getComputedStyle`. jsdom does not apply component
stylesheets, so it measured the default size and passed no matter what the stylesheet said -
including against the broken selector it was written to catch. It was deleted rather than
kept. What actually settled that question was measuring in a real browser: 25.6px with the old
selector, 16.8px with `:host(...)`. Anything about rendered size belongs there, not here.

One more deliberately did **not** go red, and it is the useful one: restoring the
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

Organizer report (Intern 2), same ritual:

- The totals were scoped to the page rather than the filtered set - the whole failure
  ADR-0205 exists to prevent. `Totals_cover_every_event_not_only_the_page` went red.
- `SeatsTaken` had its `TicketRules.OccupiesSeat` filter removed, so a cancelled ticket
  counted as a seat again. Four tests went red, including
  `A_cancelled_ticket_gives_its_seat_back` and both rate tests.
- The zero-denominator guard in `ReportRates` was removed. Two went red with `Actual: NaN`.

That third one is worth the extra sentence, because the **first attempt at it stayed green**.
Replacing the guard with `Math.Max(whole, 1)` changed nothing any test could see: whenever the
denominator is zero the numerator is zero too - nobody can be checked in to an event nobody
holds a seat at - so `0 / 1` and the guard both answer 0. It is an equivalent mutation, not a
gap in the suite, and the tests do catch the real thing once the division is actually left to
happen. Worth writing down because it looked for a minute like the guard was dead code, and
it is not: without it the expression is `0 / 0`, and `NaN%` reaches the screen.

Do this for your own negative tests before opening the pull request, and say in the
description which mutation you tried and which tests caught it.

## The assist failure paths, rehearsed against a stand-in provider

The assist endpoints promise something specific: a provider that is slow, angry or absent
costs the organizer a note on the screen and nothing else. Both endpoints answer **200 either
way**, with `success: false` and a reason, because nothing the organizer actually asked for
has broken.

That promise is only worth as much as the last time somebody watched it happen, and it cannot
be watched against the real provider - a key costs money and Gemini will not return a 429 on
request. So `tools/ai-stub.mjs` speaks the shape of the `generateContent` endpoint and answers
however you tell it to:

```powershell
node tools/ai-stub.mjs                      # listens on 5099

$env:Ai__ApiKey  = 'stub-key'               # only has to get past AiOptions.IsConfigured
$env:Ai__BaseUrl = 'http://127.0.0.1:5099/'
dotnet run --project src/EventTicket.API
```

Environment variables rather than user-secrets on purpose: they last exactly as long as the
shell, so no stub key is left behind for the next person to be confused by.

Switch behaviour without restarting anything:

```powershell
Invoke-WebRequest http://127.0.0.1:5099/__mode -Method Post -Body 'hang'
```

What each mode should produce, measured through `POST /api/ai/event-description`:

| Mode | The stand-in does | The API answers | Took |
| --- | --- | --- | --- |
| `ok` | 200 with a candidate | `success: true` | 0.3s |
| `empty` | 200 with no candidates | `EmptyResponse` | instant |
| `blocked` | 200 with `promptFeedback.blockReason` | `ProviderError` | instant |
| `rate429` | 429 | `RateLimited` | 2.3s (one retry) |
| `error500` | 500 | `ProviderError` | 1.3s (one retry) |
| `garbage` | 200, `content-type: application/json`, body is not | `ProviderError` | instant |
| `hang` | never answers | `Timeout` | **45.0s** |
| *stub not running* | connection refused | `ProviderError` | 6.4s |

The `hang` row is the one worth re-running after any change to `AiOptions` or the resilience
pipeline. It has to come back at the **total** budget (`TotalTimeoutSeconds`, 45s) rather than
at the `HttpClient.Timeout` backstop above it, and 45.0s is what that looks like. A number
near 50s means the resilience handler is no longer the thing holding the deadline.

The numbers above were re-measured when the assist moved to `gemini-3.6-flash` and the
deadlines grew to fit it - see ADR-0502. They are the shape of the envelope, not constants:
re-run the table rather than trusting it after any change to `AiOptions`.

`NothingToProcess` is not in the table because it never reaches the provider: an event with no
comments is refused by `SummarizeFeedbacksAsync` before a request is made.

### What the screens do while that happens

Rehearsed in a real browser with the provider on `hang`, which is demo scenario 5.

**The organizer feedback panel.** The button reads `Reading the comments...` and is disabled
while the call is out; twelve seconds later it reads `Try again`, the note says *"The assistant
took too long to answer. Try again, or write it yourself."* with `role="status"`, and the
average, the distribution and all three comments are still on screen, unchanged. The summary is
an extra view, and losing it costs nothing else on the page.

**The description assistant.** Same shape: `Writing a draft...` while it waits, then the
failure note with a `Try again` beside it. The form fields keep the values they had, no
draft textarea appears, and the form still takes typing afterwards - which is the whole point,
because the organizer has to be able to write the description themselves.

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
