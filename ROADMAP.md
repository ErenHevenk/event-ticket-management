# Roadmap

Four weeks, five people. `docs/TEAM_SYNC.md` has the process; this is the plan.

Every requirement in the brief is now represented here — the functional scope on the task
board, the user stories in their own section, and the demo as a script rather than a hope.
If something is in the brief and not on this page, that is a bug in this page.

## Week plan

| Week | Goal |
| --- | --- |
| 1 | Analysis, user stories, data model, project skeleton, authentication, the Angular shell, shared standards |
| 2 | Events, venues, categories, tickets, capacity rules, QR generation. The first end-to-end flow works |
| 3 | Check-in, the SignalR dashboard, feedback and rating, the assist integration |
| 4 | Tests, error scenarios, UI polish, bug fixing, documentation, the final demo |

## Where we are

The founding commit is in. It gives everyone something that builds, runs, migrates, seeds
and answers on Swagger, so nobody starts from an empty folder.

**Done**

- Solution, four projects, dependency direction, central package management.
- Domain entities and enums for every module; EF Core configuration, indexes and
  constraints; the initial migration; the seeder.
- MediatR pipeline, FluentValidation behavior, global exception handler.
- JWT **validation**, `ICurrentUser`, role names, CORS, Swagger with a bearer button.
- SignalR hub and notifier plumbing.
- Docker Compose, `tools/setup.ps1` and `tools/setup.sh`, `tools/dev-token.ps1`.
- Angular 22 application, auth service and interceptor, role guard, SignalR client.
- Feedback and rating end to end on the API, and both assist endpoints.
- Authentication end to end: register, login, refresh rotation, logout, profile
  read/update, the Angular screens, and `IJwtTokenService` issuing tokens with the claim
  names `ICurrentUser` was already reading. `tools/dev-token.ps1` is gone (ADR-0014).
- Ticket registration, cancellation and the capacity lock end to end on the API.
- Venue and category management end to end on the API.
- Event screens, the ticket screens and the register button on the event detail page.
- Check-in, the live dashboard, and the feedback screens.
- Both suites green, every negative suite mutation-checked. Run `dotnet test` and
  `cd frontend && npm test` for the current sizes (ADR-0021).

## Task board

Every item is one branch and one pull request. Tick them as they merge.

### Intern 1 - Authentication, users, authorization

- [x] Register and login endpoints, password verification
- [x] Access token issuing with the claim names in `JwtClaimNames`
- [x] Refresh token rotation and revocation
- [x] Profile endpoint (`GET`/`PUT /api/auth/me`)
- [x] **Angular profile screen** - the brief asks for one (§3.1); only the endpoint was on this board
- [x] **`AuditLog` has a writer.** `IAuditTrail` + `AuditLoggingBehavior` - see ADR-0102 for the
      shape and why it is opt-in rather than automatic. Wired up for this module's two
      operations that change a `User` row: registration and a profile update. The mechanism is
      pipeline-wide the moment it is registered - any handler gets a trail the instant it calls
      `Record`, no further wiring - so extending it to another module's critical operations is
      one line in that handler, not a rebuild of this one. See the shared board below
- [x] Angular sign-in and sign-up screens, and the sign-out path
- [x] **Remove `tools/dev-token.ps1`** in the pull request that lands login (ADR-0014)
- [x] **Signing out leaves you on the page you were on.** Fixed — `App.signOut()` now
      navigates to `/` after clearing the session, which self-selects sign-in vs. the event
      list based on auth state either way
- [x] **Signing in lands on `/profile`.** Fixed — `sign-in-page.ts` now defaults `returnUrl`
      to `'/'` instead. An explicit `returnUrl` still wins
- [x] **Forgot password.** A request form on the sign-in screen, a single-use expiring token,
      a reset screen. The response is identical whether or not the address exists, so it is
      not an account-enumeration oracle, and the request endpoint carries a rate limit.
      Delivery goes through `IEmailSender` (ADR-0017): an interface in Application, and an
      Infrastructure implementation that writes each message to disk as a `.eml` rather than
      sending it. See ADR-0103 for the token design
