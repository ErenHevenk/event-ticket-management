# Testing

```bash
dotnet test          # the backend
cd frontend && npm test   # the Angular screens
```

Run those two for the current numbers - they are not written down anywhere, on purpose
(ADR-0021). xUnit and NSubstitute on one side where a stub is easier than a hand-written
fake, vitest through `ng test` on the other.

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

**The waitlist promotion (ADR-0302, removed - see ADR-0314) reused the capacity lock rather
than adding a new one.** Kept here as a record of the methodology rather than a description of
current code - the feature these two races proved is gone. Checked the same way: a
one-seat-short event, two participants waitlisted, two of its tickets cancelled at the same
instant.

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

**The promotion path enforces the personal cap, and that needed measuring rather than
reasoning about.** Not a race - a plain missing check - but the same discipline applies,
because the in-memory provider cannot tell you whether the grouped count it happily evaluates
survives translation to SQL. Run against the container end to end: a one-seat event, `p1`
holding the seat and `p2` waitlisted, the organizer then raising capacity to twelve, `p2`
registering a party of ten while their waitlist entry is still sitting there, and finally `p1`
cancelling.

```
with the cap check on the promotion       without it
  204 -> p1 active=0, p2 active=10          204 -> p1 active=0, p2 active=11
  p2's waitlist entry kept, passed over     ** eleventh ticket, past the ten-cap, silently **
```

Both columns came from the real endpoints against the real database, the second by deleting
the check and rebuilding. The setup is worth reading as the finding itself: **nothing removes
a waitlist entry when that account registers directly, and `UpdateEvent` guards only
*reducing* capacity**, so "already at the cap and still at the front of the queue" needs no
concurrency at all - just an organizer adding seats.

The grouped `heldPerWaiter` query is the reason this had to run against Postgres rather than
stopping at a green handler test: `GroupBy(...).Select(g => new { g.Key, g.Count() })` is
exactly the shape the in-memory provider evaluates in memory without ever asking whether
Npgsql can translate it. It can - confirmed by the 204 above, with a non-empty group.

**The ten-ticket personal cap (ADR-0306) is raced too, both ways it can go wrong** -
`tools/race-registration.py`, the same shape as `race-checkin.py`: real JWTs minted straight
from the dev signing key, two requests fired from a thread pool both started before either is
awaited, real rows checked in Postgres afterward rather than trusting the HTTP status alone.

```
oversell, 6 trials                        cap-exceeded, 6 trials
  201/409 -> 1 ticket in the database       201/409 -> 6 tickets held, PERSONAL_CAP_EXCEEDED
  201/409 -> 1 ticket in the database       409/201 -> 6 tickets held, PERSONAL_CAP_EXCEEDED
  201/409 -> 1 ticket in the database       201/409 -> 6 tickets held, PERSONAL_CAP_EXCEEDED
  201/409 -> 1 ticket in the database       409/201 -> 6 tickets held, PERSONAL_CAP_EXCEEDED
  409/201 -> 1 ticket in the database       409/201 -> 6 tickets held, PERSONAL_CAP_EXCEEDED
  409/201 -> 1 ticket in the database       201/409 -> 6 tickets held, PERSONAL_CAP_EXCEEDED
  ... 6 of 6 clean, none oversold           ... 6 of 6 clean, cap never exceeded
```

No "without the lock" column this time - the mechanism being raced is not new,
it is `IRowLock.OnEventAsync`, the identical lock ADR-0300 already measured with and without
(the "without it" column there is the answer for this lock too, since it is the same one).
What is new is that a *count*, not a unique index, sits behind Rule 5 now, and this is what
proves the count itself is read and compared inside the lock rather than racing it.

**Registering several people at once is raced too (#78)** - not a new mechanism (the same
`SELECT ... FOR UPDATE` capacity check above), but a new shape of caller: two *different*
participants, each registering a party of three, for a five-seat event. Together they ask for
six, so exactly one party has to fit and the other has to fail whole, not half - `tools/
race-registration.py`'s third scenario, same method as the two above.

