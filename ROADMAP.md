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
- 396 backend tests and 182 Angular tests, every negative suite mutation-checked.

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

### Intern 2 - Events, venues, categories

- [x] Event create, update, save as draft, publish
- [x] Event status transitions and the venue capacity rule
- [x] Venue management, and the guard against shrinking a venue below an event it holds
- [x] The venue double-booking check
- [x] Category management
- [x] Event list with search, filter and pagination
- [x] Angular event form and event list screens
- [x] Drop `<app-ai-description-assistant>` into the event form and delete
      `features/ai/event-description-draft-page.ts`, the stand-in host it currently lives on

### Intern 3 - Tickets and capacity

- [x] Register for an event and issue a ticket
- [x] Ticket number and QR token generation
- [x] Capacity check inside a transaction
- [x] Cancel a ticket and return the seat
- [x] My tickets screen with the QR image

### Intern 4 - Check-in and the live dashboard

- [x] Validate a QR token and admit the holder
- [x] Reject invalid, cancelled and already-used tickets
- [x] Block a double check-in at the transaction level
- [x] Dashboard counters endpoint
- [x] Define the `DashboardUpdated` and `CheckInRecorded` payloads and fill in `docs/SIGNALR_CONTRACTS.md`
- [x] Angular check-in screen and the live organizer dashboard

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

### Shared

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
| US-03 | Participant registers for an event | `POST /api/events/{id}/tickets`; capacity and duplicate registration both refuse with `409` | **done** |
| US-04 | Participant views their QR ticket | `GET /api/tickets/{id}` and the my-tickets screen; one unique QR per active ticket | **done** |
| US-05 | Staff scans a QR and checks in | `POST /api/check-ins`; a valid ticket admits once | **done** |
| US-06 | Organizer watches the check-in count live | `DashboardUpdated` over `/hubs/events` after each admission | **done** |
| US-07 | Participant rates and comments | `POST /api/events/{id}/feedback`; only a completed event, only a ticket holder, only once | **done** |
| US-08 | Organizer reads an assist summary of the comments | `POST /api/ai/events/{id}/feedback-summary`; a provider failure leaves the comments untouched | **done**, failure path rehearsed |

## The demo

### The script

Ten steps, from the brief. Rehearse it in this order, on a database at seed state.

1. Organizer signs in and starts a new event.
2. Fills in the fields, asks the assist for a description, edits the text.
3. Publishes the event.
4. Several participants register and receive QR tickets.
5. The capacity limit and a duplicate registration are both shown being refused.
6. Staff checks a participant in by QR.
7. The organizer's dashboard count moves live over SignalR.
8. The same QR is scanned again and the system refuses it.
9. The event is completed and a participant leaves feedback.
10. The organizer reads the comments and asks the assist to summarise them.

### The failure scenarios

The brief is explicit that a happy path is not enough. Rehearse these too:

1. Capacity full, and the next registration refused.
2. The same participant registering twice.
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
| Login and role-based authorization | authorization done; login is Intern 1 |
| Event create and publish flow | **done** |
| Ticket and QR generation | **done** |
| Capacity and duplicate ticket checks | **done** |
| QR check-in and the duplicate check-in block | **done** |
| SignalR live dashboard | **done** |
| Feedback and rating | **done** |
| At least one *working* assist feature, two preferred | **done** - both run against the real provider, verified end to end |
| Swagger documentation | **done** |
| Setup and run steps in the README | **done** |
| Basic unit tests | **done** - 396 backend, 182 Angular |

### Bonus features

**All of them are in scope, and none of them is assigned.** The lead's rule: when your own
module has nothing unblocked in it, take one from here rather than inventing work or waiting.
Nothing here comes before the minimum delivery criteria above, and nothing here comes before
reviewing somebody's open pull request.

| Bonus | State |
| --- | --- |
| Dark mode | **done** - Intern 3, ADR-0301 |
| Docker Compose running **the API as well as** PostgreSQL | half done - Compose brings up the database, the API runs on the host |
| Ticket email | open |
| Event reminder notifications | open |
| Waitlist | **done** - Intern 3, ADR-0302 |
| CSV/Excel export of attendees | open |
| Simple organizer reports | open |

**Claim it before you build it.** Say in the team channel which one you are taking and mark
its row above **in progress - `<your username>`** first, on a small branch of its own. Two of
us built the Compose bonus on the same morning and found out when the second pull request
appeared; one of the two was closed unmerged. See *Claim a bonus before you build it* in
`docs/TEAM_SYNC.md`.

Then take it the same way as anything else: a branch, a pull request, a reviewer. Say in the
description that it is a bonus, so a reviewer knows it was not owed.