- [x] **The auth screens speak Turkish.** Swept — sign-in, sign-up and access-denied are
      English by default; a language switcher covers five languages for the screens this
      module owns (#48, #61)

- [x] **Attendee details: the profile and the gate (#76).** Date of birth, gender and
      nationality picked from fixed lists (the same vocabulary the dashboard charts by, see
      ADR-0104), ID number masked in responses; nobody registers for anything — themselves or
      a friend — until the profile is complete

### Intern 2 - Events, venues, categories

- [x] Event create, update, save as draft, publish
- [x] Event status transitions and the venue capacity rule
- [x] Venue management, and the guard against shrinking a venue below an event it holds
- [x] The venue double-booking check
- [x] Category management
- [x] **Angular venue and category management screens.** Not previously on this board, which
      is how it went unnoticed: both APIs have had full CRUD since the founding commit and
      neither had a screen, so the only way to add a venue was Swagger with a bearer token -
      and the reason every venue in the database was in one city
- [x] Event list with search, filter and pagination
- [x] Angular event form and event list screens
- [x] Drop `<app-ai-description-assistant>` into the event form and delete
      `features/ai/event-description-draft-page.ts`, the stand-in host it currently lives on
- [x] **The approval gate, organizer half.** Nothing reaches the public without an admin
      saying so — the lead's decision, ADR-0016. Add `PendingApproval` to `EventStatus`
      (append it; enums are stored as strings per ADR-0006, so the number is free), teach
      `EventRules.CanTransitionTo` the new edges, add *submit for approval*
      (`Draft -> PendingApproval`), and **refuse publishing an event that was never
      approved**. A rejected event returns to `Draft` carrying its reason so the organizer
      can fix it and resubmit. The organizer screens show which state an event is in and
      what the organizer can do next. `docs/API_CONTRACTS.md`, `docs/DATA_MODEL.md` and
      `docs/BUSINESS_RULES.md` in the same commits, plus your own ADR for the mechanics.
      **Intern 4 builds the admin half on the statuses and endpoints you define, so agree
      the shape with them before either of you starts**

- [x] **Attendee details: the organizer picks what to collect (#77).** A field set on the event,
      stored as `event_required_fields`. **On the critical path** — #78 and #79 both build
      against its contract entry, so that lands before the form does. Landed in #94

### Intern 3 - Tickets and capacity

- [x] Register for an event and issue a ticket
- [x] Ticket number and QR token generation
- [x] Capacity check inside a transaction
- [x] Cancel a ticket and return the seat
- [x] My tickets screen with the QR image
- [x] **The role badge in the header is unreadable in dark mode.** `app.scss` sets
      `.app-header__role { background: #eef0f4 }` and `.app-header__name { color: #5b6270 }`
      as raw hex, so both keep their light-theme values while the text around them flips.
      The tokens already exist — `--colour-neutral-surface`, `--colour-text`,
      `--colour-text-muted` — and are defined for both themes. This is the same bug as #27
      on the star rating, one file over
- [x] **The dark-mode sun looks like a blob.** The toggle renders `&#9728;`, U+2600 BLACK SUN
      WITH RAYS, which most system fonts draw as a filled disc with barely visible rays.
      U+263C (WHITE SUN WITH RAYS) reads far better, and a small inline SVG reads better
      still and stops depending on which font the machine has
- [x] **Light mode does not separate the shell from the page.** `--colour-surface` is
      `#ffffff` against a `#f6f7f9` background with a `#e2e5ea` border — about as close as
      three colours can be while still being different, so the header and the page melt into
      each other and the eye has to hunt for the edge. Dark mode does not have this problem.
      Give the header a real edge in light mode
- [x] **A contrast pass over both themes**, once those three are in. Two of these were the
      same mistake made twice, so it is worth a rule as well as a fix: colours come from the
      tokens, never from a hex literal in a component stylesheet. Worth a line in
      `docs/TEAM_SYNC.md` next to the other conventions

- [x] **Attendee details: on the ticket, friends, and My tickets (#78).** Details snapshotted
      per ticket rather than read from the profile; several tickets per person per event, capped
      at ten; **Rule 5 and `ux_tickets_event_user_active` are replaced, not merely dropped**;
      My tickets groups by event and drills in. Data-model half: the six snapshot columns, the
      ten-ticket cap counted inside the capacity lock, atomic all-or-none multi-attendee
      registration, ID-number masking at the DTO boundary, and `TicketAttendeeDistributionSource`
      for #79's charts (ADR-0306). Frontend half: `RegisterButton` opens one card per attendee,
      gated on the event's own `requiredAttendeeFields`; My tickets groups by event and opens to
      show each ticket. All three races `docs/TESTING.md` asks for - oversell, the personal cap,
      and two parties racing each other for scarce seats - verified against the real API and
      Postgres, `tools/race-registration.py`. The first attendee card's "I'm registering for
      myself" checkbox fills from `GET /api/auth/me` (#76's profile fields). The national ID is
      never copied - the profile only returns a mask - so that field is still typed when the
      event asks for it. Unchecked, every field is entered by hand (yourself or a friend).
- [x] **`Ticket.PricePaid` and `Ticket.PurchaseId` (#108, first slice, ADR-0307).** The columns
      ADR-0020 §1/§9 already specified, landed ahead of checkout (#113, not yet merged):
      `numeric(10,2)` snapshot, `NOT NULL DEFAULT 0`, checked non-negative; nullable purchase
      reference, indexed, deliberately no `Order` table. The free-issuing path,
      `RegisterForEventCommandHandler`, refuses a priced event (`EVENT_NOT_FREE`, 409).
      `TicketRevenueSource` replaces `EmptyTicketRevenueSource` (Intern 4's own #109
      seam), reading the column the same handlers now populate. Checkout itself, and therefore
      the first nonzero `PricePaid` this reader will ever sum, is still ahead - blocked on #113
      and the failure-shape design still waiting on review. At the time this was written there
      was a second free-issuing path, the waitlist promotion, gated at `JoinWaitlistCommandHandler`
      the same way - removed since, along with the rest of the waitlist (#234, ADR-0314)

### Intern 4 - Check-in and the live dashboard

- [x] Validate a QR token and admit the holder
- [x] Reject invalid, cancelled and already-used tickets
- [x] Block a double check-in at the transaction level
- [x] Dashboard counters endpoint
- [x] Define the `DashboardUpdated` and `CheckInRecorded` payloads and fill in `docs/SIGNALR_CONTRACTS.md`
- [x] Angular check-in screen and the live organizer dashboard
- [x] **Attendee distribution charts on the live dashboard** (#79). One paging area
      between the counters and Recent check-ins; a chart exists only when that event
      asked for the metric. Counts come from a documented endpoint; live updates wait
      on Intern 3 broadcasting registration. Until ticket snapshots exist, collected
      metrics still appear as empty pies rather than being omitted; an event that
      asked for none of the three still returns no chart area at all
- [x] **Selling tickets: revenue on the live dashboard and the organizer reports (#109).**
      Tickets sold and gross taken beside the door counters; the same per event in the
      reports, plus a per-category table. Sum `Ticket.PricePaid`, never
      `Event.Price × count`. Shape built against `EmptyTicketRevenueSource` (`0.00`);
      reads the real `TicketRevenueSource` now that Intern 3's column exists (#108,
      ADR-0307) — the figure itself is still `0.00` everywhere until checkout can set a
      nonzero price. Cancelled tickets are not revenue. Free shows `0.00`, not an empty
      card. Page-load HTTP, not SignalR — the same answer as the pies
- [x] **The approval gate, admin half.** Approve and reject endpoints, Admin only, on the
      statuses Intern 2 defines. A rejection carries a reason, the reason reaches the
      organizer, and the event goes back to `Draft` so it can be fixed and resubmitted; a
      rejection with no reason is a dead end for whoever has to act on it. Both decisions
      get an `AuditLog` row. The admin queue screen: what is waiting, who submitted it, and
      approve or reject without leaving it
- [x] **Tell the organizer what was decided**, once Intern 1's `IEmailSender` exists
      (ADR-0017). You are a caller, not a builder — send the decision and its reason through
      the interface and let the transport be somebody else's problem. Blocked until that
      lands, so do the endpoints and the queue screen first

### Intern 5 - Feedback, rating and the assists

- [x] `SubmitFeedbackCommand` with all four refusal paths
- [x] `GetEventFeedbacksQuery` and `GetEventFeedbackSummaryStatsQuery`
- [x] `IAiService`, the Gemini client, resilience, and the disabled implementation
- [x] `GenerateAiDescriptionCommand` and `SummarizeAiFeedbacksCommand`
- [x] Star rating component, usable by keyboard
- [x] Participant feedback form
- [x] Organizer feedback screen with the average, the distribution and the comment list
- [x] Assist description assistant component for the event form
- [x] Assist summary card on the organizer feedback screen
- [x] Component tests once the screens settle
- [x] Rehearse the assist failure paths against a stand-in provider (`tools/ai-stub.mjs`)
- [x] **Rehearse the approval gate's refusals.** The gate adds refusal paths and every one of
      them is a way the demo can go wrong in front of people: publishing an event that was
      never approved, an organizer calling the admin-only approve endpoint, approving an
      event that is not pending, and a rejection with no reason. `tools/rehearse.ps1` and
      `docs/DEMO_REHEARSAL.md`, once Intern 2 and Intern 4 have landed their halves. Done as
      scenario 9 of the script
- [ ] **The seeder shows the gate.** A fresh clone seeds 4 categories, 2 venues and 5 users
      and no events, so nothing on screen says an approval step exists. Seed one event
      waiting for approval so the admin queue is not empty on a first run, and keep the
      "no events, no tickets" rule for everything else — a demo should still show the real
      flow rather than rows somebody inserted
- [x] **Run the whole thing end to end before the demo** — every screen, both themes, all
      four roles, on the current `develop`. Half the items on this board came from opening
      the app and looking at it rather than from a failing test. **Done 2026-09-04**: 4 roles ×
      15 routes × 2 themes, plus the ten-step script and four failure scenarios against the
      real API. Guards correct in all 60 combinations, no console errors and no blank renders.
      It produced five findings — the assist envelope (ADR-0504), `Ai:MaxRetryAttempts: 0`
      taking the API down at startup, #71, #72 and #83 — and a second pass with the lead
      watching produced five more. **Worth repeating before the demo itself**, since none of
      the ten came from a failing test and two of them could not have

### Shared

- [x] **Selling tickets — the whole feature (#105).** Events carry a price, participants
      filter by it, favourite what they like, fill a cart, buy for several people at once and
      pay on a checkout screen; past events get their own view; the category vocabulary is
      replaced. **Split five ways, one item in each owner's section above** — #106 to #110.
      The nine cross-cutting rulings the lead made are **ADR-0020**; **#107's price field is
      the critical path**, since four of the other five build against it, so it wants to land
      first and small — one field, one migration, the contract entry, nothing else.
      Three things the brief asked for that were already done or already assigned, checked
      before the split rather than after: category and city filtering exist end to end, buying
      for several people is #78, and the discovery panel's date row is wired, not built.
      **All five parts are closed** — #106 (favourites in #176; the date row gave way to
      #107's Upcoming/Past filter, and the header's discovery panel itself was removed in #231,
      leaving the events page's own filter bar as the one search), #107, #108 (#164), #109 (#114)
      and #110 (#187)

- [x] **Attendee details — the whole feature (#75).** An organizer picks which details
      registration collects; a participant fills in a profile once, autofills from it, and may
      register friends; the live dashboard charts the distributions. **Split four ways, one item
      in each owner's section above** — #76, #77, #78 and #79. The five cross-cutting rulings
      the lead made are **ADR-0019**; #77 is the critical path, since two of the others build
      against its contract entry. **All four landed** — #76 (#173), #77 (#94), #78 (#119) and
      #79 (#149)

- [x] Shared dashboard event payload shapes (Intern 4)
- [x] A harness for the failure scenarios: `tools/rehearse.ps1` and `docs/DEMO_REHEARSAL.md`
- [x] Extending `rehearse.ps1` with the check-in door scenarios (#23, Intern 4)
- [ ] **The rehearsal itself** - the team walking the script together, which is the part the
      brief actually asks for. The harness now covers all seven scenarios; the assist half
      landed in #28 and the check-in half in #23
- [x] **Get a real provider key and configure it.** Done - both assists now answer from the
      real provider, which took a model change and a measured timeout envelope on top of the
      key (ADR-0502). **Everyone needs their own key** to run the assists locally: get one from
      Google AI Studio and put it in *your* user-secrets as `Ai:ApiKey`. Without one, nothing
      breaks - the assists report themselves unavailable, exactly as ADR-0010 intends
- [ ] **A working-product demo at the end of each week**, not only in week four - the brief
      makes this a shared responsibility (§8). Defined by the project lead as roughly twenty
      minutes on the current `develop`, not a presentation: `tools/rehearse.ps1` walks the
      failure half by itself, and the team walks the ten-step script below for the happy path.
      The point is that it is **run**, not described - three things that broke this week would
      each have surfaced in one: `develop` gained a dependency that a stale `node_modules`
      could not build, the assist's model name had died at the provider months before anyone
      called it with a real key, and `tools/rehearse.ps1` spent a merge calling a script that
      had been deleted. None of them showed up in a green suite
- [x] **Which bonus features are in scope.** Decided by the project lead: **all of them are**,
      and none of them is anybody's assignment. They are the queue you take from when your own
      module has nothing unblocked in it - not work to schedule, and never a reason to leave a
      minimum delivery criterion open. See the list below
- [x] **Extend `AuditLog` coverage to each module's own critical operations.** The writer
      exists (Intern 1, see ADR-0102): inject `IAuditTrail`, call
      `Record(action, entityName, entityId)` next to the write it describes. One line per
      operation, in the handler that already owns it. All four below landed; closes #22.
  - [x] Event publish and cancel — also complete and close-registration, since one line in
        `ChangeEventStatusCommandHandler` covers all three (Intern 2)
  - [x] Ticket registration and cancellation (Intern 3)
  - [x] Check-in admission (Intern 4)
  - [x] An assist call failing (Intern 5)

## User stories

The eight from the brief, and what satisfies each. Acceptance criteria in full live in
`docs/API_CONTRACTS.md` (status codes) and `docs/BUSINESS_RULES.md` (the rules behind them).

| ID | Story | Satisfied by | State |
| --- | --- | --- | --- |
| US-01 | Organizer creates an event | `POST /api/events`, saved as `Draft`; required fields refused with `400` | **done** |
| US-02 | Organizer asks for a description draft | `POST /api/ai/event-description`, the text lands in an editable textarea and is never saved on its own | **done**, answering from the real provider |
| US-03 | Participant registers for an event | `POST /api/events/{id}/tickets`; a full event refuses with `409`, and so do the same attendee a second time (`DUPLICATE_ATTENDEE`, #185) and an eleventh ticket for one account (Rule 5, ADR-0306 - since #78 an account may hold up to ten) | **done** |
| US-04 | Participant views their QR ticket | `GET /api/tickets/{id}` and the my-tickets screen; one unique QR per active ticket | **done** |
| US-05 | Staff scans a QR and checks in | `POST /api/check-ins`; a valid ticket admits once | **done** |
| US-06 | Organizer watches the check-in count live | `DashboardUpdated` over `/hubs/events` after each admission | **done** |
| US-07 | Participant rates and comments | `POST /api/events/{id}/feedback`; only a completed event, only a ticket holder, only once | **done** |
| US-08 | Organizer reads an assist summary of the comments | `POST /api/ai/events/{id}/feedback-summary`; a provider failure leaves the comments untouched | **done**, failure path rehearsed |

## The demo

### The script

Eleven steps. The brief has ten; the approval gate split publishing into a submission and an
approval (ADR-0016), so step 3 became two. Rehearse it in this order, on a database at seed
state.

1. Organizer signs in and starts a new event.
2. Fills in the fields, asks the assist for a description, edits the text.
3. Submits the event for approval, which is where it claims its room (ADR-0206).
4. An Admin approves it, and only now is it public (ADR-0016).
5. Several participants register and receive QR tickets.
6. The capacity limit, the same attendee a second time and an eleventh ticket for one account
   are all shown being refused.
7. Staff checks a participant in by QR.
8. The organizer's dashboard count moves live over SignalR.
9. The same QR is scanned again and the system refuses it.
10. The event is completed and a participant leaves feedback.
11. The organizer reads the comments and asks the assist to summarise them.

### The failure scenarios

The brief is explicit that a happy path is not enough. Rehearse these too:

1. Capacity full, and the next registration refused.
2. The same person registering twice - refused per attendee since #185 (`DUPLICATE_ATTENDEE`).
   An account may hold ten tickets (Rule 5, ADR-0306), and an eleventh is refused too.
3. The same QR scanned twice.
4. A participant reaching an organizer-only screen.
5. The assist provider not answering - and the form still working.
   **Rehearsed.** `tools/ai-stub.mjs` stands in for the provider; every failure mode and what
   each screen does is in `docs/TESTING.md`.

## Minimum delivery criteria

The brief's checklist, and where we stand. This is what "finished" means.

| Criterion | State |
| --- | --- |
| Working Angular 22 application | **done** |
| Working .NET 10 Web API | **done** |
| Database creatable from scratch through migrations | **done** |
| Login and role-based authorization | **done** - login shipped in #12 (Intern 1) |
| Event create and publish flow | **done** |
| Ticket and QR generation | **done** |
| Capacity and duplicate ticket checks | **done** - capacity is Rule 4; a duplicate is the same attendee twice at one event (`DUPLICATE_ATTENDEE`, #185), and one account holds at most ten (Rule 5, ADR-0306) |
| QR check-in and the duplicate check-in block | **done** |
| SignalR live dashboard | **done** |
| Feedback and rating | **done** |
| At least one *working* assist feature, two preferred | **done** - both run against the real provider, verified end to end |
| Swagger documentation | **done** |
| Setup and run steps in the README | **done** |
| Basic unit tests | **done** - both suites, run them for the sizes (ADR-0021) |

### Bonus features

**All of them are in scope, and none of them is assigned.** The lead's rule: when your own
module has nothing unblocked in it, take one from here rather than inventing work or waiting.
Nothing here comes before the minimum delivery criteria above, and nothing here comes before
reviewing somebody's open pull request.

| Bonus | State |
| --- | --- |
| Dark mode | **done** - Intern 3, ADR-0301 |
| Docker Compose running **the API as well as** PostgreSQL | **done** - Intern 4, ADR-0401 |
| Ticket email | **done** - Intern 3, ADR-0308 |
| Event reminder notifications | **done** - Intern 2, ADR-0213: an email to every ticket holder 24 hours before the start, sent once per start date |
| Waitlist | **removed** - built (ADR-0302), then taken back out by product decision (#234, ADR-0314) |
| CSV/Excel export of attendees | **done** - Intern 3, ADR-0303 |
| Simple organizer reports | **done** - Intern 3, ADR-0304 |

**Claim it before you build it.** Say in the team channel which one you are taking and mark
its row above **in progress - `<your username>`** first, on a small branch of its own. Two of
us built the Compose bonus on the same morning and found out when the second pull request
appeared; one of the two was closed unmerged. See *Claim a bonus before you build it* in
`docs/TEAM_SYNC.md`.

Then take it the same way as anything else: a branch, a pull request, a reviewer. Say in the
description that it is a bonus, so a reviewer knows it was not owed.
