# Roadmap

Four weeks, five people. `docs/TEAM_SYNC.md` has the process; this is the plan.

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
- Ticket registration, cancellation and the capacity lock end to end on the API.
- Venue and category management end to end on the API.
- 283 backend tests and 67 Angular tests, every negative suite mutation-checked.

## Task board

Every item is one branch and one pull request. Tick them as they merge.

### Intern 1 - Authentication, users, authorization

- [ ] Register and login endpoints, password verification
- [ ] Access token issuing with the claim names in `JwtClaimNames`
- [ ] Refresh token rotation and revocation
- [ ] Profile endpoint
- [ ] Angular sign-in and sign-up screens, and the sign-out path
- [ ] **Remove `tools/dev-token.ps1`** in the pull request that lands login (ADR-0014)

### Intern 2 - Events, venues, categories

- [x] Event create, update, save as draft, publish
- [x] Event status transitions and the venue capacity rule
- [x] Venue management, and the guard against shrinking a venue below an event it holds
- [x] The venue double-booking check
- [x] Category management
- [x] Event list with search, filter and pagination
- [x] Angular event form and event list screens
- [ ] Drop `<app-ai-description-assistant>` into the event form and delete
      `features/ai/event-description-draft-page.ts`, the stand-in host it currently lives on

### Intern 3 - Tickets and capacity

- [x] Register for an event and issue a ticket
- [x] Ticket number and QR token generation
- [x] Capacity check inside a transaction
- [x] Cancel a ticket and return the seat
- [x] My tickets screen with the QR image

### Intern 4 - Check-in and the live dashboard

- [ ] Validate a QR token and admit the holder
- [ ] Reject invalid, cancelled and already-used tickets
- [ ] Block a double check-in at the transaction level
- [ ] Dashboard counters endpoint
- [ ] Define the `DashboardUpdated` and `CheckInRecorded` payloads and fill in `docs/SIGNALR_CONTRACTS.md`
- [ ] Angular check-in screen and the live organizer dashboard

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

### Shared

- [ ] Decide the payload shapes for the dashboard events (Intern 4 proposes)
- [ ] A demo rehearsal covering the failure scenarios, not only the happy path

## The demo

The brief is explicit that a happy path is not enough. Rehearse these:

1. Capacity full, and the next registration refused.
2. The same participant registering twice.
3. The same QR scanned twice.
4. A participant reaching an organizer-only screen.
5. The assist provider not answering - and the form still working.