```
party-oversell, 6 trials (three-attendee parties, five seats)
  201/409 -> 3 tickets held, loser errorCode=NOT_ENOUGH_SEATS_FOR_PARTY
  201/409 -> 3 tickets held, loser errorCode=NOT_ENOUGH_SEATS_FOR_PARTY
  409/201 -> 3 tickets held, loser errorCode=NOT_ENOUGH_SEATS_FOR_PARTY
  201/409 -> 3 tickets held, loser errorCode=NOT_ENOUGH_SEATS_FOR_PARTY
  409/201 -> 3 tickets held, loser errorCode=NOT_ENOUGH_SEATS_FOR_PARTY
  409/201 -> 3 tickets held, loser errorCode=NOT_ENOUGH_SEATS_FOR_PARTY
  ... 6 of 6 clean, no party half-succeeded
```

Never four tickets (one party's three plus a stray from the loser), never zero - the loser's
whole party rolls back together, which is what "all or none" has to mean for a party racing a
stranger's, not just a party racing itself the way the cap-exceeded column above does.

**The `Idempotency-Key` header (ADR-0313) is raced too** - `tools/race-checkout-idempotency.py`,
the same shape as the races above: real JWTs, two requests fired from a thread pool both started
before either is awaited, real rows checked in Postgres afterward. A capacity-2 event, so a
legitimate second purchase would have had room if something were not the thing stopping it -
isolating this from `IRowLock`'s own oversell protection, already proven above. Both requests
carry the identical attendee, since a retry resends the same body.

```
checkout idempotency, 5 trials (same participant, same Idempotency-Key, both started together, capacity 2)

  201/201 -> 1 ticket(s) in the database  ok - the key decided it
  201/409 -> 1 ticket(s) in the database  ok - the key decided it
  201/409 -> 1 ticket(s) in the database  ok - the key decided it
  409/201 -> 1 ticket(s) in the database  ok - the key decided it
  409/201 -> 1 ticket(s) in the database  ok - the key decided it

... 5 of 5 clean, the key decided every one of them
```

That is the with-key column as the script prints it. The column without a key followed with
`... 5 of 5 refused by the duplicate-attendee guard`, and the run exited `0`.

**Found in review, the same day #185 (a duplicate-attendee guard, independent of any key) and
this branch first met on `develop`: neither column proved what its own label said, and a plain
ticket count could not tell.** #185 refuses a resubmit that repeats the same attendee outright,
`409 DUPLICATE_ATTENDEE`, whether or not it carries a key - so the "without one" column's loser
is refused by that guard now, not by a missing key, and no longer leaves two tickets behind the
way it used to before #185 existed. That is not a regression in either PR; it means this column
no longer demonstrates a double-booking a key would have to prevent, only that a plain retry is
refused (the with-key column is what shows what changes once a caller sends one).

More seriously, the *same* guard can decide the "with the key" column's loser too, and a ticket
count of 1 cannot tell that apart from the key itself deciding it: both leave exactly one active
ticket behind. Caught in review (`IdempotencyBehavior`'s registration commented out in
`DependencyInjection.cs`, rebuilt, API restarted, reverted after): the unmutated script's own
verdict came back unchanged, `5 of 5 clean, never bought twice`, exit `0`. With the mechanism
this column exists to prove entirely absent, the harness could not tell.

Fixed by classifying each trial on the loser's actual `errorCode` rather than the ticket count
alone (`classify_with_key_trial()`): only `IDEMPOTENCY_KEY_IN_FLIGHT`, or both requests coming
back `201` replaying the same ticket, count as the key deciding the trial - and the database
must still hold exactly one ticket.

**Found in the next review: excluding the `DUPLICATE_ATTENDEE` losers from the count let a claim
that only worked some of the time pass.** With the key, a loser cannot reach that guard while
the mechanism works: the claim is committed before the handler runs, and losing the claim race
is answered `IDEMPOTENCY_KEY_IN_FLIGHT`. With the claim's unique index dropped on a throwaway
database, the harness printed `2 of 2 clean, the key decided every one of them (3 of 5 decided by
#185's duplicate-attendee guard instead, not counted)` and exited `0`. Such a loser now counts
against the key. Run against a throwaway database, restarting the API before each run for the
rate limit:

| run | with the key | exit |
| --- | --- | --- |
| as committed | `5 of 5 clean, the key decided every one of them` | `0` |
| `IdempotencyBehavior` registration commented out in `Application/DependencyInjection.cs` | `0 of 5 clean (5 of 5 refused by #185's duplicate-attendee guard, not the key)` | `2` |
| code as committed, `ix_idempotency_keys_user_id_request_name_key` dropped | `3 of 5 clean (2 of 5 refused by #185's duplicate-attendee guard, not the key)` | `2` |
| that index recreated as the migration defines it | `5 of 5 clean, the key decided every one of them` | `0` |

The third run is the one to repeat after touching the claim: removing the whole mechanism is
the easy case, and a partly working one is what the old count missed.

**Found in review: this script and `Checkout`'s rate limit (ADR-0312) collide, and the script
used to read the collision as the wrong finding.** Each column used to run 6 trials of two
concurrent requests against one shared participant - 24 requests in well under a minute, against
a ceiling of ten. Once #215 landed, the later trials in a run came back `429/429`, zero tickets
either way, and the old logic read that zero straight off the ticket count: the "with the key"
column printed it as `** unexpected, bought twice **` (an active-ticket count of zero is not
one, which is all that branch checked), and the "without one" column printed it as
`only one ticket` (zero is not two, either) - both wrong, and both indistinguishable in the
output from a real finding.

Two changes: each column is now 5 trials (10 requests, exactly the ceiling) against its **own**
participant, so the two columns no longer draw from one shared budget; and a trial where either
request comes back `429` is printed as its own outcome, `rate limited, not counted`, before the
old ticket-count branches ever run. Proven by forcing the exact collision the fix targets -
running the whole script twice back to back, inside one minute, so the second run's requests
land on a window the first run already spent:

```
second run, seconds after the first - every trial in both columns
  429/429 -> rate limited, not counted   (x5, "with the key" column)
  429/429 -> rate limited, not counted   (x5, "without one" column)

... 0 of 0 clean (5 of 5 rate limited, not counted)
... 0 of 0 bought twice - the gap ADR-0313's header exists to close (5 of 5 rate limited, not counted)
```

The exit code for that second run is `2`, not `0` - "nothing here was actually verified" rather
than a silent pass. Wait a minute between back-to-back runs, the same as any other script
sharing these participants (`tools/rehearse.ps1`).

A response replayed after completion was checked by hand, sequentially rather than
concurrently, since a clean pass/fail table does not distinguish "replayed" from "ran twice and
got lucky": the same key resubmitted with the exact same order returns the identical ticket id
and `purchaseId` as the first attempt, with no second row in `tickets` - confirmed against a
running instance, not only asserted in `IdempotencyBehaviorTests.cs`'s in-memory version of the
same check. A key reused with a *different* order between the two calls answers
`IDEMPOTENCY_KEY_REUSED` and leaves the original claim untouched, checked the same way.

**A replay reflects the ticket's current state, not a snapshot of its first answer** - the
reason the row stores ticket ids and re-reads them live rather than storing the response
(ADR-0313). Checked against a running instance: checkout with a key, cancel the ticket that
came back, then resend the exact same request under the exact same key.

```
checkout          -> 201, ticket status "Active"
cancel that ticket -> 204
replay (same key)  -> 201, same ticket id, status "Cancelled"
```

The stored row itself was inspected too: `ticket_ids` holds `["<the one ticket id>"]` and
nothing else - no attendee name, no QR image, confirming the redesign actually stopped storing
them rather than only saying so.

## Rate limits are checked by hand, against a running server

`Microsoft.AspNetCore.RateLimiting`'s fixed window keeps its counters in memory, keyed by
wall-clock time - there is no fake clock wired through it, and a test that waits out a real
window is either slow or flaky depending on how the wait is written. This repository has never
had an automated test for one: `RateLimiterPolicies.ForgotPassword` (ADR-0103) has none either.
ADR-0312's six new policies keep that same discipline rather than inventing a new one, and are
checked by hand instead, against a running instance.

**A window trips at the right count and the right endpoint.** `AuthLogin` (10 requests / 5
minutes, partitioned per IP): 10 requests against `POST /api/auth/login` with a wrong password
each answered `401`, the 11th and 12th `429`. `AuthRegister` (5 / 15 minutes, per IP): the same
shape, 5 `400`s (an intentionally-too-short password so nothing is actually created), then `429`
from the 6th.

```
AuthLogin, 12 requests                    AuthRegister, 7 requests
  1-10  -> 401                              1-5 -> 400
  11-12 -> 429                              6-7 -> 429
```

**The authenticated policies partition per caller, not per IP - checked with two real
accounts from the same connection.** Two JWTs minted for `participant1@eventticket.local` and
`participant2@eventticket.local` (see `tools/race-checkin.py` for the same minting pattern),
both requests sent from `localhost`. Ten `POST /api/checkout` calls as participant2 (an empty
`lines` array, so each answers `400` rather than actually buying anything) trip the `Checkout`
policy's 429 on the 11th; participant1's very next `checkout` call from the same machine still
answers `400`, not `429`, and participant2's next call is still `429`. If the partition key had
silently fallen back to the IP, participant1 would have inherited participant2's exhausted
window - it does not, which is what `PartitionByCaller` reading the JWT `sub` claim is for.

```
participant2, 11 requests           after exhausting participant2
  1-10 -> 400                         participant1 checkout -> 400 (untouched)
  11   -> 429                         participant2 checkout -> 429 (still exhausted)
```

**When you touch a policy's window or limit, re-run its curl loop and paste the before/after
into the pull request**, the same expectation the race scripts carry for a lock. A number
changed in `Program.cs` with nothing watched against a real 429 is a guess about what the
policy now does, not a measurement of it.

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
- The ownership check in `GetEventAttendeesExportQueryHandler` replaced with `if (false)`.
  `Refuses_an_organizer_who_does_not_run_this_event` went red, and only that one.
- The `id`-changed guard in `TicketDetailPage` removed, so a response always applies
  regardless of which id it was requested for. `does not let a stale response overwrite the
  ticket after the id changes` went red.
- The uniqueness check in `GenerateUniqueTicketNumberAsync` replaced with a constant `false`,
  so every draw is accepted without asking the database. Both tests that depend on a
  collision actually happening went red: `Draws_again_when_the_ticket_number_is_already_taken`
  (it kept the colliding number instead of retrying) and
  `Gives_up_after_exhausting_its_attempts_at_a_unique_ticket_number` (nothing ever collided,
  so it never gave up).
- The same function's new `.Local` check (ADR-0306 - catches a sibling ticket staged earlier
  in the same multi-attendee batch, not yet saved) deleted, leaving only the database check.
  `Two_attendees_in_the_same_party_never_draw_the_same_ticket_number` went red - with a
  generator forced to return the same candidate twice, both attendees drew it, since neither
  was in the database yet for the other to see.
- `TicketRules.IsWithinPersonalCap` replaced with a constant `true`. Exactly the two tests
  that depend on the ten-ticket cap actually refusing went red -
  `Refuses_a_registration_that_would_pass_the_ten_ticket_personal_cap` and
  `Registering_a_party_that_would_exceed_the_personal_cap_issues_no_tickets_at_all` - and
  nothing else, confirming the cap is what those two are testing and not some other guard
  underneath it.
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
- The ownership check in `GetOrganizerReportQueryHandler` disabled, so an organizer always saw
  every event in the system instead of only their own.
  `Only_shows_the_callers_own_events_to_an_organizer` went red, and only that one.
- The `Status != EventStatus.Draft` filter that keeps a Draft out of the occupancy average
  replaced with `if (true)`, so every event counts toward it regardless of status.
  `Excludes_a_draft_event_from_the_occupancy_average_but_still_lists_it` went red - the average
  moved from the Published event's own 20% to 10%, the mean of that and the Draft's 0%.
- The weighted occupancy sum in `GetOrganizerReportQueryHandler` reverted to the original
  `Average()` of each row's own percentage (the bug #56 reported). `Weights_the_overall_
  occupancy_by_seat_count_not_by_event` went red - a 500-seat event and a 10-seat event
  produced 30.0 (the mean of the two rows) instead of 49.2 (251 admissions over 510 seats).
- The totals' `AverageRating` reverted from `null` to `0d` when nobody has rated anything
  (the other half of #56). `Leaves_the_overall_rating_null_when_none_of_the_organizers_events_
  have_feedback` went red.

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
- `TicketDetailPage.venueLocation`'s "already ends with the city" guard removed, so it always
  appends the city. `does not repeat the city when the address already ends with it` went red -
  the exact "Istanbul, Istanbul" bug #65's own review caught, reproduced on purpose.
- The `ticket.set(null)` reset removed from `TicketDetailPage`'s effect, on the redesigned,
  non-blocking `TicketIntro`. Every other test stayed green - a changed scene *class* on the
  next ticket does not need a remount, since Angular updates that binding on the existing
  instance regardless. `plays again for the next ticket rather than carrying the first one's
  over` is the one that isolates it, because it asserts the DOM element itself is a fresh node,
  not just that its class eventually says the right thing - a stale node means the CSS
  animation would not actually replay, which a class-name check alone cannot see.
- `TicketIntro`'s right-hand burst removed, so both sides fired from the left. `fires particles
  from both sides, not just one` went red, and only it.
- `TicketIntro`'s big per-scene icon renamed off `ticket-intro__icon` (the class the redesign's
  human figures were replaced with - see ADR-0305's update log). `renders one large category
  icon for every scene, and no human figure` went red for every category in its loop, and only
  it - 274 of 275 stayed green.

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
  went red. The same mutation on the revenue handler turns
  `A_cancelled_ticket_is_not_sold_and_is_not_revenue` red.

Approval gate, organizer half (Intern 2), same ritual:

- `(Draft, Published)` put back into `EventRules.CanTransitionTo`, which is the whole of
  ADR-0016 undone in one line. `The_lifecycle_refuses_these(Draft, Published)` went red.
- `PendingApproval` added to `HoldsTheVenue`'s exclusion **and** to the SQL copy of the same
  rule in `VenueAvailability.FindConflictAsync`, so a submitted event stops holding its room.
  `The_first_draft_to_be_submitted_takes_the_room_and_the_second_is_refused` went red.
- `IsVisibleToParticipants` put back to `is not Draft`, so a submitted event is on the public
  list again — ADR-0016 undone from the reading side instead of the writing side.
  `A_draft_a_submission_and_a_cancelled_event_are_hidden_from_participants(PendingApproval)` and the pinning
  test both went red.
- **Only the SQL copy** put back, leaving the rule itself correct. This is the drift case, and
  the reason the pinning test was written: `The_public_list_shows_exactly_what_the_visibility_rule_allows`
  went red on its own, while `The_public_list_never_contains_a_draft` stayed green — which is
  exactly how the bug would have shipped, and did, until @BuraksBlue caught it in review.

The second is the one worth doing before touching that area again: the rule is written as a
negative, so `PendingApproval` holding the venue is what the existing code already did when
the value was added, and nothing in the diff said so. The mutation is what turns that from an
assumption into something a test will notice. Note that it has to be applied in **both**
places - the rule and its SQL copy - or half of it is silently a no-op, which is the drift
that method's own comment warns about.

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
| `ok` | 200 with a candidate | `success: true` | 0.2s |
| `empty` | 200 with no candidates | `EmptyResponse` | 0.1s |
| `blocked` | 200 with `promptFeedback.blockReason` | `ProviderError` | instant |
| `rate429` | 429 | `RateLimited` | 1.1s (one retry) |
| `error500` | 500 | `ProviderError` | 0.3s (one retry) |
| `garbage` | 200, `content-type: application/json`, body is not | `ProviderError` | instant |
| `hang` | never answers | `Timeout` | **75.0s** |
| *stub not running* | connection refused | `ProviderError` | 4.9s |

The `hang` row is the one worth re-running after any change to `AiOptions` or the resilience
pipeline. It has to come back at the **total** budget (`TotalTimeoutSeconds`, 75s) rather than
at the `HttpClient.Timeout` backstop above it, and 75.0s is what that looks like. A number
near 80s means the resilience handler is no longer the thing holding the deadline.

The numbers above were re-measured on 2026-09-04 when the deadlines grew again to fit the
provider's real latency - see ADR-0504, and ADR-0502 for the move to `gemini-3.6-flash`. They
are the shape of the envelope, not constants: re-run the table rather than trusting it after
any change to `AiOptions`.

**This table is the stub, and the stub answers instantly.** That is what makes it a good test
of the failure *paths* and a bad guide to the real provider's latency, so do not read the
`error500` row as "a provider error costs 0.3s". Against the live provider a 5xx can arrive
after thirty seconds, the retry then runs into the total budget, and the reported reason is
`Timeout` with the `503` only in the log. **A reported `Timeout` is not evidence that the
provider was slow** - read the `Execution attempt` log lines above it before tuning anything.

`NothingToProcess` is not in the table because it never reaches the provider: an event with no
comments is refused by `SummarizeFeedbacksAsync` before a request is made.

### What the screens do while that happens

Rehearsed in a real browser with the provider on `hang`, which is demo scenario 5.

**The organizer feedback panel.** The button reads `Reading the comments...` and is disabled
while the call is out; when the total budget runs out - `TotalTimeoutSeconds`, so 75s on `hang`,
and not the twelve this paragraph claimed through two envelope changes - it reads `Try again`,
the note says *"The assistant took too long to answer. Try again, or write it yourself."* with
`role="status"`, and the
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
- **The rendered pixels.** jsdom has no layout engine and does not evaluate media queries, so
  "this screen is centred" and "reduced motion stops the animation" are not assertions that can
  be written here at all - the first passes against the broken version and the second cannot be
  expressed. The screen tests assert structure and requests. Anything about layout, contrast or
  motion is checked by driving a real browser over CDP from a scratchpad harness outside the
  repository, and the pull request says which check was run rather than pointing at a test that
  could not have failed.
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
| A section somebody else's page hosts | `features/feedback/event-feedback-section/*.spec.ts` | it renders for four roles and for nobody at all, and "who may see this" reads identically in English whichever answer it gives |

Assert against the rendered DOM rather than against component internals. A signal holding
the right value is not the same claim as a participant being able to see it, and the bug
below sat entirely in the gap between those two.

### `TranslationService.setLanguage` has to be awaited

Since ADR-0023, a non-English language is a lazy chunk: `setLanguage` returns the load's
promise, and `t()` answers in English until it resolves. A test that switches language and
then asserts a translation in the same tick - the pattern every "leaves no English label
behind" test used before ADR-0023 - now reads English regardless of which language was asked
for, because the chunk has not arrived yet.

```ts
await TestBed.inject(TranslationService).setLanguage('tr');
fixture.detectChanges();
```

English itself never lazy-loads, so a cleanup call back to `'en'` (the common `afterEach`) and
anything that only reads `i18n.language()` rather than `t()` (`LocalisedDatePipe`, for
instance) need no `await` - only a test that calls `t()` (or renders a template that does)
right after switching to a non-English language does.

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

### Mutations tried on the language tests

A translation test is the easy kind to write green and leave useless: assert that a Turkish
string is present and it passes whether or not the English one is still there beside it. All
three of these were run for real.

- One heading in `organizer-feedback-panel.html` put back to a literal `Comments`. `reads in
  the chosen language` went red on `expected '...' not to contain 'Comments'` - the negative
  half of the assertion is what caught it, and without it the test would have stayed green.
- `AI_FAILURE_MESSAGES.RateLimited` put back to its English sentence. `translates an assist
  failure` went red. That test switches language *after* the failure has already been decided,
  which is the case a message resolved at failure time cannot pass.
- The 409 branch of `describeSubmitError` changed from `error.error?.detail ?? key` to the bare
  key, dropping the reason the API worded itself. Two tests went red, including the pre-existing
  `shows what the API said when it refuses a second review`.

Each was reverted and the suite went green again.

Reverting the first one exposed a trap worth naming: `git checkout -- <file>` on work that has
not been committed yet does not undo the mutation, it throws the whole file away. Commit first,
or restore from a copy.

### The six dictionaries are checked against each other

ADR-0023 split `translations.ts` into one file per language and keeps them in step **by hand**.
`dictionaries-agree.spec.ts` is the net under that: for each of the five non-English languages
it reports, **by name**, any key English has and it does not, any key it has and English does
not, and any value that is blank.

The reason it exists is that the failure it catches is invisible. `t()` falls back to English
and then to the key itself, so a language that has quietly lost a string renders an English
sentence on a translated page, or a raw `some.key.name`, and **nothing goes red**. Deleting one
Turkish key during the review of #183 left the suite at **688 of 688 passing**.

It deliberately does **not** check that a translation differs from English. `CVV`, `Email` and
proper nouns legitimately coincide, so a global rule there would cry wolf; a feature that wants
that guarantee writes it for its own keys, as the event form does for its photograph fields.

**Mutations tried**, each reverted afterwards, and each killing exactly one of the sixteen
assertions while the other four languages stayed green:

- `'cart.total'` deleted from `translations.tr.ts` — the same deletion that left 688/688 green
  before this file existed. Now: `tr is missing 1 key(s): expected [ 'cart.total' ] to deeply
  equal []`.
- `'cart.totalX'` added to `translations.de.ts` only — `de has 1 key(s) English does not:
  expected [ 'cart.totalX' ]`. This is the shape a typo in one file takes.
- `'cart.total'` set to `''` in `translations.fr.ts` — `fr has 1 blank value(s)`. A blank is
  worse than a missing key: `t()` finds it and the screen renders nothing at all.

### Mutations tried on the reviews section

`EventFeedbackSection` is a public read on a page anybody can open, so three of its assertions
are of the "this does **not** happen" kind. Each was broken deliberately and each run names the
control that stayed green - a mutation that kills a test while its neighbour survives is proof
rather than a reading.

- The guard that keeps the ticket check off a page nobody is signed in to replaced with
  `if (false)`. Three tests went red - the signed-out one, the not-yet-finished one and the
  organizer one - and so did `event-detail.spec.ts` and `app.routes.spec.ts`, on
  `Expected no open requests: GET /api/tickets/mine`. The control, `offers the way in to a
  participant who was there`, stayed green.
- `tickets.some((ticket) => ticket.eventId === eventId)` replaced with `tickets.length > 0`,
  which is the version that offers the form to anybody holding a ticket for anything at all.
  `does not offer it to a participant who holds no ticket for this event` went red on its own -
  the control beside it, with a ticket for the right event, passed.
- `{{ review.comment }}` replaced with `[innerHTML]="review.comment"`. `renders a comment as
  text, never as markup` went red. A comment is 2000 characters somebody else typed and it goes
  on a public page; interpolation is the whole guarantee, and it is one character from not
  being there.

Each was reverted and the suite went green again.

## A vocabulary shared by two sides needs a guard on each

`AttendeeDistributionAggregator`'s nationality list and the frontend's `dashboard.slice.*`
labels are the same vocabulary written twice, and ADR-0019 binds both of them to a third thing:
`languages.ts`. Nothing connected the three, and it had already come apart - French shipped as
the sixth language while the vocabulary still held five, so every French participant would have
charted as `Other`.

Neither side can be guarded from the other, so both are guarded separately and the specs point
at each other:

- **Backend**: `The_vocabulary_is_the_six_languages_in_order_plus_Other` asserts the whole list
  *and its order*, not membership. Removing France from `NationalityOrder` turns it and one
  other test red; moving France one position turns **only** this one red, which is the check
  that earns the order half its place - a membership assertion passes a wrongly-ordered list.
- **Frontend**: `distribution-slice-labels.spec.ts` derives the nationalities from `Language`
  through a `Record<Language, string>`. Deleting the Turkish `France` label fails it with
  `tr is missing: France`. Deleting the `fr` entry from the map does not fail the test - it
  **fails the build**, `TS2741: Property 'fr' is missing`, which was checked with
  `npx tsc --noEmit -p tsconfig.spec.json` rather than assumed.

The frontend key is built by an expression (`'dashboard.slice.' + slice.key`), so no check that
reads templates for literal keys can see it and the pie renders happily with the key as a legend
entry - the same failure `event-status-labels.spec.ts` was written for, which is why it has the
same shape.

## Mutations tried on the cart

Three of the cart's assertions would sit green forever if the code stopped meaning them, so each
was broken on purpose and reverted.

- **The refusal turned into a clamp** — `existing.Quantity = Math.Min(combined, Max)` in place of
  the `ConflictException`. `Going_over_the_line_maximum_is_refused_and_changes_nothing` went red.
  This is the one worth having: clamping *looks* like defensive coding, would pass a naive
  "quantity never exceeds ten" test, and quietly hands somebody a different order from the one
  they asked for.
- **The ownership filter dropped** — `Where(item => item.UserId == userId)` weakened to
  `!= Guid.Empty`. `A_cart_holds_only_its_own_owner_s_lines` went red, and it is the only test in
  the file that would catch a handler starting to trust a user id off the wire.
- **A registration check added to the edit path**, which is what "tidying up an oversight" would
  look like. `A_line_can_still_be_edited_after_its_registration_window_closes` went red, which is
  why it is written: leaving a stale line editable is a decision (ADR-0505), not a gap.

Each was reverted and the suite went green again. **Commit before starting a round of these** -
`git checkout -- <file>` on work that is not committed yet does not undo the mutation, it throws
the whole file away.

## Constraints watched rejecting a row - `cart_items`

Against the container, as this document asks:

```
ERROR:  new row for relation "cart_items" violates check constraint "ck_cart_items_quantity_range"
DETAIL:  Failing row contains (..., 0, ...)

ERROR:  new row for relation "cart_items" violates check constraint "ck_cart_items_quantity_range"
DETAIL:  Failing row contains (..., 11, ...)

ERROR:  duplicate key value violates unique constraint "ux_cart_items_user_event"
DETAIL:  Key (user_id, event_id)=(...) already exists.
```

## The in-memory provider could not have checked the cart's projection

`CartReader` projects through two levels of navigation - `item.Event!.Category!.Name` and
`item.Event.Venue!.City`. The in-memory provider evaluates that in memory and would pass whether
or not Npgsql could translate it, which is precisely the trap described further up this page.

So every cart endpoint was driven against the running container, and the responses came back with
`categoryName` and `venueCity` filled in - which is the evidence the joins were really written
rather than merely accepted. The refusals were checked there too rather than only in the suite:
`409` over the line maximum, carrying the message that names what the line already holds; `400`
on a quantity of zero; `404` on removing a line that is not there.

## Event reminders, watched against a running API

The reminder scheduler (ADR-0213) is the first code here that runs without a request, so none
of it is reached by opening a screen. The handler tests pin who is due and what they are told;
four things were left that the in-memory provider cannot say, and each was watched instead.

**How to see it yourself.** Start the API with a short interval, create and approve an event
that starts within 24 hours, and register for it. Every look is logged, and the email lands in
`Email:OutputDirectory` beside the ticket email:

```bash
EventReminders__PollInterval=00:00:10 dotnet run --project src/EventTicket.API
```

It was run on a throwaway database (`createdb eventticket_reminders`, the connection string
passed as `ConnectionStrings__Default`, port 5091), so a developer's own database was never
migrated by a branch that might not merge. Startup migrated it from empty, `AddEventReminders`
included.

**1. The query runs on PostgreSQL, and the feature does what the tests say.** An event three
hours out, approved; one account registering a party of two; then a late buyer; then the
organizer moving the start by an hour. What the scheduler wrote, in order:

```
participant1@eventticket.local | Reminder: Reminder Rehearsal Night starts Mon 14 Sep, 17:09
   (25 seconds, two more looks: nothing)
participant2@eventticket.local | Reminder: Reminder Rehearsal Night starts Mon 14 Sep, 17:09
   (start moved from 14:09 to 15:09 UTC)
participant1@eventticket.local | Reminder: Reminder Rehearsal Night starts Mon 14 Sep, 18:09
participant2@eventticket.local | Reminder: Reminder Rehearsal Night starts Mon 14 Sep, 18:09
```

One email for the party of two, listing both tickets. `event_reminders` held one row per
account per start date. Reading the `.eml` files is also what found the two defects the suite
could not see - the province named twice and a sentence broken by hand-wrapping - both fixed and
now pinned in `EventReminderEmailTests`.

**2. A restart sends nothing again.** Stopped and started with four reminders already written:
four before, four after the startup look and two more.

**3. The unique index refuses a duplicate:**

```
ERROR:  duplicate key value violates unique constraint "ux_event_reminders_event_user_start"
DETAIL:  Key (event_id, user_id, event_start_date)=(..., ..., 2026-09-14 14:09:00+00) already exists.
```

**4. The handler recognises that refusal and sends nothing.** `UniqueConstraintViolation` reads
`SqlState` by reflection, so nothing in the suite exercises it. With the handler's own
"already sent" check switched off - local only, reverted - three looks each tried to claim both
reminders again: every insert was refused, logged as *already claimed elsewhere*, and skipped.
No email, no new row, and no *checking failed* error. EF Core still logs the refused insert at
`fail:` first; that is its own logging, and a single instance never goes down this path.

The migration's `Down` was run as well, back to `DropWaitlistEntries`: the table was gone, and
migrating forward again brought it back with all three indexes.

### Mutations tried on the reminders

Each run against the reminder tests (36 of them at the time - the two email-layout tests came
after the live run), then reverted:

| Mutation | Caught by |
| --- | --- |
| A cancelled ticket is reminded and listed too | `A_cancelled_ticket_is_neither_reminded_nor_listed` |
| The "already sent" check is gone | `A_second_look_sends_nothing_again`, the late-buyer test, the failed-send test |
| The start date is left out of the key | `A_rescheduled_event_is_reminded_again_about_its_new_start` |
| A failed send escapes the handler | `A_failed_send_is_logged_does_not_stop_the_others_and_is_not_retried` |
| One email per ticket instead of per account | ten tests, `One_email_per_account_listing_every_ticket_it_holds` among them |
| The window closes one tick early (`<` for `<=`) | `Exactly_a_lead_time_away_is_already_due` |
| The worker lets a failing look escape | `A_look_that_fails_is_logged_rather_than_taking_the_host_down` |
| UTC printed instead of Türkiye time | both Türkiye-time tests |

One order is deliberately not pinned by the suite: claiming *before* sending. Swapped, a send
that fails is still caught and the row is still written, so every in-memory test stays green -
the difference only shows when the process dies between the two steps, which is argued in
ADR-0213 rather than simulated.
