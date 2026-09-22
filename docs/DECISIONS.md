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

## ADR-0015 - Commits and pull requests carry no tooling attribution

**Status:** accepted

A commit is a record of what changed and why. What was used to type it is not part of that
record, and putting it there costs us three things.

It dates badly. Tooling changes over the life of a project, and a footer naming whatever was
current in week one is noise by week ten — nobody ever goes back to clean those up.

It is not attribution anybody can act on. `Co-Authored-By` earns its place because a reader
can go and ask that person about the change. A footer naming a tool answers nobody's question
and appears in `git shortlog` as though it were a contributor.

It is inconsistent across the team. Five people with five setups produce five different
footers in one history, which makes `git log` harder to read than it needs to be — and the
inconsistency is the part that shows, not the content.

So: no attribution trailers and no generator footers in commit messages, pull request titles
and bodies, code comments, or these documents. `Co-Authored-By` stays available for its real
purpose, a named colleague on this team who genuinely co-wrote the change.

Several of our setups offer to append such a footer automatically, so turning that off is part
of setting up to work on this repository. The rule is in the Commits section of
`docs/TEAM_SYNC.md` next to the Conventional Commits format, because that is where somebody
looks when they are writing the message rather than after.

This is a house rule about what the repository records. It is not a claim about how anybody
should work.

## ADR-0016 - No event reaches the public without an admin approving it

**Status:** accepted

The project lead's decision. An organizer writes an event and submits it; an Admin approves
it; only an approved event can be published. Publishing an event nobody approved is refused.

**Why a gate rather than trust.** An organizer today can put anything in front of every
participant on the platform with one call, and there is no step between writing an event and
the public seeing it. That is fine with five people who know each other and wrong for the
product this is pretending to be. The gate is also the first thing that gives the Admin role
something to do: it exists, it is seeded, and until now it differed from an Organizer only in
being allowed to manage other people's events.

**The shape.**

- `EventStatus` gains `PendingApproval`. Append it rather than inserting - enums are stored
  as strings (ADR-0006), so the number is free, and appending keeps a diff readable.
- `Draft -> PendingApproval` is the organizer submitting. `PendingApproval -> Published` is
  the admin approving. `PendingApproval -> Draft` is the admin rejecting.
- **A rejection carries a reason, and the organizer sees it.** A rejection the organizer
  cannot act on is a dead end, and they will simply resubmit the same event.
- Rejection returns the event to `Draft` rather than inventing a `Rejected` state. The
  organizer's next action is to edit and resubmit, which is exactly what `Draft` already
  means, and `IsEditable` already allows.
- An Admin approving their own event is allowed. The Admin is the approver by definition, so
  a second Admin to approve the first one buys nothing at this size.
- Both decisions get an `AuditLog` row. "Who let this in front of the public, and when" is
  the question an audit trail exists to answer.

**How a decision reaches the organizer - decided, see ADR-0017.** It needed answering here
because the same missing mail infrastructure also blocks a real forgot-password flow, so one
answer unblocks both.

**The work is split.** Intern 2 owns the statuses, the transitions and the organizer half;
Intern 4 owns the admin endpoints and the approval queue screen; Intern 5 rehearses the
refusals. The seam is the status names and the endpoint shapes, so those get agreed between
2 and 4 before either starts rather than discovered in a merge.

## ADR-0017 - Mail goes through IEmailSender, and writes a file until it does not

**Status:** accepted

The project lead's decision. Outbound mail gets an interface, `IEmailSender`, and one
implementation to begin with: it writes each message to disk as a `.eml` file instead of
sending it. Nothing is sent anywhere yet.

**Why an interface for something with one implementation.** Because three features want it
and none of them should know how it is delivered: the approval decision reaching an organizer
(ADR-0016), the forgot-password link (which cannot exist at all without somewhere to send
it), and the ticket-email bonus. Writing any of them against a concrete sender would mean
rewriting all three when the transport changes.

**Why a file rather than a log line.** A log line makes forgot-password a demo prop: you
alt-tab to a terminal and copy a link out of the scrollback. A `.eml` file opens in a mail
client and looks like the email it is standing in for, so the flow is the real flow with a
fake transport rather than a sketch of one. It also gives the rehearsal something to assert
on - a file, with a recipient and a link in it - where a log line gives it almost nothing.

**Why not the mail catcher, or a real provider, yet.**

A catcher container (Mailpit, smtp4dev) demos better than either and its HTTP API is the
strongest thing to write a rehearsal against. It is the intended next step, not a rejected
option. It is not first because the Compose profile it would live behind is still in review,
and because Intern 1 is blocked on the forgot-password flow *now* - and when the catcher
arrives, his code does not change. That is the whole point of deciding the interface first.

A real provider was considered and does not fit this project. Free tiers only deliver to
verified addresses, and every account here is at `@eventticket.local`, a domain that does not
exist and can never receive anything - so the demo data it would have to work with is exactly
the data it cannot reach. Sending real mail from an internship project to arbitrary addresses
is also a larger abuse surface than the feature is worth.

**Shape.** `IEmailSender` in Application; the file implementation in Infrastructure, with the
output directory configurable and defaulting somewhere git-ignored. It is shared
infrastructure rather than one module's: Intern 1 builds it because forgot-password needs it
first, and the approval notification and the ticket-email bonus are then callers, not
rebuilds. When the transport changes it is one registration line, the same shape ADR-0010
already uses for the assist provider.

## ADR-0018 - The review pairing is binding, because nothing else enforces it

**Status:** accepted

The project lead's ruling. Nobody merges their own pull request, nobody merges over a
standing `CHANGES_REQUESTED`, and the reviewer is the one the table in `docs/TEAM_SYNC.md`
names. Handing a review to somebody else is fine and often necessary - it just has to be
asked for in the pull request, so the handover exists somewhere other than in one person's
memory.

**Why this needed writing down when it was already written down.** It was in `TEAM_SYNC.md`
from the founding commit and it was breached four times on 2026-09-03:

| | What happened |
| --- | --- |
| #39 | Merged by Intern 4. The author was Intern 5, whose reviewer is Intern 3 |
| #41 | Authored, approved and merged without its assigned reviewer: approved by Intern 2, merged by its own author |
| #48 | **Merged by its own author while `CHANGES_REQUESTED` was standing** |
| #57 | Approved by Intern 2. The author was Intern 3, whose reviewer is Intern 5 |

Three of those cost nothing. The fourth broke `develop` for everybody: a change that made
`Venue.City` required merged past a review that had asked for changes, met a branch that had
added a new `Venue` while it was open, and the build stopped compiling. Both branches were
green, and they conflicted on no line, so `git` had nothing to report - the failure only
exists once both are on the same branch. Recovering it took a separate pull request (#60) and
an afternoon of everyone's pull requests failing CI for a reason that had nothing to do with
them.

**What makes this different from an ordinary convention.** This repository is private on a
free plan, so branch protection is not available - the REST API answers `403: Upgrade to
GitHub Pro or make this repository public`. There is no required review, no block on a
self-merge, no block on merging past a requested change, and no "require branches to be up to
date". Every other project treats these rules as a second line of defence behind the platform.
Here they are the first and only one.

**The two ways out are both closed, and that is now a decision rather than an omission.**
Making the repository public would enable branch protection, and so would GitHub Pro. The
project lead has ruled out both: the repository stays private on the free plan. So this is
not a gap waiting to be filled in, and it is not worth raising again - **the rules above are
permanently the only mechanism**, for the life of this project.

That is worth sitting with rather than skimming. On any repository with protection, a
self-merge is caught by the platform and the convention merely explains why. Here nothing
catches it. A pull request that goes in without its reviewer is not a shortcut that saved
twenty minutes; it is a change that **nobody except its author has ever read**, on a branch
five people build on, with no possibility of anything having noticed.

**The corollary that is not about discipline.** Because "require branches to be up to date"
is also unavailable, merging `develop` into your branch and letting CI run again before asking
for a merge is a manual step nobody can skip for you. The #48 breakage is the case it catches:
a semantic conflict between two branches that never touch the same line.

## ADR-0019 - What registration collects, and the five rulings that shape it

**Status:** accepted

The project lead's rulings on the attendee-details feature (#75). One entry rather than five,
because the five are not independent - three of them exist to make the pie charts on the live
dashboard mean something, and the other two exist because the same feature asks us to hold a
national identity number.

The feature itself: an organizer chooses, while creating an event, which attendee details
registration must collect from a fixed vocabulary - **first name, surname, date of birth,
gender, nationality, national ID or passport number**. A participant fills in their own profile
once and may then autofill from it, or register friends by entering theirs. The live dashboard
charts the distributions of what was collected.

### 1. The required-field set is a child table

`event_required_fields (event_id, field)`, `field` stored as a string.

Readable in `psql`, which is the whole reason ADR-0006 stores enums as strings, and cheap to
answer the question two other modules ask constantly: *did this event ask for nationality?*

The alternative worth naming, because it will look like an obvious simplification later: a
`[Flags]` enum in one column. It stores as an integer, which is unreadable in `psql` and
silently reinterprets every existing row if anybody reorders the enum - the two failures
ADR-0006 exists to prevent. Six boolean columns would have been defensible; the child table
wins because adding a seventh field is then a row rather than a migration on a wide table.

### 2. Ten tickets per person per event

Rule 5 was *"no second registration for the same event"*. Registering friends makes that rule
impossible, so it is **replaced rather than removed**: one account may hold at most **ten**
tickets for one event, counting only tickets that still occupy a seat. Handing one back frees
the right to register again, exactly as Rule 5 behaved.

**The guarantee changes shape, and that is the part worth knowing.** Rule 5 was enforced by a
partial unique index, `ux_tickets_event_user_active` - the database made a second row
impossible, so no race could get past it. **A unique index cannot express "at most ten."** The
cap therefore has to be a count read and then written against, which is a
time-of-check-to-time-of-use race by construction, and ADR-0011 is explicit that a rule which
can be raced is enforced twice.

The row lock that already guards capacity (ADR-0300) is on the same row, taken for the same
reason, at the same moment. Counting inside it is almost certainly the answer rather than
inventing a second mechanism beside it - but the point of recording this is that **dropping the
index removes a guarantee, and something has to take its place**, not merely a handler check.

### 3. Date of birth, not age

An age stored as an integer is wrong the following year, and nothing about the stored value
says whether it is stale. There is no repair either: a 24 written eighteen months ago and a 24
written yesterday are the same row.

So the profile and the ticket both carry a **date of birth**, and every age - the chart bands
included - is derived where it is shown. The cost is that we hold a birth date rather than a
rounder number; the benefit is that the data is still true in a year without anybody
maintaining it.

### 4. Gender and nationality are picked, never typed

Free text does not chart. *"Erkek"*, *"erkek"*, *"M"* and *"Male"* are four slices of a pie
that should have had two, and no amount of tidying afterwards recovers what the person meant.

**Gender** is a small enum selected from a control, and it includes **"prefer not to say"**.
That is a real answer rather than an absent one, it charts as its own slice, and it means
declining is not the same as an event failing to collect the field.

**Nationality** is a fixed list of the nationalities our languages cover - United Kingdom,
Türkiye, Deutschland, Россия, Italia, France, matching `languages.ts` - **plus `Other`**.

`Other` is not padding. Without it a participant whose nationality is outside the list cannot
select one at all, so an event that requires the field becomes an event they cannot register
for - which turns a presentation choice into a wall in front of a paying attendee. It charts
as one slice.

#### Amendment, 2026-09-07: France, and what the rule actually binds to

This section originally named **five** nationalities and used *"a French participant"* as its
example of somebody the list does not cover. French was added as the sixth language the same
week, which made the paragraph contradict itself: the rule says the list matches `languages.ts`,
and by that rule France had become a member while the prose still held it up as the outsider.

**The list is defined by `languages.ts`, not by a count.** That is the half worth keeping,
because it is the version that stays correct without anyone remembering to come back to it -
the failure this amendment exists to fix was nobody noticing that adding a language silently
changed a different rule. The alternative considered and rejected was to decouple the two and
declare a fixed six: cheaper today, but it re-creates the same trap for the seventh language.

So: **adding a language means adding its nationality, in the same order, in the same change.**
`AttendeeDistributionAggregator.NationalityOrder` and the `dashboard.slice.*` keys are both
part of that change. `AttendeeDistributionAggregatorTests` asserts the whole vocabulary and its
order rather than any one member, so a language added without its nationality fails there.

Settled while the picker did not exist yet. Once a profile field, a registration control and a
snapshot column all carry the vocabulary, changing it is a migration over rows that already
mean something, so this was the cheap moment and it was taken deliberately rather than left.

### 5. The identity number is collected only when asked for, and masked when returned

A TC kimlik or passport number is a different class of data from everything else on the list,
and the two rulings on it are both about holding less of it rather than holding it more
carefully.

**It is not collected unless the event asked for it.** Not collected and hidden, not collected
and ignored - never sent and never stored. The organizer's field selection is the only thing
that causes any participant to be asked for one.

**It is masked in API responses**, last four only. Written, never read back. Masking belongs at
the DTO boundary rather than at each screen: if the unmasked value cannot leave the handler,
nothing downstream can leak it by forgetting, and there are already three consumers of ticket
data - my tickets, check-in, the attendee export - that would each have to remember.

Three things follow and are not open for revisiting: it is **never charted**, **never written
to a log or the audit trail**, and **never in the CSV export** (ADR-0303). The dashboard's
Situation 101 gating covers gender, age and nationality only; there is no distribution of
passport numbers worth seeing, and a chart of one would be the worst version of this feature.

### What this does not settle

Two questions belong to the module that owns them and are deliberately not decided here:
whether an event's field set may change after tickets exist (Intern 2, #77 - submission is the
consistent seam, since that is already where the room is claimed), and whether registration
starts broadcasting over SignalR so the charts move live, or the charts are accurate as of page
load and say so (Interns 3 and 4, #78 and #79).

## ADR-0020 - Selling tickets: price, cart, checkout, and the nine rulings that cross people

**Status:** accepted

Tickets stop being free registrations and start being bought. Around that sit favourites,
a replaced category vocabulary, a price filter, and a past/upcoming split - handed down together
and divided five ways, so what follows is only the part that **crosses more than one person**.
Everything else belongs to whoever owns the module.

Three corrections to the brief were made before the split, and they are worth recording because
each of them would have produced wasted work:

- **Filtering by category and city already exists**, end to end, and has since the event list
  landed - `GET /api/events` takes `search`, `categoryId`, `venueId`, `city`, `status`,
  `startingFrom` and `startingBefore`, and `event-list` sends all of them. What is missing is
  **price**, which does not exist anywhere yet, and the date row of the discovery panel, which
  was built deliberately unwired because the query had no parameter to send it to.
- **"Buying for several people" is #78**, already Intern 3's, already specified down to the
  all-or-nothing seat claim. It is extended, not reopened.
- **Category names live in the database**, so `translations.ts` cannot reach them, and
  `sceneFor` matches on what a category name *contains*. Replacing the vocabulary moves three
  things, not one.

### 1. Price lives on the event; the ticket snapshots what was paid

`Event.Price`, and `Ticket.PricePaid` written at the moment the ticket is issued.

**Never join to the event to find out what a ticket cost.** This is the same seam #78 already
draws for attendee details and it fails the same way: an organizer who raises the price in March
would otherwise silently rewrite every ticket bought in January, and the revenue figures would
change under Intern 4 without a single row being touched. A ticket is a record of what was true
when it was issued.

`numeric(10,2)`. Not a floating-point type, in the database or in C# - money that does not add
up exactly is a bug that surfaces in a total nobody can reconcile.

### 2. One currency, as a constant, not a column

Everything is in Turkish lira. There is no currency column, no per-event currency, and no
conversion.

A currency column with one value in every row is worse than no column: it looks like support for
several and is not, so the first person to add a second currency finds the arithmetic, the
formatting and the totals all assume otherwise anyway. When there is a second currency, that is
the change - and it will be a real one either way.

The symbol and the format belong to the frontend and follow the chosen language.

### 3. Free is a price of zero, not a separate concept

> **Amended by ADR-0507, accepted.** The paragraph below about a free event skipping checkout
> is **withdrawn**: every event goes cart -> checkout, and a free one reaches a total of zero
> that is confirmed rather than paid. It is struck through rather than deleted because the
> reasoning after it - the migration argument - is still the reason `Price >= 0` is shaped this
> way, and that ruling is not in question. Read the withdrawn paragraph as history.

`Price >= 0`. Zero means free.

~~A free event **skips checkout entirely** and registers exactly the way it does today. No cart
line, no payment step, no order reference - the participant presses the button they already
press and gets the ticket they already get.~~

This is what keeps the migration honest. Every existing event gets `0`, so every flow that works
today keeps working today, and "we added payments" does not mean "we broke registration". A
nullable price would have said "we do not know", which is not true of any row.

### 4. The cart holds no seats

Adding to the cart reserves nothing. The seat is claimed at checkout, inside the
`SELECT ... FOR UPDATE` on the event row that ADR-0300 and ADR-0204 already established.

**The consequence has to be designed rather than discovered: checkout can fail on an event that
filled up while the cart sat there, and the screen has to say which line failed and what is left
of the order.** A cart that silently drops a line, or a generic "something went wrong" over a
five-line order, is worse than the race.

The alternative - reserve on add, with a time-to-live - is a reservation subsystem: an expiry
job, a held-seat count that capacity has to subtract, a cart that can expire while it is being
looked at, and a second way to oversell. That is a larger feature than everything above it.

The ten-tickets-per-person cap from ADR-0019 is checked in the same place for the same reason:
at checkout, under the lock, counting what the person already holds plus what the order asks
for. Not at add-to-cart, where the answer goes stale immediately.

### 5. An order is all or nothing

Five tickets in one checkout either all exist or none do, in one transaction, under one lock.

Identical reasoning to #78's three friends: a loop that issues them one at a time can
half-succeed against a nearly-full event and leave somebody holding two of the five they paid
for, with a payment that matched neither number.

**`docs/TESTING.md` asks for this to be raced both ways and it means it here.** Two multi-line
checkouts at a nearly-full event, fired from one process, both started before either is awaited,
and the seats never oversell. Paste the two columns into the pull request.

### 6. Payment is simulated, and the card number never leaves the browser

There is no payment provider and no merchant account. The checkout screen carries a real card
form - number, expiry, CVV, with Luhn validation, masking and formatting - because a checkout
that does not look like one teaches nothing and demonstrates nothing.

**The number is validated in the browser and stays there.** The request that completes an order
carries the order and its total; it does not carry a PAN, an expiry or a CVV. Nothing about a
card is logged, stored, put in the audit trail, or sent to the assist. There is no column for it
because there is no moment at which the server has it.

The outcome is chosen by well-known test numbers, so the failure paths are rehearsable the way
`tools/ai-stub.mjs` makes the assist's rehearsable:

| Number | Outcome |
| --- | --- |
| `4242 4242 4242 4242` | approved |
| `4000 0000 0000 0002` | declined |
| `4000 0000 0000 0069` | expired card |
| `4000 0000 0000 0119` | provider error |

The screen says it is a simulation, in every language. Nobody should be able to reach this
form and be unsure.

### 7. "Past" is derived from the end date, not from the status

An event is past when `EndDate` has passed. That is the filter, and it is one comparison against
a column that is always right.

Status is not the same question. `Completed` is set by a transition that can lag, `Cancelled`
says something else entirely, and an event that ended an hour ago is in the past whatever its
row currently says. Feedback stays gated on `Completed` - that gate is about whether the event
happened, not about whether the date passed, and the two only look alike.

### 8. Replacing the category vocabulary moves three things

Categories are rows, not an enum, and two things reach into them by name:

- **`sceneFor`** (`ticket-intro.scenes.ts`) matches on what a category name contains. A category
  with no scene falls through to `celebration`, which is a working fallback and not an excuse -
  the new vocabulary wants its scenes.
- **The names themselves are not translatable by `translations.ts`**, because a static key file
  cannot reach a database row. Either each seeded category gets a key and the screens resolve it,
  or category names stay in one language and we say so. **This is Intern 2's call and it needs
  making explicitly rather than by default**, because defaulting means the discovery panel is in
  six languages with a category grid in one.

Existing rows are the third thing, and today they are free: the seed carries four categories and
no events. That will not be true next week.

### 9. Tickets bought together share a purchase reference

`Ticket.PurchaseId`, one value across every ticket from one checkout, null on tickets issued by
free registration.

Enough to show a receipt and to group "these five were one purchase" on My tickets, and enough
for Intern 4 to report an order rather than a row. **Deliberately not an `Order` table**: nothing
in the brief asks for order history, cancellation is already per-ticket, and a table exists to
answer questions somebody has. When one has them, the reference is what it hangs off.

### What this does not settle

Left to whoever owns them: where the cart lives and how long it survives (Intern 5); whether the
price filter is a range or a set of bands, and whether past events are a tab, a toggle or a
separate route (Intern 2); whether the receipt is a screen or a section of My tickets (Interns 3
and 5); and whether revenue on the live dashboard moves over SignalR or is accurate as of page
load and says so (Intern 4) - the same question ADR-0019 left open for the distribution charts.
**Answered in #109: page load, same as the pies.** `GET /api/events/{id}/dashboard/revenue` is
a separate HTTP load; `DashboardUpdated` stays door counters.

## ADR-0021 - Suite sizes are not written down

**Status:** accepted

The number of tests in each suite lived in three lines - `ROADMAP.md` twice and
`docs/TESTING.md` once. They are gone. The prose now says to run the suites.

### Why a count in a document is worse than no count

It was the only number in the repository that nothing verified, and it was wrong more often
than it was right. Every pull request that adds a test has to update it, so every *other* open
pull request then conflicts on exactly those lines. Over one day the Angular figure went
211 → 228 → 230 → 234 → 236 → 246 → 263 → 273, several of those wrong when written because two
branches were open at once. #63, #66, #67 and #70 each paid a merge cycle for it. **No pull
request that day conflicted on code.**

The cost is not the editing. It is that a conflict on a line with one obvious resolution trains
everybody to resolve it fast and without thinking, and "take whichever side" is precisely how a
wrong number lands - which is how the figure was once 17 behind before anyone recounted. On #94
a parallel merge kept `develop`'s side and shipped `492/339` for a suite of `521/353`. It also
spends the pre-PR "merge `develop` and let CI re-run" (ADR-0018) on bookkeeping rather than on
the semantic conflicts it exists to catch.

**The state at the moment this was written makes the case better than the argument does.**
`ROADMAP.md` claimed 521 and 355; `docs/TESTING.md` claimed 575 and 397; the suites actually
ran 575 and 399. Three documents, four numbers, one of them right - and none of them able to
disagree out loud.

### What replaces it

```
dotnet test                 # the backend
cd frontend && npm test     # the Angular screens
```

Thirty seconds, and the answer is true rather than as-of-some-merge. CI runs both on every pull
request, so a reviewer already sees them pass without either of us writing a figure down.

### The two options not taken

**Print the counts into the CI job summary.** Not rejected on the merits - it is strictly
better than prose and nobody would have to maintain it. It is simply not needed to close the
problem, and this ADR is about deleting a liability rather than building a feature. Worth doing
if anyone wants the number one click away.

**Make CI parse the numbers out of the documents and fail on a mismatch.** Rejected. It ends
the silent drift and makes everything else worse: every test-adding pull request becomes a
required documentation edit, and every one of those five conflicts on #91/#94 would have become
a hard CI failure as well. It fixes accuracy by making the conflicts mandatory.

### What is not covered by this

Measurements stay written down. The two-column race tables in `docs/TESTING.md` are evidence of
a specific run - "8 of 8 clean, 5 of 6 double-booked" is a finding, not a live figure, and it
does not go stale when somebody adds a test. The rule is narrow: **a number that changes
whenever anybody writes a test does not belong in a document.**

Decided in #73, with @ziyaberkalas and @emirkanktk both arriving at the same option from their
own merge cycles. The sentence keeps the stack and the split, which is what it was actually
good for - @ziyaberkalas's refinement.

## ADR-0022 - Two accepted decisions disagree about the identity number, and one of them has to move

**Status:** accepted - 2026-09-08, ruled by the lead on #134. **Option (a):** `IsComplete`
narrows to `DateOfBirth` and `Gender`; nationality and the identity number are asked for at
registration, and only when that event's own `AttendeeField` selection asks for them.

(a) is the only one of the three that leaves both original intents standing. ADR-0019 §5's
promise is kept exactly as written, and ADR-0104's argument is kept too - completeness stays
one flag on the account rather than a predicate that changes meaning depending on which event
is being looked at. ADR-0104 weighed *per-event versus once* and never weighed whether the
*set* could be smaller; it can, and shrinking it costs that ADR nothing it argued for.

**What moved, and what did not.** ADR-0104 is **amended, not superseded** - its principle
survives intact and only the enumeration goes from four fields to two; that edit is Intern 1's
and landed with the implementation in #151. **ADR-0019 §5 and #75 item 2 do not change.** They
were right; the gate was what had drifted.

**One condition the lead set on the implementation, and it is met.** Once the identity number
is required per event, a refusal for a missing one is a refusal *about that event*, so it must
carry `eventId` the way #139 requires of every event-scoped 409 - otherwise a multi-line cart
can only say that something, somewhere, needs more information. The profile-gate refusal
correctly carries none, because it refuses the whole basket and is about the caller. Verified
against the running API rather than read: the profile-gate 409 carries no `eventId`, and
`MISSING_REQUIRED_ATTENDEE_FIELD` carries the id of the event that asked.

The contradiction it was raised about is recorded below rather than deleted, so a reader who
finds the gate counting two fields and not four can see why.

**One path does not enforce this, and that is deliberate.** Making the identity number a
per-event requirement makes it something a *registration* asks for, and waitlist promotion is
not a registration: `CancelTicketCommandHandler` issues the promoted ticket through
`TicketIssuer.IssueAsync` directly, under the same lock that freed the seat, without going near
`RegisterForEventCommandHandler` or the field check. So somebody promoted into an event that
asks for a nationality and an identity number takes their seat without being asked for either.

Not a regression - promotion never collected attendee details, and there is nobody to ask: the
promotion happens inside somebody else's cancellation, with no request from the person being
promoted and no screen in front of them. What is new is that the two paths now *disagree* about
what the same event requires, where before they agreed by requiring nothing extra. Recorded
rather than fixed, because the fix is a conversation about what a promoted ticket is worth
without the details the event asked for, and that is a bigger question than this ADR
(raised as item 3 of #155).

### The contradiction

Both of these are `accepted`, both are in this file, and they cannot both be true.

**ADR-0019 §5**, on the identity number:

> **It is not collected unless the event asked for it.** Not collected and hidden, not
> collected and ignored - never sent and never stored. The organizer's field selection is the
> only thing that causes any participant to be asked for one.

**ADR-0104**, on the profile gate:

> **`IsComplete` reads all four together, and there is no partial credit.** A profile with
> three of four set registers for nothing, the same as one with none set.

The four are `DateOfBirth`, `Gender`, `Nationality` and `NationalIdNumber`.

So today **every account gives its passport or TC kimlik number before it can register for
anything at all** - including a free event whose organizer selected no identity field, which
is precisely the case §5 says must never ask for one. The organizer's field selection is no
longer "the only thing that causes any participant to be asked".

There is also #75, item 2, which the vocabulary was built from:

> **Nationality and the ID number may be deferred**; the rest may not.

That is a third statement of the same intent, and the gate contradicts it too.

Neither ADR is careless. ADR-0104 weighed a per-event gate and rejected it for a good reason:
completeness that depends on which event you are looking at is harder to explain than "finish
your profile once". That reasoning stands. What it did not weigh is that the *set* could be
smaller.

### Three ways out

**(a) Narrow `IsComplete` to what may not be deferred.** Completeness becomes `DateOfBirth`
and `Gender`. `Nationality` and `NationalIdNumber` are asked for at registration, and only
when the event's `AttendeeField` selection asks for them. "Finish your profile once" is not
broken by this - it gets shorter, and it stays one flag on the account rather than a per-event
predicate, so ADR-0104's own reasoning survives intact.

*Cost, measured rather than guessed:* narrowing the predicate turns **3 tests** red, and all
three are restatements of the rule itself -
`A_national_id_number_that_is_only_whitespace_does_not_count`, plus two of the four cases of
`Missing_any_one_of_the_four_leaves_it_incomplete`. **`Refuses_registration_when_the_profile_is_incomplete`
still passes**, so the gate itself keeps working; what changes is only what it counts. For
comparison, disabling the rule outright (`IsComplete => true`) turns **7** red, which is the
measure of how much of the suite is about the gate rather than about the four fields.

*What it touches:* `ProfileRules.IsComplete` and its test; the profile screen's copy, which
currently presents four fields as equally required; and the registration path, which gains the
ask it does not have. The columns, the migration, the masking and
`UpdateCurrentUserCommand` are all unaffected - the number is still stored, still nullable,
still masked on the way out. Nothing about §5's *other* rulings changes.

**(b) Revise ADR-0019 §5.** Decide that the identity number is collected from everybody as
part of the account, and rewrite the privacy reasoning to match. This is the smallest change
to the code - none - and the largest to what the product promises. §5's own justification is
"both about holding less of it rather than holding it more carefully", so this option has to
replace that justification rather than trim it.

**(c) Model deferral per field.** A profile is complete with a field explicitly deferred, and
the registration flow asks for a deferred field when an event needs it. This is the most
faithful reading of #75's "may be deferred" and the most machinery: a third state per field,
and a completeness answer that is no longer one predicate over four nulls.

### Why it was not settled here

This ADR was raised as `proposed`, deliberately without a recommendation between the three.
§5 was the lead's ruling and ADR-0104 is Intern 1's; a decision by Intern 2 in the 0200 block
would have been a fourth opinion rather than a resolution. What was asked for was which of the
three became `accepted` - answered above, on #134.

**The point was that the file should stop saying both**, whichever way it went: the
contradiction was cheap to fix at this size and expensive later, once a third decision had been
built on whichever half somebody happened to read first.

One note for the next time this shape appears. What made it rulable in a single read was
**measuring option (a) rather than estimating it** - narrowing the predicate turned three tests
red, all three restatements of the rule itself, with
`Refuses_registration_when_the_profile_is_incomplete` still passing. That last one is what said
the gate kept working and only its enumeration changed, which is the fact the ruling turned on.


## ADR-0023 - Translations lazy-load per language; `t()` stays synchronous

**Status:** accepted

`translations.ts` held all six languages in one eagerly-imported module. Every translated
screen shipped six copies of its strings to every visitor, five of them dead weight for
whoever picked one language and never saw the rest (#133).

### The number that forced this

Filed against #132 (19 keys for the payment form) crossing the 500 kB initial-bundle warning
by 4.84 kB. By the time this landed, re-measured on `develop` at `92238a3`: **573.74 kB, 73.74
kB over the line**, `translations.ts` itself 234.7 kB of source across roughly 3,648 keys.
`#103`'s postmortem is the reason this did not wait for the error budget instead of the warning
one: a warning nobody looks at is exactly how a shared file crosses into breaking the build for
five people at once, and `ticket-intro.scss` had already repeated the pattern once.

### `translations.ts` splits into one module per language

`translations.en.ts` … `translations.fr.ts`, each a plain `Dictionary` (`Record<string,
string>`), `export default`. English stays a static import in `TranslationService` - it is the
fallback `t()` needs before anything else has loaded, so it was never a candidate for lazy
loading. Each of the other five is loaded through its own `() => import('./translations.xx')`
entry in a `LOADERS` map, requested only once a visitor's language - stored, or chosen from the
switcher - is actually one of them.

`translations.ts` itself stays, repurposed: it eagerly assembles all six into the `TRANSLATIONS`
constant three tests already import (`computed-label-keys.spec.ts` and its siblings, which check
every language answers a given key). Nothing under `app/` reaches it - only those tests do -
which is what keeps re-assembling all six there from undoing the split for the running app.

### `t()` had to stay synchronous, because every call site already was

Every translated template calls `i18n.t('some.key')` directly, with no `async` pipe anywhere -
hundreds of call sites across the app. Making `t()` itself return a promise would have meant
rewriting every one of them, which is a different and much larger change than this issue asked
for. Instead, `t()` reads a `dictionaries` signal (`Partial<Record<Language, Dictionary>>`,
seeded with English). A language whose chunk has not arrived yet takes the same English-fallback
branch an ordinarily-untranslated key already took - the two look identical from `t()`'s side,
and because the call site is a template reading a signal, an OnPush screen re-renders on its own
the moment the real dictionary lands, self-correcting with no call site needing to know loading
ever happened.

`setLanguage` returns the load's promise; a production caller (the header's language switcher)
leaves it unawaited, since the screen corrects itself regardless. `ensureLoaded(language)` is
the same promise by another name, public for a test that asserts a translation immediately after
switching - which every existing "leaves no English label behind" test across fifteen spec files
already did synchronously. Updating those to `await` the switch was the actual size of this
change: `TranslationService` and the six-way split are a few hundred lines; the spec updates
touched every screen this landed in the middle of.

### The result

| | before | after |
| --- | --- | --- |
| initial bundle | 573.74 kB | **391.66 kB** |
| over the 500 kB warning | 73.74 kB | none - 108 kB of headroom |

Each language its own lazy chunk (34-48 kB depending on the language), fetched once, on the one
occasion it is ever needed for a given visitor.

**The obvious worry is a visitor whose stored language is not English seeing English first.**
@ErenHevenk measured it in review against the production build over CDP, cold cache,
`eventticket.language=tr`:

| | first paint | Turkish on screen |
| --- | --- | --- |
| no throttling, `develop` | 56 ms | 56 ms |
| no throttling, this branch | 61 ms | 61 ms (no flash at all) |
| slow 3G, `develop` | 12,314 ms | 12,314 ms |
| slow 3G, this branch | **8,637 ms** | **10,019 ms** |

There is an English flash on a slow connection - about 1.4 s. It does not cost the visitor
anything: the page it is flashing on arrives 3.7 s sooner, so a Turkish reader on a bad
connection reads Turkish 2.3 s **earlier** than they do today. The one measurement that looks
like a regression is a net win on exactly the connection where it would matter most.

### The two options not taken

**Move the strings out of TypeScript into JSON, fetched on demand.** Same lazy effect, more
conventional. Rejected because it gives up the `Record<Union, ...>` compile-time checks
`computed-label-keys.spec.ts` and the other vocabulary guards rely on - a JSON asset cannot
fail a build the way a missing object key can.

**Raise the warning budget.** One line, and the reflex `app.scss` (#103) and
`ticket-intro.scss` both already used once each. Buys time and nothing else; the underlying
cost of translating each remaining #83 screen is unchanged, and by #133's own account this
would have been the third repeat of that reflex.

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

## ADR-0103 - Forgot-password is the same token shape as refresh rotation, spent through `IRowLock`

**Status:** accepted

ADR-0017 decided mail goes through `IEmailSender`, writing a `.eml` file until a real
transport exists. This is the flow built on top of it, and the two pieces worth writing down
separately from that ADR are the token and the rate limit.

**The token is `PasswordResetToken`, not a reuse of `RefreshToken`.** Both are 64 random
bytes, base64url, looked up by exact value, single-use, expiring - `ADR-0100`'s shape,
copied rather than shared. They were kept as two tables rather than one polymorphic one on
purpose: a refresh token and a reset token answer different questions when found active - "is
this session still good" against "has this password reset request been spent" - and folding
them into one row with a `Purpose` column would mean every query answering either question
has to filter on it, forever, to avoid a reset token accidentally working as a session or the
reverse. Two small tables that never have to ask "which kind am I" is worth the duplication.

**Spending one is serialized the same way rotating one is (ADR-0101).** Two requests
presenting the same reset token at once both reading it active and both resetting the
password is the identical race refresh rotation already had, so `IRowLock` gained
`OnPasswordResetTokenAsync` rather than a new mechanism - find the id, lock it, re-read and
re-check only once the lock is held. `PostgresRowLock`'s side of it is not yet re-raced
against a running container for the same reason ADR-0101's was not: `docs/TESTING.md` asks
for that to be watched fail, not inferred from `OnRefreshTokenAsync` being the same shape.

**Using one spends every other outstanding one for the account.** Not required by the brief,
but cheap once the row is already being written, and closes a real gap: two reset emails
requested minutes apart, the first one used, the second still sitting in the same inbox and
still working. `ResetPasswordCommandHandler` marks every other active token for the user
`UsedAt` in the same transaction.

**Thirty minutes.** Long enough that finding the email and clicking the link is not a race,
short enough that a link sitting unread in an inbox is a small window rather than a standing
one. `PasswordResetRules.TokenLifetimeMinutes`, next to the rule the way `EventRules` and
`VenueRules` already keep theirs.

**The response is identical whether or not the address exists**, the same requirement ADR-0016
and this ADR's own instructions both name as the one thing not to get wrong: `void`, `204`,
nothing else, matching the rule `LogoutCommandHandler` already follows for an unknown or
already-revoked refresh token. What is *not* claimed here is constant time - a known address
does a write and queues an email, an unknown one returns immediately, and that timing
difference is real. Matching it would mean padding every response to the slower path's
duration, which the codebase does nowhere else and which the brief does not ask for; the
requirement being satisfied is "the answer does not say which," not "the clock does not."

**The frontend's own base URL needed a source, and `IConfiguration` is not one Application
is allowed to reach for directly** - every other place a setting crosses that boundary does
it through an interface Application defines and Infrastructure implements, `IDateTimeProvider`
being the smallest example. `IAppUrlProvider` is that interface for the one address the reset
link has to be built against, read from `App:FrontendBaseUrl` on the Infrastructure side.

**Rate limiting is `Microsoft.AspNetCore.RateLimiting`, partitioned per client IP, three
requests per fifteen minutes.** A fixed window rather than a token bucket or sliding window:
this endpoint does not need smoothing, only a ceiling, and a fixed window is the one a
reviewer can check by reading the two numbers. Partitioned rather than one global bucket, so
one caller hammering it cannot exhaust everybody else's three requests along with their own.
The policy lives on the endpoint alone (`[EnableRateLimiting]` on `POST
/api/auth/forgot-password`) - `reset-password` spends a token an attacker would first have to
have intercepted, which is a different problem the rate limit on the request side does not
need to also solve.

**Where the `.eml` files land is git-ignored**, per ADR-0017's own instruction that the
output directory needed one and did not have it yet - `src/EventTicket.API/App_Data/` under
`.gitignore`. Every file `FileEmailSender` writes carries whatever a caller put in the
message, which for this flow is a live reset link, so it is generated output the same way
build output is, not something to commit.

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

## ADR-0205 - Withdrawn, never landed

**Status:** withdrawn, number retired

This number was claimed by `feature/i2-organizer-reports` (#46) on 3 September and never
reached `develop`. The pull request was closed unmerged four minutes after it opened: Intern 2
and Intern 3 took the same item off the bonus list the same morning, #43 opened thirty-five
minutes earlier, and it was #43 that merged. The shipped decision for that feature is
**ADR-0304**, in a different block, by the other author. `ROADMAP.md` already records the
incident as the reason a bonus is claimed on the board before it is built.

**The number is retired rather than reused.** #46's branch still exists and still carries its
own ADR-0205 under this heading, so minting a second one would leave two different decisions
answering to the same number for anyone who reads that pull request. Numbers are cheaper than
that ambiguity. The next decision in this block takes the next free number and skips this one.

This placeholder exists because a bare gap is read two different ways and both are wrong:
somebody scanning only this file sees 0205 free and mints a phantom collision with a dead
branch, and somebody scanning every branch - which is what this file asks for - sees 0205
claimed and skips it forever without knowing why.

**One thing in #46 is worth reading before the report is next touched.** Its argument was that
fill and turnout are two questions and belong in two columns: seats held over capacity, and
checked in over seats held. An event that sold half its seats and had all of those people turn
up, and an event that sold out and had half of them not bother, both report the same single
figure. ADR-0304 chose one number deliberately and for a good reason - agreeing with the
dashboard's own formula, so the two screens cannot quote different occupancies for the same
event - but it weighed *which* single formula to use, not whether one was enough. That is not a
reopening and nothing is being asked for here; it is a pointer, so the argument is found on
purpose next time rather than rediscovered by accident.

## ADR-0206 - Submitting for approval is what claims the venue, not approving

**Status:** accepted

ADR-0016 put an Admin between an organizer and the public, and left one thing open that it
did not have to decide at the time: publishing used to be the moment an event claimed its
room, and publishing is now two acts by two people. So which of them takes the room?

Agreed with Intern 4 on #55 before either half was written, because it decides the shape of
both. **The organizer's submission claims it.** Approving moves the status and writes an
audit row, and touches nothing about the venue.

### The rule was already written as a negative, and that decided most of it

```csharp
public static bool HoldsTheVenue(EventStatus status) =>
    status is not (EventStatus.Draft or EventStatus.Cancelled);
```

`PendingApproval` is neither, so the moment the enum gained the value a submitted event was
holding its room - nobody had to write a line for that to be true, and nobody would have seen
it in a diff. `VenueAvailability.FindConflictAsync` spells the same rule out a second time in
SQL, and its own comment admits the two copies can drift.

Claiming at submit is therefore the **do-nothing** path. Claiming at approve is the one that
would have needed a deliberate edit in both places, and getting that half-right gives the
worst of both: a pending event blocking everyone else while not actually holding the row lock.

None of that makes it correct on its own. It does mean the alternative had to earn the edit,
and it did not.

### An approval that can be refused is the wrong person looking wrong

If the room were claimed at approval, two organizers could sit in the queue for the same
Saturday and the second approval would fail on a conflict. The Admin would have said yes and
been told no, about a clash they can neither see from the queue nor fix - they cannot move
somebody else's event. Claiming at submit puts the refusal in front of the organizer, who can.

It also makes the admin handler simpler than the one it replaces: status, audit, done. There
is no venue code in it at all, and none of `PublishEventCommandHandler` had to be extracted
for it to be shared.

### The demo keeps its failure scenario

`tools/rehearse.ps1` builds the double-booking scenario out of two organizers racing for one
room. With the claim at approve that becomes two Admins arbitrating, which is not the failure
the brief asks us to show. With the claim at submit it survived the change intact - the only
edit was the endpoint's name, and the line that reads *"told early, not at publish time"*
became *"not at approval time"* and stayed true.

### What it costs

An organizer can hold a room by submitting and waiting. That is real, and it is bounded twice:
the queue makes it visible to the Admin who can reject it, and `PendingApproval -> Cancelled`
lets the organizer let the room go without waiting for anybody. That edge is in the table for
this reason as much as for the obvious one.

ADR-0201's sentence survives with one word changed: **a draft does not reserve the room,
submitting does, and whoever submits first takes it.** Cancelling gives it back; a rejection
gives it back too, because it lands in `Draft`.

### The two things that go with it

**A rejection carries a reason, on the event, cleared on resubmission.** `rejection_reason`
explains the state the event is in now - a rejected draft - rather than every state it has
ever been in; the audit trail is the history. It is on the list DTO as well as the detail one,
because the organizer grid is where somebody decides what to do about it, and "fix this and
resubmit" is not actionable without it.

**A submitted event is not editable.** `IsEditable` excludes `PendingApproval`: an Admin is
reading it in order to decide, and an organizer moving the date or the venue underneath them
would leave the Admin approving something that no longer exists. The way out is to cancel, or
to wait.

## ADR-0207 - The attendee details an event collects are fixed when it is submitted

**Status:** accepted

The set of attendee details an event requires may be changed while it is a `Draft`, and not
afterwards. `EventRules.RequiredFieldsAreMutable` is the predicate; `UpdateEventCommandHandler`
answers `409` when a `PUT` would change the set on anything else.

**Decision 1 on #75 settled the storage** - a child table, `event_required_fields (event_id,
field)`. It did not settle when the set may change, which was left to this module. This is
that answer.

**Submission is the seam, not approval and not publication.** It is the same seam that claims
the venue (ADR-0206), and for the same reason: it is the last moment at which the organizer is
the only person affected by a change. After it, an Admin is reading the event in order to
decide about it, and shortly after that participants are registering against it.

**Why the set cannot move once tickets exist.** Attendee details are copied onto the ticket
when it is issued, so the set is effectively a schema for every ticket the event will produce:

- **Adding** a field to an event with forty registrations means forty tickets that do not
  carry it, and no honest way to fill them in. A detail nobody was asked for cannot be
  recovered later, and a door or a chart reading those tickets gets forty blanks that look
  like data.
- **Dropping** one is no better and is worse in a specific way: the tickets already hold the
  answers, so removing the field from the event does not remove what it collected. It would
  read as a retraction and would not be one - which matters most for the field it matters
  most for, the ID number.

**The alternatives, and why not.**

*Fixed at approval.* One status later, and it hands an organizer a window in which they can
change the set underneath an Admin who has already read it - the same problem ADR-0206 solved
for the venue, reintroduced for a different field.

*Fixed at the first ticket.* It is the most permissive rule that is still safe, and it was
tempting. It is rejected because it makes the form's behaviour depend on something the
organizer cannot see: the same event, the same screen, refuses today what it allowed
yesterday, because somebody registered overnight. A rule an organizer can predict is worth
more than the extra freedom.

*Never fixed, and rewrite the tickets.* There is nothing to rewrite them from.

**A rejection gives the set back,** because rejection returns the event to `Draft`. That is
what makes "this ought to collect an ID number too" something an Admin can ask for and an
organizer can act on, rather than a reason to cancel the event and write it again.

**Re-sending the same set is not a change.** The form posts every field on every save, so the
comparison is between sets - order and duplicates ignored - and against the *normalized*
request rather than the raw one. Without that, renaming a published event would be a `409`,
and eight existing update tests said so when the comparison was mutated out.

**Guaranteed in the handler, not in the database.** Unlike most of our rules (ADR-0011) this
one has no constraint behind it. Whether these rows may change depends on a column in another
table, which is a trigger's job rather than a check constraint's, and the race it would guard
is not reachable: the event has to be a `Draft`, and only its own organizer - or an Admin -
can move it out of one. If a second way out of `Draft` ever appears, this needs revisiting.

## ADR-0208 - Seeded categories carry a slug, so the shipped ones can be translated and the rest stay as typed

**Status:** accepted

`categories.slug` - a stable machine key on the ten categories we ship, null on any an Admin
adds later. Screens resolve `category.<slug>` through `translations.ts` and **fall back to the
stored name** when there is no slug or no key for it.

ADR-0020 §8 replaced the category vocabulary and #107 left this open: category names live in
the database, so `translations.ts` cannot reach them, and a discovery panel in six languages
above a category grid in one is the outcome nobody would choose on purpose.

**The problem is not translation. It is that two different kinds of thing are in one table.**

`Stand-up` and `Concert` are a vocabulary this product ships - fixed, ours, and interface text
by every test except where they happen to be stored. A category an Admin types next March is
data somebody chose, in whatever language they chose it, and translating it would mean a
translation table per row and a screen to maintain six versions of it. Both are `categories`
rows and nothing in the schema tells them apart, so without a key the system has to treat all
categories as one kind or the other - and either answer is wrong for half of them.

The slug is what makes the question answerable. It is not a translation mechanism; it is the
thing that says *this row is one of ours*.

**Why not key off the name.** `category.Concert` needs no migration and works until somebody
renames a category on the management screen, at which point the label silently falls back to
the new name in every language and nobody finds out. It also cannot survive the rename it is
most likely to meet: fixing a typo in one of the ten.

**Why not leave the names untranslated and say so.** It is honest and it is cheap, and it was
the alternative #107 offered. It loses to the slug on one specific ground: the discovery panel
is the most prominent surface in the app, and a grid of ten English words under a fully
translated header is the first thing a Turkish user sees. Saying so out loud does not make it
read any better.

**The side effect is worth as much as the decision.** Two functions already match on what a
category name *contains* - `categoryIcon` in the discovery panel and `sceneFor` on the ticket -
and both were written that way because a name was the only stable thing available. Neither is:
renaming `Concert` to `Konser` silently drops the icon and the scene. Both should read the slug,
and once they do, the vocabulary can be renamed freely in any language.

**What this does not do.** It does not give Admin-created categories translations, deliberately.
They show as typed, in one language, and that is the correct behaviour for data somebody chose
rather than a limitation to fix later.

## ADR-0209 - Dates follow the language through a pipe, not through LOCALE_ID alone

**Status:** accepted

A page translated into German down to the last label still read `Wednesday 16 September 2026`.
`LOCALE_ID` and `registerLocaleData` appeared nowhere in the application, so Angular's `date`
pipe formatted in the locale it compiles with, and every one of the sixteen date bindings on
nine screens was English whatever the reader had chosen.

`LOCALE_ID` on its own does not fix it. It is resolved once while the application is being
built and cannot follow a signal, so it can only ever be right for the language that was
stored when the page loaded. Making it right after a switch means reloading the page - and
this application's whole i18n design is that it does not have to. `TranslationService` keeps
the language in a signal and screens store keys rather than resolved text precisely so that a
message already on screen re-translates itself; a date that stayed English until a reload
would be the one thing on the page that did not move, which is worse than today's honest
consistency of everything being English.

**So both, for different jobs.**

`LocalisedDatePipe` is declared as `date` and formats with the locale for the **current**
language signal. Taking Angular's pipe name is the point: sixteen bindings across four owners
already say `| date: 'EEE d MMM y'`, none of them is wrong, and the fix belongs behind the
name rather than in nine other people's templates. A component says which pipe it means in its
`imports`, the signature is Angular's, and it delegates to `formatDate`, so a template reads
and behaves the same apart from the locale. It is impure because a pure pipe caches its first
answer and is never asked again; it memoises its own last result, so the repeated call is a
string comparison.

`LOCALE_ID` is still provided, from the stored language, because it covers what the pipe does
not: the three `| number` bindings on the feedback and report screens - a 4.5 rating reads
`4,5` in Turkish - and the `DatePipe` `staff-check-in` injects directly. Those follow the
switch only on the next load, which is the accepted cost for a rating's decimal separator and
for a `HH:mm:ss` stamp that has no locale-dependent words in it at all.

**Two alternatives were weighed and dropped.** Reloading on a language change makes one
mechanism do everything, and loses whatever an organizer had half-typed into the event form.
Renaming the pipe to `localDate` avoids shadowing Angular's name, at the price of editing
sixteen bindings in templates belonging to four people - more churn in other modules, for a
reader who would have to learn the new name anyway.

**English is `en-GB`.** Every explicit format in the app is day-first (`EEEE d MMMM y`), so the
two named formats should be too: `longDate` on the profile and `medium` on my-tickets read
`16 September 2026` rather than `September 16, 2026` next to rows already reading the former.
`en-GB` has to be registered like the rest - Angular resolves an unregistered `en-GB` to its
built-in `en-US` data by dropping the region, silently, which is a map that lies rather than
an error anybody would see.

## ADR-0210 - A venue's city is one of the 81 provinces, stored by name and backed by a lookup table

**Status:** accepted

`Venue.City` has been free text since #48 made it required, and it shows: the demo database
holds `Istanbul`, `ankara`, `antalya` and `advad` side by side. Free text means the same city
sorts into two buckets, a filter misses half its events, and nothing stops a typo becoming a
permanent value somebody else's screen has to render.

The provinces are **reference data the product ships**, not data a user chooses - the same
distinction ADR-0208 drew inside `categories`, where a slug is how a row says "I am part of
the product". Here the whole column is that kind of value, so it is settled once for the
column rather than row by row.

### One source, and what derives from it

`data/turkiye-provinces.json` carries all 81 rows - ordinal, display name, slug - taken
from the Ministry of the Interior's *Mevcut İller Listesi*. Everything else derives:

- `TurkiyeProvinces.Generated.cs` is produced by `tools/provinces.mjs`, and is what the
  validator and `GET /api/cities` read at runtime.
- The `cities` table is seeded from the same list, and is what the database enforces against.
- **The browser has no list at all.** It asks `GET /api/cities`. A second hand-written 81-row
  list in TypeScript is exactly the shape of the `Nationality` enum against
  `NationalityOrder` in #117 - two lists holding one vocabulary in two forms, with no compiler
  between them, drifting silently. There is no second list to drift.

The two copies that do exist - the generated C# and the seeded table - are pinned together by
a test, the same way `EventRules.IsVisibleToParticipants` is pinned to the SQL that repeats it.

### Stored by name, with the name as the key

`venues.city` stays a `text` column holding the canonical display name, and gains a foreign
key to `cities(name)`.

Two alternatives were weighed:

**A surrogate `city_id`, or a UUID.** Rejected on cost that lands on other people.
`venue.City` is projected directly in `VenueDto`, `GetTicketDetailsQueryHandler`,
`RegisterForEventCommandHandler` and both event list shapes; an id would put a join in each of
them, two of which are Intern 3's. It would also change `GET /api/events?city=` from a name to
an id, and that parameter is a documented contract (#97) with links already pointing at it.
Nothing about a province needs an identity separate from its name: the name is stable, unique,
and already the value every consumer holds. `event_required_fields` has no surrogate key for
the same reason (ADR-0207).

**No table at all - a `CHECK (city IN (...))` and a validator.** This enforces just as much,
and it was close. The table wins on two counts: `\d venues` then says *where* the values come
from rather than listing eighty-one of them inline, and the list becomes queryable, which is
what a later "events near me" or a region grouping would need. The migration carries the 81
values either way, so neither option avoids writing them into SQL once.

The FK is the guarantee, not the error message. ADR-0011 wants both: the validator answers
`400` with something a caller can read, and the constraint makes a value that skipped the
validator impossible. A raw `23503` would otherwise surface as a `500`.

### Matching never uses `ToLower()`

`TurkiyeProvinces.ToSlug` folds with an explicit character table. This is ADR-0200's trap
again and worse:

- `"ISPARTA".ToLower()` under tr-TR is `"ısparta"` - dotless - so an Isparta venue stops
  matching an Isparta filter on a Turkish machine.
- `"İSTANBUL".ToLowerInvariant()` is `"i̇stanbul"`: a plain `i` followed by U+0307, a
  combining dot. It renders identically and is not the same string. Comparing it to
  `"istanbul"` fails, and it fails invisibly.

The table folds both `I` and `İ` to `i`, because somebody typing `istanbul` and somebody
typing `ıstanbul` mean the same province. The display forms were written out by hand rather
than produced by `ToTitleCase`, and `tools/provinces.mjs --check` upper-cases each one back
with the inverse table and compares it against the Ministry's own spelling - so `Iğdır`,
`Isparta`, `İstanbul` and `İzmir` are checked rather than trusted.

### Province names are not translated

They are proper nouns, and they read the same in all six languages: `İstanbul` is not
`Istanbul` in English or `Konstantinopel` in German. So they are **not** i18n keys and are
deliberately absent from the `computed-label-keys` guard - the same deliberate exclusion
`ticketStatus.*` has there, and consistent with ADR-0208, where an Admin-typed category is
shown exactly as typed because it is data somebody chose rather than interface text.

The screens still translate everything *around* them - the field label, the "all cities"
option, the error - which is where the language actually shows.

### Venues outside the 81

Out of scope, and stated rather than left open. Every venue in the product today is in
Türkiye, the seed is, and the demo is. If an event abroad is ever wanted, this decision is
what has to be revisited first: it would need a country beside the city, and a city column
that is free text again for everywhere the list does not cover. Adding that later is a
migration and an ADR; guessing at it now would mean shipping a nullable country nobody sets
and a constraint that does not constrain.

## ADR-0211 - A map fills the venue address in, and is never the thing that fills it

**Status:** rejected - 2026-09-08, ruled by the lead on #141. **The map is not being built**,
and nothing in this ADR is implemented.

The reasoning is scope, not merit. Every minimum delivery criterion is done; the map is in
neither the brief nor the bonus list; and week four is tests, error scenarios, polish and the
demo. A map is the one feature whose failure modes are all demo-visible and none of them ours -
a CSP line nobody added, a tile host having a bad afternoon, Nominatim rate-limiting the room's
shared IP on the third pin drop. Each of those is a grey rectangle on a screen somebody is
presenting, and that is not a risk worth taking in the last week to replace a field that works.

**Kept rather than deleted**, because the defect it was aimed at is still there: `Address` is
free text with nothing checking it, and the next person to notice that should find this answer
rather than start the question again. Two parts survive the rejection on their own merits, and
both are rulings here rather than open questions - **the province rule** below, which is the
right answer for any future source of a city value and not only for a map, and **the proxy
condition**, which is what a revisit inherits rather than something for it to re-decide.

### The problem, which is not prettiness

`Venue` is `Name`, `Address`, `City`, `Capacity`. Since ADR-0210 the city is one of the 81 and
has a foreign key; **`Address` is still free text with nothing checking it**, so a venue can be
created at "asdf, asdf" and nothing notices until somebody tries to drive there. A map is what
turns the last unverified field into one that came from a place that exists.

### Leaflet and OpenStreetMap, because nobody has to hold a key

Google Maps Platform needs an API key and a card on file even inside the free tier. This team
already knows what a per-person key does to a five-person project: `Ai:ApiKey` is personal, so
the assist buttons report themselves unavailable to whoever has not configured one (ADR-0010).
That is a sane answer for an optional assist and a bad one for the only way to enter an address.
Leaflet needs no key, and Nominatim's geocoding needs no key either - it asks for a real
User-Agent and rate limiting instead, which are things this codebase can honour.

### The province the geocoder returns is a suggestion, not an answer

This is the ruling the rest of the feature hung off, and it is the part that **outlives the
rejection**: it is about what may be written into `venues.city`, not about maps. Any future
source of a city value - an import, a bulk upload, a different geocoder - inherits it.

Reverse geocoding answers with whatever the data has: `İstanbul`, `Istanbul Province`,
`İstanbul İli`, or a region rather than a province. Only some of those are values
`venues.city` will accept, and it now has a foreign key that will refuse the rest.

**The geocoder's province is matched against the 81 by slug** (`TurkiyeProvinces.ToSlug`, the
same fold everything else uses). If it matches, the city field is filled in with the canonical
name. **If it does not match, the field is left empty and the person picks it.**

Never the nearest guess. A wrong province is invisible in a way an empty one is not: an empty
field is a question on the screen, and a wrong province is a venue that files itself under a
city nobody chose, in a column other screens now trust. The same reasoning as ADR-0210's
migration, which aborts on a value it cannot resolve rather than assigning the closest match.

The address text is treated the same way: it arrives **in** the box as a draft, and stays
editable. A geocoder's idea of an address is often not the one a person would write on an
invitation.

### The map is an assist, never the input

Tiles come from somebody else's server, Nominatim rate-limits, and an admin may be offline. In
every one of those cases the address field stays typeable and the form still saves.

This is rule 12's shape - "the assist failing does not stop the main flow" - and the same
decision ADR-0007 and ADR-0008 made for the description assist: a helper that can be down is
never allowed to become a precondition.

### Requests happen when the pin moves, not when a key is pressed

One geocode when the pin is dropped or dragged, and none while somebody types. Nominatim's
usage policy asks for it, and a keystroke-driven geocoder sends a request per character to a
free service somebody else pays for. It also means a person editing an address by hand is never
fighting a map that keeps overwriting them.

### What this needs that is not code

- **CSP.** Tiles are images loaded from a third-party host and have to be allowed explicitly; a
  map that renders grey because nobody added the line is the failure to expect. Geocoding does
  not appear here, because of the ruling below - proxied through our own backend, it is a
  same-origin XHR and needs no third-party allowance.
- **Nominatim is called from the backend, not from the browser.** Recorded as the ruling, so a
  revisit does not inherit browser-direct by default merely because the first draft leaned that
  way.

  **Not because of ADR-0009**, and the first draft of this ADR got that wrong. ADR-0009 is
  narrower than "third-party calls go through the backend" - it is *the prompt is built
  server-side and never accepted from the browser*, and its reasoning is our key and our bill.
  Neither carries here: Nominatim needs no key and charges nobody. Two reasons carry on their
  own merits instead, and they are the ones to keep:

  - **Nominatim's usage policy** asks for an identifying User-Agent and no more than one
    request per second. A browser can honestly promise neither - the User-Agent is the
    browser's own, and a limit spread across however many tabs are open is not a limit anyone
    is keeping. One server can keep both.
  - **A browser-direct call sends every admin's IP address to a third party** as a side effect
    of typing an address. Proxying makes that one server's address instead of one per person.
    That is a thing to decide deliberately rather than to acquire by default.

### Deliberately not decided here

**Whether the pin is stored.** Latitude and longitude on `venues` would be a migration and
would let a later screen show a map; storing only the resolved text keeps the schema as it is
and throws the precision away. Nothing in this ADR needs coordinates, so it does not ask for
them - and a nullable pair of columns nobody reads is worse than adding them when something
does. If they are wanted, that is its own issue and its own migration.

**Anything beyond the venue form.** No map on the event page, the ticket, or any
participant-facing screen; no "near me" search. Those are separate features that would each
have their own reasons.


### Amended 2026-09-09: the number is an ordinal, not a plate code (#179)

The first column of this list was called `plateCode` and documented as *"the official 1-81
numbering"*. **It is not.** The *Mevcut İller Listesi* is published alphabetically and numbered
as an index, and that index was read as a plate code when the data was transcribed.

They agree for the first four rows and diverge from Aksaray on, because the fourteen provinces
created after 1989 are appended at 68-81 on a car and interleaved alphabetically here:

| | this list | on a car |
| --- | --- | --- |
| Aksaray | 5 | 68 |
| Ankara | 7 | 06 |
| İstanbul | 40 | 34 |

Nothing was broken by it - the value is only ever used for a stable order - but it was
**rendered**, beside each province in the venue city picker, and a plate code is not an
internal identifier in Türkiye. *"40 İstanbul"* is a factual claim to anybody who reads it.

**The field is now `ordinal` everywhere** - the JSON key, `Province`, `City`, `CityDto`, the
`cities.ordinal` column and its check constraint - and the picker no longer shows it. A number
that means nothing to a reader is not worth the space, and the one that would mean something is
not in this repository.

**Giving it the real plate codes was the other option and was not taken.** It is the smaller
change and the more useful outcome, and it needs a source: the Ministry's alphabetical list is
what this repository has, and it does not carry plate codes. Transcribing eighty-one of them
from memory to fix a field whose fault is that it was transcribed carelessly would be the same
mistake with better intentions. Worth doing the moment somebody has the list; the shape is
ready for it, and `tools/provinces.mjs --check` would need its ordering assertion split in two
(names alphabetical, codes unique) rather than rewritten.

## ADR-0212 - An event carries two photographs, a cover and a poster, and both are required

**Status:** accepted

`Event.CoverImageUrl` and `Event.PosterImageUrl`, both `NOT NULL`, both `varchar(1000)`, both
on the list shape and the detail shape. `Event.ImageUrl` is renamed to `CoverImageUrl`.

Part of #194, where the photographs feature was decided. **That URLs are used rather than
uploads was settled there and is not re-opened here** - this is about what the two photographs
*are*.

### They are two photographs, not one photograph at two sizes

The cover is a wide banner across the top of the event page. The poster is portrait artwork
beside the description. A ticketing site uses both because they do different jobs: the banner
is the room the event is in, the poster is the thing you would put on a wall. One is not a
crop of the other, and an organizer who has both has two different files.

That is the whole reason there are two columns. If the poster were the cover at another size,
this would be one column and a rendering decision.

### Both are required

An event with no photograph is a hole in the catalogue: a card with an empty rectangle, next
to cards that have one. There is nothing to fall back to that is not either a placeholder
nobody chose or a layout that changes shape per row.

**The cost of deciding this now is zero, and it will never be zero again.** The events table
holds four rows on the machine this was written on and none in a fresh setup, so `NOT NULL`
here is a constraint on data that does not exist yet. The same decision next month is a
backfill, and a backfill for a required photograph is either a person visiting every event or
a placeholder written into a column that says it is the event's own picture.

The migration refuses rather than guesses, and that shape is load-bearing - see below.

### Rejected: one column plus a `type` discriminator

`event_images (event_id, type, url)` generalizes to a third photograph, a gallery, an ordering.
It also turns two scalar reads into a join on every list row and every card, makes "both are
required" a rule no constraint can state (a row is present or it is not; a *pair* is not
something `NOT NULL` can express), and buys flexibility for a feature nobody has asked for.
`event_required_fields` is the one table in this model with that shape, and it is that shape
because the set is genuinely open-ended. Two named photographs are not.

### Rejected: a nullable poster falling back to the cover

The smaller change, and the one that quietly loses the decision. A poster that falls back to
the cover means the two-column layout renders the same wide image twice, once squeezed into a
portrait slot - which looks like a bug, is reported as one, and is actually the design. It also
makes "both are required" untestable: every request is valid, so nothing tells an organizer
they have not finished.

Fallbacks are right where the missing thing is genuinely optional. This one is not.

### What follows from "required" that is not obvious

- **An update that blanks one is a `400`, not a silent null.** `NotEmpty` on both fields, on
  `CreateEventCommandValidator` and `UpdateEventCommandValidator`. The rules are separate, so a
  refusal names the photograph that is missing - "an image is required" on a form with two of
  them makes the organizer guess.
- **A whitespace-only URL is refused, not cleaned.** The handlers' `Cleaned()` turns a blank
  into `null`, which is right for an optional field and impossible for a required one.
  Measured, not assumed: FluentValidation's `NotEmpty` treats a whitespace-only string as
  empty, so a blank is refused at the validator and the handler's `Trimmed()` is never handed
  one.
- **Both are on the list shape as well as the detail shape.** They are scalar columns, so they
  cost no join per row - the reason `requiredAttendeeFields` is kept off the list does not
  apply. A card needs the cover; the poster rides along so the page the card opens does not
  read the row a second time.
- **A favourite is a card, so it gets the cover.** `FavouriteDto` keeps the field name it has;
  renaming another intern's wire contract is their call, not a side effect of this rename.
- **What a ticket shows is decided in ADR-0309's addendum (#198), not here.** The cover, for the
  same "recognised at a glance" reason ADR-0309 gave the photo panel its fixed wide/short shape.

### The migration refuses rather than guesses, and it is two migrations for that reason

`dotnet ef migrations add` scaffolded this as `DROP image_url` + `ADD cover_image_url`, and
filled `NOT NULL` with `defaultValue: ""`. Both are wrong in the way that only shows up on
somebody else's database:

- The drop-and-add is invisible where the column is empty and throws away every URL an
  organizer typed where it is not. `RenameColumn` keeps the data.
- `defaultValue: ""` is worse than failing. It satisfies the constraint while breaking the rule
  the constraint exists to state, and what reaches the page is an `img` with an empty `src` -
  a broken picture, on a database that reports itself healthy, with nothing to say who emptied
  it.

So `AddEventPhotographs` renames the cover and adds the poster nullable, and
`RequireEventPhotographs` refuses if any row lacks either, naming the events, then sets
`NOT NULL`. Same shape as ADR-0210's guard.

**They are two migrations because one could never be satisfied.** A single migration that adds
the poster column *and* demands a value in it asks for a value to be put somewhere that does
not exist until the migration runs, inside a transaction its own failure rolls back - a
refusal nobody can act on. Split, the refusal is actionable: the column is there, an `UPDATE`
fills it, migrating again succeeds. On an empty events table both run straight through, which
is the case #195 was written for.

## ADR-0213 - Event reminders are sent by a timer in the API process, claimed before they are sent

**Status:** accepted

The **Event reminder notifications** bonus (`ROADMAP.md`), claimed in #230. A ticket holder is
emailed before their event, through `IEmailSender` (ADR-0017) - the same interface the ticket
email (ADR-0308) and the approval email already use.

### What was decided with the product owner

- **24 hours before the start.** `EventReminderRules.DefaultLeadTime`, overridable as
  `EventReminders:LeadTime`.
- **A late buyer is reminded at once, not skipped.** The window stays open from 24 hours before
  until the start itself, so somebody who buys six hours before gets the reminder on the next
  look - even though their ticket email has only just arrived. The subject therefore says
  *starts Thu 8 Oct, 13:00*, never *tomorrow*.
- **Email only, no screen and no opt-out.**

### Who, and what they are told

Everybody who still holds a seat - an `Active` or `CheckedIn` ticket - at an event that is
still going ahead: `Published` or `RegistrationClosed`. A cancelled ticket is neither reminded
nor listed; a draft, a cancelled event and a completed one remind nobody.

**One email per account per event**, listing every ticket that account holds, and addressed to
the account - the shape ADR-0308 chose for a party of friends, for the reason it gave: a friend
has no account and no email on file (ADR-0019).

**The place reads as the event page shows it:** the venue, then its address. Not the address
and then `venues.city` as well - an address already ends in its province, and the first live
run printed *Pendik, İstanbul, İstanbul*. That run also found the body wrapped by hand in the
source, which broke *at Main Auditorium,* away from its own address; *When:* and *Where:* now
sit on lines of their own. Both are pinned in `EventReminderEmailTests`, and neither could have
been found without reading the `.eml` the running API wrote.

**The time is Türkiye time, as a fixed UTC+03:00.** Every venue is in one of the 81 provinces
(ADR-0210), so the event's own local time is Türkiye's, and Türkiye has had no daylight saving
since 2016. A fixed offset rather than `TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")`,
so the email cannot depend on whether a container image ships a tz database.

### Where it runs: a hosted service, not a separate process or a job library

`EventReminderWorker` is a `BackgroundService` in Infrastructure, registered with the rest of
`AddInfrastructure`. On a `PeriodicTimer` (`EventReminders:PollInterval`, five minutes) it
sends `SendDueEventRemindersCommand` in a scope of its own, and the handler decides everything.
It looks once as soon as the host starts, which is after `InitialiseDatabaseAsync` has
migrated. It is the first thing in the application that runs without a request.

**Rejected: Hangfire, Quartz or another scheduler library.** Each brings storage tables,
a dashboard and a dependency for one recurring task that needs none of them. A timer and a
query are enough when the query is the source of truth: nothing is scheduled per event, so
nothing needs cancelling when an event moves or is called off - the next look simply sees the
event as it now is.

**Rejected: a separate worker process or container.** It would need its own configuration, its
own Compose service and its own deployment, for a feature whose whole cost is one query every
five minutes.

A failing look is logged and the next tick tries again. An exception escaping a
`BackgroundService` stops the host by default, and a database that blinked must not take the
API down with it.

### At most once: the row is committed before the email is sent

`event_reminders` holds one row per `(event_id, user_id, event_start_date)`, with a unique
index on the three. For each account that is due, the handler adds the row, commits it, and
only then sends.

- **A process that dies between the commit and the send loses that one reminder.** The other
  order - send, then record - would send it again on every restart until the row finally
  landed. A reminder that never arrives costs little; the same one arriving three times makes
  every email from this address look like noise.
- **A send that fails is logged and not retried**, the line `ApproveEventCommandHandler` already
  draws: a notification failing cannot undo committed work, and one dead transport must not
  stop every other ticket holder from hearing about their event.
- **One commit per reminder, not one batch**, so a unique-index refusal costs only the reminder
  somebody else already claimed. That is also what makes two instances safe: only one insert
  can win, and the loser sends nothing. Compose runs one API today, so this is the backstop,
  not the everyday path - the handler's own "already sent" check is. Watched working against
  PostgreSQL with that check switched off (docs/TESTING.md): every claim was refused with
  `23505`, recognised, and skipped, and nothing was sent. **EF Core logs the refused insert at
  `fail:` before the handler catches it**, so a real race leaves two error lines per lost
  claim in the log. That is EF's own logging, not a failure of the look, and a single instance
  never takes this path.

**The start date is part of the key.** A Published event's dates can still be edited
(`EventRules.IsEditable`), and a reminder that said *Thursday at 13:00* is wrong once the event
moves to Saturday. The new start is a new key, so the moved event is reminded again when its
own window opens. A cancellation sends nothing - telling people an event is off is a different
email, and not this bonus.

### The query narrows, the rule decides

The events query uses only plain comparisons - two statuses and a date range - and
`EventReminderRules.IsDue` decides after the rows are materialised. The in-memory provider runs
any `Where` it is given (docs/TESTING.md), so a rule written into the query would pass the
handler tests whether or not PostgreSQL agreed with it.

## ADR-0214 - The production build links the stylesheet instead of inlining its critical half

**Status:** accepted

`angular.json`'s production configuration turns off `optimization.styles.inlineCritical`.

By default the production build inlines "critical" CSS into `index.html` and loads the full stylesheet
asynchronously (`media="print" onload`). To decide what counts as critical it matches every
selector against the static `index.html`, and in that file `<html>` has no `data-theme`
attribute. ADR-0301's inline script adds the attribute only when the page runs. So the inlined copy
kept `:root`'s light tokens and dropped both dark blocks: `:root[data-theme="dark"]`, and the one
under `prefers-color-scheme: dark`. The inline script set the attribute in time, but nothing in the
page yet said what dark looked like.

Measured on a production build, `/events` at 1280×800, three runs per case:
- **The flash.** A visitor with dark chosen, or with a dark OS and no choice, got a light first
  paint before the stylesheet arrived: 266 ms median (290 ms worst) at an emulated 1.6 Mbit/s /
  150 ms, and up to 73 ms with no throttling. Light visitors were unaffected.
- **With the stylesheet linked normally:** 0 ms in all 24 runs, across both themes, both theme
  sources and both network conditions.

**The cost.** The linked stylesheet blocks rendering, so the first paint of the empty background
waits for it:
- At 1.6 Mbit/s: 192-212 ms becomes 444-472 ms. Without throttling: 32-40 ms becomes 40-72 ms.
- First contentful paint does not move (about 2,340 ms at 1.6 Mbit/s, 84-124 ms without
  throttling), because the app draws nothing until its script has loaded, and that takes far longer
  than the 1.2 kB stylesheet.

What a visitor loses is a quarter of a second of empty page colour. For dark visitors that was the
wrong colour.

**The alternative, also measured.** Keep inlining and add a `<style>` to `index.html` that paints
dark theme's background colour under the same two selectors:
- It also measured 0 ms of the wrong theme, and it kept the early first paint (192-208 ms at
  1.6 Mbit/s).
- It was not taken, because it fixes the one colour it names and nothing else. The value is a second
  copy of `--colour-background` with nothing to keep the two in step. Every later theme-dependent
  rule that reaches the inlined half has the same gap, and one already does:
  - #243 puts the page photograph on `body` through a themed token.
  - With inlining, an explicit-dark visitor there downloads the light photo first (requested at
    194 ms, 50 kB).
  - With the stylesheet linked, only the dark photo was requested (a trial merge of #243 at
    1.6 Mbit/s).

If first paint on slow connections ever matters more than this, the way back is the alternative
above, written as tokens rather than one colour.

## ADR-0215 - The event list's city filter offers every province, and says so when one is empty

**Status:** accepted

Reverses the #177 narrowing: the filter used to offer only provinces with a published event
(`GET /api/events/cities`), specifically to avoid a dropdown of empty entries each answering an
empty page. Taken at the project lead's request (in conversation, not a linked issue - #177 is
a closed issue of Ziya's, whose own call the narrowing was), paired with the second half below
that was the actual objection to the wider list.

### 1. The filter now reads `GET /api/cities` - the same 81-province catalogue everywhere else

Not a new endpoint: `GET /api/cities` (ADR-0210, directly above) already existed and already
served the venue form. `CitiesApiService` was already written to be shared between "the venue
form and the event list's filter" (its own doc comment said so before this landed) - the event
list was simply the one caller still on the older, narrower endpoint.
`GetEventCitiesQuery`/`GetEventCitiesQueryHandler` and `EventsApiService.cities()` are left in
place rather than deleted: nothing else calls them today, but removing a working, tested
endpoint is a separate decision from switching one caller's data source, and this one does not
need it. Tracked as its own follow-up (#257) rather than done silently here.

### 2. An empty province says so by name, not with the generic "nothing matches" - but only when the city is the only thing narrowing the result

`eventList.empty` ("No events match what you are looking for.") was written for a search or a
price range coming up empty - both open-ended, both plausibly a typo. A picked city is neither:
it comes from the same fixed, complete list the dropdown offers, so "empty" and "not on offer
here" are the same fact for it in a way they are not for the others. `eventList.emptyInCity`
names the city directly ("No events in {city} right now.") - but only when nothing else is
narrowing the result (search empty, no category, no price bounds, no date, timeframe at its
Upcoming default). The first version of this named the city whenever one was chosen at all,
which review caught as a real bug: `?city=İstanbul&timeframe=Past` names İstanbul as having no
events while its two Published events sit one filter away, because the *timeframe* is what
emptied the page, not the city. The sentence is a claim about the province - it is only true
to make when the city is the only thing the answer could be blamed on.

This is what makes reversing #177 sound rather than just wider: the 77-or-so provinces with
nothing scheduled now say exactly that, instead of either disappearing from the list (the old
behaviour) or answering a page that reads like a broken search (what dropping the narrowing
alone would have produced) - and a province that genuinely does have events is never told
otherwise by a sentence that only checked one of the filters against it.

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

## ADR-0301 - Dark mode is three CSS selectors and one attribute, not a second stylesheet

**Status:** accepted

`styles.scss`'s `--colour-*` tokens (landed with #1) stay the light palette on bare `:root`. A
`prefers-color-scheme: dark` media query, guarded by `:not([data-theme="light"])`, redefines
them for a dark OS; an explicit `data-theme="dark"` attribute on `<html>` redefines them again,
so a visitor's own choice beats the OS in either direction. Both blocks `@include` one Sass
mixin holding the dark values, so they are written once.

`ThemeService` (`frontend/src/app/core/theme/theme.service.ts`) is the one thing that writes
the attribute, and mirrors two existing patterns rather than inventing a third: `AuthService`'s
signal-plus-`localStorage` shape (a try/catch-guarded module-level read function seeds the
signal, writes happen synchronously inside the mutator, no `effect()`), and
`EventHubService`'s `DestroyRef` cleanup for a `providedIn: 'root'` service that registers a
listener (`matchMedia`'s `change` event here) - without it, `TestBed` recreating the root
injector per test would pile up listeners on the same shared `MediaQueryList` across the suite.

**Why an inline script in `index.html` too.** `ThemeService` cannot run before Angular
bootstraps, so a returning visitor with an explicit choice would see the light theme flash for
a moment before the app loads and corrects it. A tiny inline script, first in `<head>` before
the CLI's own stylesheet link, reads the same `localStorage` key and sets the same attribute
immediately. It necessarily duplicates the key and the valid-value check - `index.html` cannot
import a TypeScript module before bootstrap - the two are cross-referenced by comment so they
do not drift silently. This repo has no CSP today, so an un-nonced inline script is
unconstrained; if one is ever added, this is the line that breaks first.

**Three new token pairs** (`--colour-border-strong`, `--colour-neutral`/`-surface`,
`--colour-info`/`-surface`) were added to the light palette too, for three semantic roles that
existed only as hardcoded hex in my own ticket screens with no token to reuse - a hover border,
a neutral/cancelled status pill, and an info/checked-in status pill.

**Scope is deliberately bounded to Intern 3's own files, plus the shared shell.** Every
hardcoded hex in `my-tickets-page.scss`, `register-button.scss` and `ticket-detail-page.scss`
now reads from a token (this also de-duplicated three copy-pasted color pairs between the
first and third file). `app.scss`'s header border was switched to `var(--colour-border)` too,
since the toggle button lives in that exact rule. Nothing outside Intern 3's module was
touched.

Most of the rest of the app re-themes for free, and is worth stating precisely rather than
assumed: `event-status-badge.scss`, `event-detail.scss`, `event-list.scss` and
`organizer-events.scss` (Intern 2) all already write every color as `var(--colour-*,
#literal)` - the literal is a CSS fallback for a custom property that is never actually
undefined, not a live value, so all four adapt correctly without any change here. Grepped for
standalone hex (a literal color *not* wrapped in that fallback pattern) across every `.scss`
file in the app to be sure, rather than trust a first read: exactly two files have any -
`star-rating.scss` (Intern 5, the star colors) and `organizer-feedback-panel.scss` (Intern 5,
one `#f5a623` rating-bar fill, the same gold as the star). Both stay light-colored on a dark
page; nothing else in the app does. Rebuilding another intern's module to close this is exactly
what `docs/TEAM_SYNC.md` asks this team not to do (see ADR-0203's same reasoning about
`IVenueScheduleLock`) - whoever owns each file is free to swap the two remaining literals for
tokens whenever they next touch it.

> **Closed.** Both files moved onto the tokens in the review of this pull request. The star
> colours now read `--colour-border-strong` and a new `--colour-rating`, and the rating bar
> reads `--colour-rating` too. That token deliberately has no dark value: amber carries on
> both grounds, and it was the unfilled star behind it that needed to move. The paragraph
> above is kept as written because it was accurate, and because naming the exception is what
> got it fixed.

**Dark values, hand-checked against WCAG contrast thresholds**: body text on background ~15:1
(4.5:1 required), muted text on surface ~6.5:1 (4.5:1), primary-button text on
`--colour-primary` ~4.55:1 (4.5:1), `--colour-border-strong` hover border on surface ~3.4:1
(3:1, non-text UI), every `*-surface`/text pair 5-6.5:1 (4.5:1). `--colour-primary-dark` is
deliberately *lighter* than `--colour-primary` in the dark palette, the opposite of the light
one - on a dark ground a hover state has to brighten toward the surface to stay visible, not
darken toward it.

## ADR-0302 - The waitlist promotion takes the same lock capacity does, not a new one

**Status:** superseded by ADR-0314, removed

Joining a waitlist has nothing to serialize: `ux_waitlist_entries_event_user` backstops the
duplicate-join race the same way every other unique-index-backstopped check in this app does,
and the "position" a joiner is shown is a live read, not a value anything's correctness
depends on - a stale read is briefly behind and self-corrects on the next load. So
`JoinWaitlistCommandHandler` takes no `IRowLock`.

**Promoting on cancel is different, and reuses `IRowLock.OnEventAsync` (ADR-0300) rather than
inventing a second lock.** `CancelTicketCommandHandler` had no row lock before this - it relied
entirely on `Ticket.Version`/`xmin` against a racing check-in, which is a single-row concern
and still is. What changed is that cancelling now also decides *who gets promoted*, and that
decision reads a second table (`WaitlistEntries`) that has no row of its own to lock. The event
row is what the promotion actually contends on - the same reasoning ADR-0300 already made for
capacity - so this reuses that exact lock rather than adding a new lockable resource for a
question that is really the same question asked at a different moment: "who may act on this
event's capacity right now."

**The race, measured rather than assumed.** Two participants waitlisted for a one-seat-short
event, two of its tickets cancelled at the same instant (`&`/`wait`'d curl, same shape as
ADR-0300's own verification):

| | With the lock | Without it |
| --- | --- | --- |
| Both cancels | `204`, `204` | `204`, **`409`** |
| Promoted | both waiters, one ticket each | **one** waiter promoted twice; the 409'd cancel rolled back entirely - its own ticket stayed `Active`, uncancelled |
| Second waiter | promoted | **stuck on the waitlist**, nobody promotes them until someone else cancels |

Without the lock this is worse than a skipped waiter: both requests read the same "oldest
entry" under READ COMMITTED before either committed, both tried to insert a ticket for that
same participant, and the second one lost to `ux_tickets_event_user_active` - which fails that
request's entire `SaveChangesAsync` as one unit, so the participant who asked to cancel their
*own* ticket got a `409` and kept a ticket they no longer wanted. With the lock, the timing
shows the serialization directly: one request's cancel visibly waited (~2s) behind the other's
transaction rather than running concurrently, and both resolved cleanly.

**Ownership and status checks stay above the lock, unlocked.** Whether the caller owns the
ticket and whether it can still be cancelled are single-row questions the existing `xmin` check
already answers correctly with or without a transaction around it - wrapping the whole
operation in one lock only adds that a failed `xmin` check now rolls the promotion back with
it, rather than leaving a promoted ticket for a seat that turned out not to be free.

**`TicketIssuer`** (`Application/Features/Tickets/Common/TicketIssuer.cs`) is where the
ticket-number-retry-and-QR-token logic that used to live inline in
`RegisterForEventCommandHandler` now lives, as an `internal static class` taking
`IApplicationDbContext` as an explicit parameter - the same shape as
`CheckIn/Common/EventDashboardComposer.cs`, not a DI-registered service (nothing in this
codebase registers a "shared logic" class that way). Both the registration path and the
promotion path call it, so a future change to how ticket numbers are drawn cannot update one
and silently miss the other.

**The promotion also checks `EventRules.IsRegistrationOpen`, caught in review before this
merged.** The first version took the capacity lock and reused `TicketIssuer` correctly, but
never loaded the event at all - it promoted the oldest waiter into whatever the event's current
state was. `JoinWaitlistCommandHandler` refuses a join once registration closes, so the front
door was guarded; the promotion, which hands out the same kind of `Active` ticket through a
different door, was not. Reproduced against the running API: capacity-1 event, one participant
registered and one waitlisted, the organizer completes the event, the ticket holder cancels -
the waiter was promoted into a `Completed` event with an `Active` ticket for it, which then
satisfied `FeedbackRules.HasAttendingTicket` and let them submit a review for an event they were
never registered to attend. `Completed` is only the loudest failure; the same gap promotes into
`Cancelled` and `RegistrationClosed` events too, and into a `Published` one whose
`registrationEndDate` has simply passed.

Fixed by loading the event inside the lock already held and gating the promotion on the same
`IsRegistrationOpen` check registration itself makes - the seat still comes back either way;
what changes is only whether anyone is handed it. Verified both directions against the running
API: cancelling while the event is still open still promotes the oldest waiter (unchanged);
cancelling after the organizer completes it now leaves the waitlist entry untouched and issues
no ticket, and the same participant's feedback attempt on that event correctly comes back `403`.

## ADR-0303 - Attendee export is CSV with a BOM, not a real spreadsheet file

**Status:** accepted

The bonus list names "CSV/Excel export of attendees." Read as CSV-with-a-UTF-8-BOM: it opens
correctly in Excel, Google Sheets and Numbers with the right columns and no mangled non-ASCII
names, and needs nothing beyond `System.Text`. A real `.xlsx` writer (ClosedXML, EPPlus) would
be the first third-party dependency this feature needs, a new `Directory.Packages.props` entry
under this repo's central package management, and - going by ADR-0002's own MediatR discussion
- a licence question, for a feature nobody asked for by that specific format. If a real
spreadsheet ever becomes a requirement rather than a nice-to-have, this ADR is where that
tradeoff gets reopened.

**`AttendeeCsvFormatter`** (`Application/Features/Tickets/Common/`) is an `internal static
class`, not a DI-registered service - the same shape as `EventDashboardComposer`, not
`IQrCodeGenerator`. The difference is real, not stylistic: `IQrCodeGenerator` wraps an actual
NuGet package and belongs in `Infrastructure` for exactly that reason; CSV escaping here is
`System.Text` string formatting with nothing to wrap. It has no test file of its own either,
matching `EventDashboardComposer`'s own precedent (no direct test exists for it) - both are
exercised through the handler that calls them rather than a dedicated internal-visibility seam,
since this project has no `InternalsVisibleTo` from `Application` into `Tests` (only
`Infrastructure` has one) and adding one for a single bonus-feature helper felt like more
surface than the feature earns. The escaping algorithm - the one part of this feature that is a
real algorithm - is covered by `GetEventAttendeesExportQueryHandlerTests`'s
`Quotes_a_name_that_would_otherwise_break_the_csv`, which forces a comma and an embedded quote
through a real attendee row rather than calling the formatter directly.

**Cancelled tickets stay in the export**, distinguished by the `Status` column rather than
filtered out. An organizer asking "who was on my list" wants the full record, including
whoever changed their mind - the CSV is a report, not a current-roster query.

**`AttendeesController`, not `TicketsController`.** `TicketsController` carries a class-level
`[Authorize(Roles = Roles.Participant)]`; ASP.NET Core ANDs a class-level and method-level
`[Authorize]` together rather than treating the method's roles as an override, and `UserRole` is
a single value per account, so an organizer-only action there would lock out every organizer,
including the one who owns the event. New controller, same reasoning
`EventDashboardController`'s own doc comment already states for the same problem shape.
Ownership reuses **Rule 11** (`EventRules.CanBeManagedBy`) exactly as
`GetEventFeedbacksQueryHandler` already does - no new domain rule.

**`Content-Disposition` needed an explicit CORS exposed-header entry.** It is not one of the
handful of response headers a browser exposes to script by default, so
`response.headers.get('Content-Disposition')` on the frontend silently returned `null` until
`Program.cs`'s `AngularCorsPolicy` added `.WithExposedHeaders("Content-Disposition")` - found
during design review, not after shipping, but exactly the kind of gap that only shows up once
frontend and backend are both in the picture, since each half looks correct in isolation.

**Blob-mode error responses need their own parsing on the frontend.** `responseType: 'blob'` is
new to this codebase - no existing service had used it before this feature, because no existing
endpoint returns a file. The gotcha: a non-2xx response's body still arrives as a `Blob`, not a
parsed `ProblemDetails` object, even though the server wrote `application/problem+json` for
every 403/404 the same as any other endpoint. `AttendeeExportApiService` reads the blob's text
and parses it by hand for `.detail`, falling back to a generic message if that fails.

## ADR-0304 - The organizer report reuses the dashboard's occupancy formula, weights both aggregates by size rather than by event, and drops Drafts from the occupancy figure

**Status:** accepted

**Occupancy is `checkedIn / Capacity`, the same formula `EventDashboardComposer` already uses
for one event - a door check-in rate, not seats currently held.** Worth stating plainly because
it would have been easy to write `(Active + CheckedIn) / Capacity` instead, since
`TicketRules.OccupiesSeat` (which does mean that) is right there and already used to compute
`TicketsIssued` on the same row. Using anything other than the dashboard's own formula here
would mean this report and `GET /api/events/{id}/dashboard` disagree about the same event's
occupancy - two numbers claiming to answer the same question differently is worse than either
number being simple.

**`OverallOccupancyRatePercentage` only counts events that have left `Draft`, and is weighted
by seat count, not averaged by event.** A Draft has never opened for registration, so it
always sits at 0% occupancy for a reason that has nothing to do with how the organizer's
events actually perform - including it would just drag the figure down for every organizer
who has an event still being written. It still appears in the `Events` list with its own
(zero) row; only the aggregate figure excludes it.

**Corrected after merge, caught in review (#56): the field shipped as an unweighted
`Average()` of each qualifying event's own row.** A 4-seat event and a 200-seat event got an
equal vote - exactly the mistake the rating below was written to avoid, just not carried over
to this figure. Fixed to the same shape: the checked-in count and the capacity of every
qualifying event summed first, divided once, not a mean of percentages. Renamed from
`AverageOccupancyRatePercentage`, because a ratio of two totals is not an average of anything
and the old name claimed otherwise.

**`TotalCapacity` - the same counted denominator, not every event's - is on the response too**,
added in the same fix (also from #56's review): the whole reason the original bug went
unnoticed at merge is that nothing on the payload let a caller check
`overallOccupancyRatePercentage` against anything else. `100 * totalCheckedIn / totalCapacity`
now reproduces it.

**Known gap, tracked rather than fixed here: `PendingApproval` (ADR-0016, landing in #58) is
not yet excluded from `TotalCapacity`/`OverallOccupancyRatePercentage`.** It cannot be - the
status does not exist on this branch. A submitted-for-approval event has never had the chance
to sell a seat either, for exactly the reason `Draft` is excluded, so it belongs in the same
exclusion once #58 lands. Whichever of #57 or #58 merges second carries the one-line fix.

**`AverageRating` is weighted by review, not averaged by event.** `sum of every individual
rating across every one of the organizer's events / total review count` - not the mean of each
event's own average. An event with 200 reviews and one with 2 do not get an equal vote; the
weighted figure is what `GetEventFeedbackSummaryStatsQueryHandler` already computes within one
event, extended across many.

**Both cross-event aggregates are guarded against dividing by zero** - an organizer with no
qualifying events gets `0d` for occupancy, and one with no feedback anywhere gets `null` for
rating, rather than either crashing or claiming a number that is not true. `System.Text.Json`
throws on `NaN` by default, and both are real `0/0` cases for a brand-new organizer, not edge
cases invented for completeness. The totals' `AverageRating` originally defaulted to `0d` here
too - also caught in #56, since a `0` reads as a genuine one-star average rather than "nobody
has rated anything yet," the exact distinction the row-level field already got right. It is
now `double?`, matching the row.

**Three database round trips, not one per event** - the organizer's events, then one grouped
query each for ticket-status buckets and feedback buckets, both filtered by
`eventIds.Contains(...)` and folded together in memory. An organizer with zero events short-
circuits before the second and third queries fire at all.

**New `OrganizerReportsController`, not an action on `EventsController`** - the same "avoid
colliding with another intern's controller" reasoning `EventDashboardController`'s own doc
comment already states, applied again to keep Intern 2's file untouched.

**The per-event table shows the rating as plain text, not a `<app-star-rating>` per row.** The
aggregate widget above the table reuses `organizer-feedback-panel.html`'s star-and-average
pattern near verbatim, but a table already dense with seven columns per event does not need a
star icon repeated down a column - a number reads faster there, and "No reviews yet" in place
of a rating is clearer in text than an empty star row would be.

## ADR-0305 - The ticket page plays a one-off, category-themed burst as it reveals, not a curtain in front of it

**Status:** accepted

A personal addition to the ticket screen, not a brief requirement or a queued bonus - a
category-themed flourish (`TicketIntro`) on the moment a ticket appears. Worth an ADR anyway,
because it went through two real designs and both are worth understanding, not just the second
one.

**The first version blocked the ticket behind a five-second scene, skippable on request. It
read as a loading screen, and it was replaced on that feedback rather than tuned.** Three
standing figures, a caption, a progress bar and the ticket itself hidden until the bar finished
or the viewer clicked past it - every element of that design says "wait," which is exactly the
wrong message for a screen whose entire job is to get out of the way of a QR code someone may
be holding up at a door. The fix was not a shorter timer or a louder skip button. It was
removing the idea that the ticket is ever something to wait for.

**What ships now: the ticket renders immediately, in full, every time - the QR code, the title,
all of it - and `TicketIntro` plays over it as an overlay, never in front of it.** Two bursts of
small category-themed particles fire in from the left and right edges of the ticket, scatter
outward, and fade - about a second, once, with nothing to skip because nothing is blocking
anything. `TicketDetailPage` has no timer left to own: `TicketIntro` is a template child of
`ticket()`, so a fresh ticket load - a different id, or this one reloading - tears down and
recreates it the same way the rest of the page's content already gets recreated, and a freshly
mounted element is what makes its CSS animation play from the start rather than needing
anything to be told to.

**Category is free text an organizer types (`docs/API_CONTRACTS.md`), not a closed enum, so the
scene picker matches on what the name *contains*, case-insensitively, rather than an exact
list.** `sceneFor` in `ticket-intro.scenes.ts` is unchanged from the first version and still
correct for the second: "Live Music" and "Music" both need to land on the same scene, and a
category nobody wrote a scene for (today: anything that is not music, theatre, sports, business
or software) still gets one - `celebration` is the fallback, not a blank space where a burst
should be. Only Business, Music, Software and Sports exist in the seed data today; Theatre has
a scene ready for the day someone creates that category.

**The particles are simple geometric SVG shapes, not detailed illustration** - the same
register the rest of the app already draws its own icons in (the header logo, the star rating,
the sign-in password toggle, the sun and moon), carried over from the first version because the
reasoning did not change with the mechanism. Four particles per side, one keyframe with four
fixed trajectories read via CSS custom properties, and the right-hand burst is the left-hand
one's container mirrored with `scaleX(-1)` rather than a second set of trajectories typed out -
a real burst scatters in more than one direction, and this gets that from one definition instead
of two.

**Per-scene colours are still local CSS custom properties on the scene's own class**
(`.ticket-intro--music { --intro-accent: ...; }`), for the same reason `docs/TEAM_SYNC.md`'s
**Theme colours** rule gives the shared palette its own tokens: these colours belong to one
illustration and are never reused anywhere else, so they get their own scope rather than
pretending to be reusable tokens or being typed out six times each.

**`prefers-reduced-motion: reduce` still kills every animation under `.ticket-intro`
unconditionally** - a real bug in the first version's version of this exact kill switch (three
of six scenes kept animating, caught in review by reading real `getComputedStyle` values,
because a scene-scoped selector's specificity beat a plain-class list regardless of source
order) is why this one is `.ticket-intro, .ticket-intro *, .ticket-intro *::before,
.ticket-intro *::after { animation: none !important; }` rather than an enumerated list, carried
over unchanged into the redesign along with the lesson it came from. Confirmed again on the new
markup: all six scenes silent under `reduce`, all six still firing normally with no preference
set. Losing the animation costs nothing structural now either way - the ticket was never behind
it.

**History, kept rather than edited away**: the first version was rebased through a genuine,
good-faith collision with #65 (the ticket screen's redesign) after both landed the same day,
each adding a field to `TicketDetailsDto` in the same place and #65 restructuring the exact
template this sat in front of - full account of that merge stood here and still applies to
where `TicketIntro` sits in the template today. What no longer applies, because the mechanism
it described is gone: the five-second timer's staleness guard, and the skip button's behaviour.
Both are removed from the code along with the paragraphs that only made sense next to them.

### Update: the scene now covers the page, gained atmosphere, and lost its human figures

The burst alone still read as thin once it was live - the request that followed asked for
something closer to a scene, across the *page*, not confined to the narrow box the ticket card
itself occupies. The ticket stays exactly as untouched as the first redesign left it - this is
still an overlay, never a curtain - but the overlay itself changed shape, twice, over several
rounds of live feedback against real screenshots. What follows is the final shape, and a short
account of the one part that was tried and deliberately taken back out.

**`.ticket-intro` moved from `position: absolute` (scoped to `.ticket-detail__stage`, i.e. the
ticket's own width) to `position: fixed; inset: 0; z-index: -1`.** It now covers the browser
viewport, not the card. `z-index: -1` is what keeps the stub on top without the stub needing a
`z-index` of its own - a plain, non-positioned element in the same stacking context paints over
a negative-`z-index` one regardless of source order. The burst's origin points (`left/right:
0.5rem`) are unchanged in the stylesheet, but now read as the edges of the *screen* rather than
the edges of the card, which is closer to what "bursting from the sides" meant in the first
place.

**A dark, radial backdrop and a starfield sit behind everything else**, both `color-mix`ed from
the scene's own `--intro-accent` (backdrop) or a fixed layer of small `radial-gradient` dots
(stars) rather than any image asset - there is no image or video generation available in this
pipeline, only CSS and SVG, and every visual decision from here on works inside that limit
rather than pretending otherwise.

**The fireworks are a real, looping display, not one small corner spark.** Seven origins
scattered across the sky, each the same shape reused - a rocket trail that rises, a flash, and
twelve streaks radiating from it at fixed angles (`--angle`, 0 through 330 degrees) - rather than
seven different drawings. All three pieces share one 2.2s cycle and repeat forever with
deliberately uneven delays (0s, 0.35s, 0.6s...) so the seven loops drift instead of ever firing
in lockstep. Both the cycle length and the streak/flash size were tuned twice after live
review (`faster and bigger`) - shortening the cycle and lengthening the streaks together is
what "faster, bigger explosions" actually meant, not two independent settings.

**Two scenes were added - `outdoors` and `travel`** - matching on `camp`/`hik`/`outdoor`/`nature`
and `travel`/`tour`/`trip` in `sceneFor`. Not required by anything already decided; added because
the request named them specifically (a camping group, a touring group) and the fallback
(`celebration`) would have underserved a category that specific if an organizer ever creates one.

**Each scene gets one small prop plus, for `outdoors`, a proper environment**: spotlight beams,
a curtain, a running track, a rising bar chart, the code-bracket glyph the burst already draws
for `software`, a hot air balloon, a disco ball - and for the campsite specifically, a
two-faced (light/dark) tent SVG with a real door cut into it and guy-lines, a campfire with a
fish grilling on a skewer, a row of pine silhouettes, a moon, a warm flickering firelight glow
pooling on the ground, and two soft smoke wisps drifting up from the flame. The environment
pieces exist because "make it feel like a real place" and "trees in the back" were both asked
for directly, once the props alone had been judged too sparse to read as a place rather than a
handful of floating icons.

**A cast of three reused stick figures was built, then removed again, on direct instruction -
this is worth writing down honestly rather than editing out.** The figures were one shared SVG
(a head, a filled torso, four limbs) reused per scene via CSS rotation, the same
reuse-over-duplication instinct as the burst's own left/right mirror. Feedback over several
rounds asked for them to be bigger, then solid rather than wireframe, then posed more legibly,
and finally for something closer to the visual quality of a real photo or video reference. That
last bar is not one flat SVG shapes can clear, and the honest answer was given rather than
another round of re-skinning the same figure: this pipeline has no image or video generation,
only hand-written CSS and SVG, and no amount of tuning closes that gap. The instruction that
followed was direct - remove the human figures - and a large, single category icon (the same
icon register the small burst particles already use, just big enough to be the scene's own
focal point) took their place instead. The per-scene props were never in question and are
unchanged by this.

**A real bug, caught only by looking at it, not by the suite**: the hot air balloon's envelope
and basket are plain `<span>`s with `width`/`height` set in CSS - and inline elements ignore
both, so they rendered as nothing until `display: block` was added. Every other prop happened to
be `position: absolute` or `position: fixed`, which computes as block-level regardless of the
element's own `display` and hid the same mistake from being visible anywhere else. `jsdom`
doesn't apply layout, so no unit test could have caught this either way - it only showed up in a
real browser screenshot. Worth remembering next time a prop is a plain `<span>`: give it a
`display` explicitly, or position it, and don't assume the other one buys you the first for
free.

### Update: reduced motion left debris, light theme lost its own background underneath

Caught in review (PR #85 at `909f99c`), three real bugs the suite could not have caught - `jsdom`
has no layout engine and no media queries, which is exactly why all three needed a real browser
to find.

**`prefers-reduced-motion: reduce` stopped every animation but hid nothing.**
`animation: none !important` freezes an element exactly where its own, non-animated style
already puts it. The firework streaks, the flash, and props like the music scene's spotlight
cones are fully opaque and untransformed at rest by design - their hidden state was always the
animation's first keyframe, not their base style - so freezing them left static coloured bars
and cones on screen instead of nothing. `.ticket-intro { display: none }` under the reduce query
replaces the kill switch: it removes the whole overlay outright rather than requiring every
current and future prop's resting state to be individually audited for what it looks like
frozen.

**The full-viewport backdrop swallowed the page's own background, and two controls fell below
WCAG AA in light theme against it**: `← My tickets` measured 5.41:1 on the ordinary page
background and 3.38:1 on the scene, `Cancel ticket` 5.11:1 against 3.58:1 - both normal-size
text, so both need 4.5:1 and both missed it. Dark theme was already fine (7.12:1 / 5.36:1)
because the page was already dark and the scene changes it little. Fixed by giving both controls
their own opaque `--colour-surface` plate rather than pulling the scene's reach in - the
full-page scene stays exactly the deliberate choice described above; only the two controls that
must read correctly regardless of what is playing behind them changed.

**The docblock on `TicketIntro` still described the first design** - "a CSS animation with
nothing looping is the whole lifecycle" was true before the fireworks became a real, looping
display, and is not any more. Corrected there; this ADR's own Update heading above already had
the looping design right and needed no change.

Verified live in a real browser, both themes: `prefers-reduced-motion: reduce` now renders the
plain ticket with nothing left over from the scene, and `← My tickets` / `Cancel ticket` stay
legible with the scene playing behind them in both themes.

### Update: a real video replaces the hand-drawn scene, one per category

The hand-drawn CSS/SVG scene reached the limit the previous Update already named honestly -
"this pipeline has no image or video generation, only hand-written CSS and SVG" - and stayed
there until real footage became available. `TicketIntro` now plays a looping `<video>` full
viewport, the same `position: fixed; inset: 0; z-index: -1` box the scene occupied, with the
same category-tinted scrim over it; the ticket itself is exactly as untouched as it always was.

**One clip per category the product ships, keyed by slug (ADR-0208) - not one shared file.**
`ticket-intro.videos.ts`'s `videoFor` mirrors `sceneFor`'s own split exactly: a category that
carries a slug gets `ticket-reveal-{slug}.mp4`, one of ten, because the slug is what survives
translation and renaming and a video file has to be pinned to something that does. A category
with no slug - an Admin-typed one, or one of the three founding rows (Business, Music, Software)
that predate the shipped vocabulary - falls back to matching the name against the same keywords
`sceneFor`'s own legacy path already uses, landing on one of three older clips kept specifically
for this. Anything neither reaches plays no video at all rather than a guessed one: `TicketIntro`
renders only the tinted overlay, the same way it already does nothing under
`prefers-reduced-motion` - guessing which of ten-plus-three clips "feels generic" for a category
nobody made one for is a worse default than showing none.

**The founding three are not a theoretical case.** Measured against the seeded database: of
nine real tickets on `develop` at the time this landed, only one (`Sports`) carried a shipped
slug - the rest were `Software`, `Music` and `Business`, all pre-dating ADR-0208's migration.
Shipping the slug-keyed map alone and calling it done would have shown most real tickets no
video at all; the name-matched fallback for exactly those three rows is what makes this correct
today rather than only once every event gets recreated under the new vocabulary.

**Every clip re-encoded before it reached the repository.** The footage arrived at 4K/60fps in
several cases, one of them 580 MB for a single sixty-second loop - thirteen files, 805 MB
total, none of it fit for a page that autoplays one on load. Re-encoded with `ffmpeg`
(`-vf scale=1280:720 -c:v libx264 -crf 23 -maxrate 2500k -bufsize 5000k -an -movflags
+faststart`): 1280×720 is plenty for an element permanently behind a dark scrim and a ticket
card, the audio track was always muted so it cost nothing to drop, and `+faststart` moves the
moov atom so playback can start before the file finishes downloading. 805 MB became 51 MB - the
largest single file (a sixty-second 4K source) fell from 580 MB to 18 MB. `nature-walk` was
then trimmed from a sixty-second loop to twenty-five - long enough to still read as real
footage rather than a two-second gif, and the only one of the thirteen that was a full-length
source rather than an already-short clip - dropping the set to 39 MB total, its own file from
18 MB to 6 MB.

**These become permanent bytes in git history, and that was weighed, not overlooked.** Once
this merges, every clone, every fresh CI checkout and every worktree pays that ~39 MB forever -
history is append-only in practice, and getting it back out means a rewrite across five
people's clones. Git LFS was the alternative considered: it would keep the working tree the
same size while storing the actual bytes elsewhere, at the cost of every contributor installing
the LFS extension, `git clone` no longer being sufficient on its own, and GitHub's LFS bandwidth
being metered even on a repository that is otherwise free. For a five-person coursework repo
already on the free tier, that setup cost outweighs 39 MB - a number closer to one node_modules
install than to a real repository problem. `*.mp4 binary` in `.gitattributes` (matching the
existing png/jpg/ico/pdf entries) is the only thing this needed: it stops line-ending
conversion from corrupting the binary, and is not LFS or a partial measure toward it.

**Data Saver is honoured, not only reduced motion.** This is the one screen in the product
opened at a door, on whatever connection a participant has left, because it is where the QR
code lives - the worst possible place to start an unconditional multi-megabyte fetch. The
`prefersReducedMotion` read-once pattern already existed for exactly this shape of problem, so
`prefersReducedData` (`navigator.connection?.saveData`) sits beside it rather than introducing
a new one: `<video>` is never created under either signal, so nothing is fetched, only the
tinted overlay renders, and a browser that cannot report the Network Information API at all
(Safari, Firefox) fails open rather than guessing.

**Verified against the real API, not only the component's own spec.** A temporary event on the
`concert` category, a real registration, the ticket read back over HTTP: `eventCategorySlug`
came back `"concert"`, and the ten-and-three clip lookup was confirmed against the actual seeded
tickets named above rather than only against fixture data. Mutation-checked twice - forcing
`videoFor` to always return the `stand-up` clip turns the "plays each shipped category its own
clip" and "not the translated name" assertions red; blanking the `music`/`concert` keyword pair
turns the founding-category fallback tests red - both reverted after.

## ADR-0306 - Attendee details live as columns on the ticket, and the ten-ticket cap is counted inside the capacity lock

**Status:** accepted

Issue #78, completing the two things ADR-0019 left as this module's own call: how attendee
details are stored, and what replaces Rule 5 now that one account may hold several tickets
for the same event.

### Columns on `Ticket`, not a child table

Six nullable columns - `attendee_first_name`, `attendee_surname`, `attendee_date_of_birth`,
`attendee_gender`, `attendee_nationality`, `attendee_id_number` - added directly to
`tickets`, not a satellite table joined in.

`event_required_fields` (ADR-0019 §1, #77) is a child table for a real reason: an event's
required-field set is a variable-sized selection from a fixed vocabulary, and "add a
seventh field" needs to be a row rather than a migration on a wide table. An attendee
snapshot has no such shape - it is exactly six fields, always, once per ticket, never
repeated. There is already a precedent for a single nullable column added directly for a
narrower reason (`events.rejection_reason`), and a 1:1 satellite table here would only be
indirection: every read site (the registration response, the ticket detail page, My tickets,
the CSV export, the dashboard's distribution source) would join for data that is
semantically part of the ticket row itself.

**All six are nullable regardless of which entity shape won.** `event_required_fields` says
which fields an event asked for, but that is not known at the `Ticket` layer, and #77's own
field set may not exist for an event created before it did. A column has no way to say "not
applicable to this ticket" other than null, so nullability was never the design question -
only where the columns lived was.

**`attendee_date_of_birth` is a `DateOnly`, not a `DateTimeOffset`.** ADR-0004 mandates
`DateTimeOffset` for an *instant*; a birth date was never one - it is the reason ADR-0019 §3
exists at all ("date of birth, not age"). `DateOnly` maps to PostgreSQL's `date` natively and
cannot carry the timezone-ambiguity problem ADR-0004 guards against, because there is no time
component to be ambiguous. The first `DateOnly` in this codebase; noted here so it reads as a
deliberate fit rather than an oversight.

**`attendee_gender` and `attendee_nationality` match `AttendeeDistributionAggregator`'s own
vocabulary character for character** - `Female`/`Male`/`PreferNotToSay`, and `UnitedKingdom`/
`Turkiye`/`Deutschland`/`Russia`/`Italia`/`Other` (native spelling, matching the aggregator's
own constants, not the English "Germany"/"Italy" a first draft of this enum used). The
aggregator string-matches an unrecognised value into "Other" or "prefer not to say" rather
than erroring, which is exactly the kind of mismatch that goes undetected until a real German
attendee's chart entry quietly lands in the wrong slice - caught here by reading
`AttendeeDistributionAggregator.cs` directly rather than re-deriving the vocabulary from
ADR-0019's prose a second time. There is no "Other" gender for the same reason: the
aggregator has never had a bucket for one.

### The ten-ticket cap is counted inside the same row lock capacity already uses

Rule 5 was "no second registration for the same event," guaranteed by a partial *unique*
index, `ux_tickets_event_user_active`. Registering friends replaces it with "at most ten,"
which a unique index structurally cannot express - a unique index enforces *one*, not *ten*.

**The count lives inside `IRowLock.OnEventAsync` (ADR-0300), the same lock Rule 4 already
takes on the same row for the same reason - not a second mechanism beside it.** This is not a
new instinct: Rule 4 (capacity) is guaranteed exactly this way already, by the lock alone,
with no separate database constraint behind it (`docs/BUSINESS_RULES.md`'s own table says so).
ADR-0011 ("rules that can be raced are enforced twice") is satisfied the same way for both -
a handler check for a clean `409`, and the lock making check-then-write atomic so the check
is never stale by the time the write happens. The lock *is* the second enforcement; it does
not need a constraint standing in for one.

The old unique index is dropped and replaced with a plain (non-unique) partial index of the
same shape, `ix_tickets_event_user_active` on `(event_id, user_id) WHERE status <>
'Cancelled'` - kept purely so the personal-cap count query still has an index to use, since
dropping it entirely would turn every registration into a sequential scan of the event's
tickets.

**Registering several attendees at once is all-or-none**, inside that same lock: one count
against `TicketRules.IsWithinPersonalCap` and one against `TicketRules.HasSeatsLeftForParty`
(does the *whole* party fit, not "is one more seat free"), then a loop issuing every ticket
under one `SaveChangesAsync` and one lock commit. A refused party leaves zero tickets, never
some of them.

**A real bug, found while building the batch loop, not by the suite**: `TicketIssuer`'s
ticket-number collision check only queried the database. Issuing several tickets in one loop
under one `SaveChangesAsync` means a sibling drawn earlier in the same loop is staged in this
`DbContext` but not yet saved - a database-only check cannot see it, so two attendees in the
same party could draw the same random ticket number and only find out when the single batched
insert failed. Fixed by also checking `context.Tickets.Local` (EF Core's view over
not-yet-saved tracked entities) before falling back to the database check - the exact
`.Local`-vs-database split this project's own testing guidance already names as a common
blind spot, just discovered in a new place. Mutation-checked: forcing the generator to return
the same candidate for two attendees in one party reproduces the collision with the fix
removed, and is caught by asserting the two tickets end up with distinct numbers, not by any
constraint - the in-memory test provider does not enforce the unique index either way.

**`IAttendeeDistributionSource` (#79's own seam, built by Intern 4 ahead of this) is
implemented here too, as `TicketAttendeeDistributionSource`**, replacing the
`EmptyAttendeeDistributionSource` placeholder now that both halves it was waiting on exist -
the event's field set (#77) and ticket attendee snapshots (this ADR). Its own file has one
of the two real risks worth naming again: the raw enum columns are projected out of the
`Select` that gets translated to SQL, and turned into their string form only afterward, in
memory - calling `.ToString()` on a converted-enum column inside a SQL-translated projection
is exactly the trap `docs/TESTING.md` warns about, since the in-memory test provider would
evaluate it happily either way.

### What this deliberately does not do yet

**The identity number's masking (`AttendeeIdentityMasking.MaskLast4`, last four digits, DTO
boundary only) and the audit trail / CSV export guarantees (ADR-0019 §5) are structural, not
policy** - `IAuditTrail.Record` only ever takes an entity name and id, never field values, so
it cannot carry the ID number by construction; `AttendeeCsvFormatter`'s `AttendeeRow` simply
has no field for it. Both were true before this ADR and remain true after it; nothing here
added a way for either to leak.

**Registration does not yet gate which of the six fields it asks for against
`event_required_fields`.** That gate is a frontend/request-shaping concern once the
multi-attendee registration form exists, not a data-model one - this ADR's own scope is the
shape attendee data is stored and capped in, which does not depend on knowing which subset of
it any one event actually required. Over-collecting into nullable columns now costs nothing
that gating later cannot fix.

**The frontend has since caught up** (`RegisterButton` collects one attendee card per seat
wanted rather than posting an empty body, and My tickets groups by event) - see the pull
request that landed it. Recorded here as history rather than rewritten: this ADR is about the
data-model half, and that half did not change to make the frontend work land.

**Verified**: `dotnet test` - 532 backend tests, all mutation-checked claims above re-run and
confirmed red for the right reason, green again after reverting. The migration applies
cleanly against the real Postgres container (`dotnet ef database update`, host-side
connection string against the mapped port) - `\d tickets` afterward shows all six columns
nullable and `ix_tickets_event_user_active` as a plain, non-unique partial index, matching
this ADR exactly, not just the generated C#. All three races `docs/TESTING.md` asks for -
oversell, the personal cap, and (once the frontend gave it a caller) two different parties
racing each other for scarce seats - run clean at 6 of 6 against the real API and container
via `tools/race-registration.py`; full tables are in `docs/TESTING.md` rather than duplicated
here.

## ADR-0307 - PricePaid and PurchaseId land on the ticket before checkout does, and both doors that issue a ticket for free now refuse a priced event

**Status:** accepted

Issue #108's first slice. ADR-0020 §1 and §9 already decided that a ticket snapshots what it
cost and carries a reference to the checkout it came from - `Ticket.PricePaid`,
`Ticket.PurchaseId`. Checkout itself (#113, the cart) has not merged yet and its failure-shape
design is still waiting on review. Rather than block the whole issue on that, this lands the
column shape ADR-0020 already settled, and closes the gap that shape creates the moment
`Event.Price` can be nonzero: today's two free-issuing paths - direct registration and waitlist
promotion - had no reason to look at price before, and without a gate, either one would hand out
a paid event's ticket for nothing.

### The columns, exactly as ADR-0020 specified them

`PricePaid` is `numeric(10,2)`, `NOT NULL`, defaulting existing rows to `0` - the same
migration-honesty reasoning ADR-0306 already used for six other columns: every ticket issued
before this column existed keeps reading as free, which is what it always was.
`ck_tickets_price_paid_not_negative` backs it at the database, not only in a handler, matching
how `Event.Price` is already constrained.

`PurchaseId` is a nullable `Guid`, indexed (sparse in practice, since nothing sets it yet) but
deliberately not a foreign key - ADR-0020 §9 already ruled out an `Order` table, and there is
nothing on the other end of that key to reference until one exists.

### A ticket has always been issued from exactly one place; that place now takes a price

`TicketIssuer.IssueAsync` is the single constructor both `RegisterForEventCommandHandler` and
`CancelTicketCommandHandler`'s waitlist promotion call (established building #78/ADR-0306,
"registering friends" and "promoting off the waitlist" are not two ways to make a ticket). It
now takes `pricePaid` and `purchaseId`, both optional and defaulting to `0` / `null` - the shape
every caller before checkout still wants, without a signature that forces every existing call
site to think about a purchase it does not have. Checkout, once it exists, calls the same method
with the real order's price and id rather than gaining a second way to construct a `Ticket`.

### Refusing a priced event at both doors that issue for free, not only the obvious one

`TicketErrorCodes.EventNotFree` (409) is thrown by `RegisterForEventCommandHandler` when
`Event.Price > 0` - a free event registers exactly as it always has, but a priced one has
nothing to fall back to until checkout exists, and letting it through here would hand out for
free what the event asks a price for.

**The same check was added to `JoinWaitlistCommandHandler`, not only to registration.** Found
while wiring the first gate, not asked for: `CancelTicketCommandHandler`'s promotion (ADR-0302)
calls `TicketIssuer.IssueAsync` the same free way registration does. Gating registration alone
would have only moved the loophole one step sideways - someone could still join the waitlist for
a priced event and be handed a free ticket automatically the moment a seat opened up, with
`PricePaid` correctly showing what the event cost and nobody having paid it. Both call sites
share one gate for the same reason `TicketIssuer` is one method: a priced event has one answer
to "can this door hand out a ticket for nothing," asked from two places.

### `ITicketRevenueSource` gets its real reader

Intern 4 built the revenue dashboard and the organizer report's money column (#109) against
`EmptyTicketRevenueSource` - a `0.00` stand-in documented as waiting on exactly this column.
`TicketRevenueSource` replaces it in `DependencyInjection.cs`, the same one-line swap
`TicketAttendeeDistributionSource` made for the distribution charts once its own two halves
existed (ADR-0306).

Both methods group tickets by status (and by event, for the batch reader every event's report
row shares one round trip through), materialize that grouped sum, and only then filter with
`TicketRules.OccupiesSeat` in memory - the same split `GetEventDashboardRevenueQueryHandler`
already used for the seat count, and for the same reason `TicketAttendeeDistributionSource`'s
own comment gives: a domain-rule method call has no SQL translation to fall back on, only a
raw column comparison or a `GroupBy` key does. The batch reader omits an event with nothing to
sum rather than mapping it to `0` - `GetOrganizerReportQueryHandler` already reads the result
back with `TryGetValue`, so a missing key and a key holding `0` mean the same thing to the only
caller that exists.

### What this deliberately does not do yet

**No ticket is ever issued at a nonzero `PricePaid` yet.** Both remaining free paths now refuse
a priced event outright, and checkout - the only path meant to set a real price - has not
merged. The column and the constraint are live in production shape; a nonzero value in it is
still a fact about the future, not something a query can find today. `PurchaseId` is null on
every row for the identical reason, and every revenue figure this ADR's reader can currently
produce is `0.00` - correct, but not yet the interesting case checkout will exercise.

**The ticket detail page's "Price paid" row is built and tested against synthetic data
(`pricePaid: 1250.5` in the spec), not anything the running app can produce yet** - deliberately
built ahead of its data so the checkout PR only has to call an endpoint that already renders the
result correctly, rather than land a frontend change of its own.

**Verified**: `dotnet test` - 597 backend tests, the nine new ones (four on the registration/
waitlist/cancellation gates - a free registration snapshots zero and no purchase reference; a
priced event refuses registration; a priced event refuses a waitlist join; a promoted ticket
snapshots the event's current price - and five on `TicketRevenueSource` itself) mutation-checked
by breaking each corresponding code path or filter and confirming the right assertion fails,
then reverted. The migration applies cleanly against the real Postgres container - `\d tickets`
shows `price_paid numeric(10,2) not null default 0` and `purchase_id uuid` nullable and indexed,
and an `INSERT` with a negative `price_paid` fails the check constraint exactly as it should.
`docs/TESTING.md`'s own warning about the in-memory provider taken seriously here too: both
`TicketRevenueSource` methods were exercised against the real container, not only the in-memory
suite - a temporary priced event with an Active, a CheckedIn and a Cancelled ticket inserted
directly (registration itself now refuses a priced event, so there is no API path to create
one), `GET .../dashboard/revenue` and `GET /api/organizer-reports` both answered `399.98`
(two tickets at `199.99`, the cancelled one correctly excluded), matching what the `GroupBy`
was meant to compute; the event and its tickets were removed afterward. `ng test` - 409 frontend
tests, including the two new ones asserting the price row is absent on a free ticket and shows
correctly formatted (`formatTry`) on a priced one.

## ADR-0308 - The ticket email sends after the commit, and is one template for both doors that issue a ticket for free

**Status:** accepted

The **Ticket email** bonus (`ROADMAP.md`), claimed in #136. Both places a ticket is ever
handed out for free - `RegisterForEventCommandHandler` and the waitlist promotion inside
`CancelTicketCommandHandler` (ADR-0302) - now send one through `IEmailSender` (ADR-0017), the
same interface forgot-password already uses.

### After the commit, not before it

`emailSender.SendAsync` is the last thing either handler does, strictly after
`context.SaveChangesAsync` and `@lock.CommitAsync` have both returned. A participant told "you
have a ticket" by an email that then rolls back with the transaction - a concurrency conflict
on the ticket being cancelled, say - would be worse than no email at all: it would be a false
promise nothing downstream could make good on. `TicketIssuer.IssueAsync` itself (ADR-0302)
stays exactly as thin as it already was - it does not know whether its caller's surrounding
transaction will actually commit, so it is not where a side effect like this can safely live.

**Not wrapped for failure.** A thrown `SendAsync` propagates like anything else in the
handler, matching `ForgotPasswordCommandHandler`'s own precedent exactly - there is no
existing "log and swallow a side effect" pattern in this codebase to extend, and inventing one
for a bonus feature was more scope than the feature needed. The one implementation that exists
today, `FileEmailSender`, writes a local file and essentially cannot fail in a way worth
designing around; a real transport arriving later is exactly the case ADR-0017 already
isolated behind the interface.

### Two functions, not one flag - because a registration is not always one ticket

`TicketConfirmationEmail` started as one function taking `wasPromoted`. Reviewed against #119
(registering friends, ADR-0306) before this landed: that PR turns `RegisterForEventCommandHandler`
into a party of one or more tickets per call, and a single-ticket `Build` has no correct way to
receive that - the merge would have had to pick, and the natural pick (`tickets[0]`) silently
emails one ticket number for a party of three.

**Decided instead of left to the merge**: `BuildForRegistration` takes the whole list and sends
**one email either way**, listing every ticket when there is more than one - not one message per
attendee landing in the same inbox. The registrant is the only recipient regardless of party
size: a friend registered alongside them has no account and no email on file (ADR-0019), so
there is nobody else to address. The subject line - `Your ticket for {event}` - stays identical
whether the party is one or ten; only the body's ticket list grows. `BuildForPromotion` stays
its own function for the waitlist door: a promotion is exactly one ticket by construction
(ADR-0302), there is no party to list, and its wording is genuinely different - it has to say
*why* a ticket exists, not just hand over a link.

`RegisterForEventCommandHandler` on this branch still only ever issues one ticket - `develop`
has not merged #119 yet - so it calls `BuildForRegistration` with a one-element list today.
That is deliberate, not a stand-in for a future rewrite: the call site is already correct for
the day this branch merges after #119, and whoever resolves that merge only has to change what
list gets built, not decide the email shape under merge pressure.

### What sends it, and what does not

Only the two free-issuing doors send anything. A participant who cancels their own ticket gets
no email about the cancellation - out of this bonus's scope, not an oversight; the feature is
called "Ticket email," and giving one back is not receiving one. Checkout (#108, once it
exists) will need its own call to `TicketConfirmationEmail.BuildForRegistration` with a real
`purchaseId` where free registration passes none - not built here, since checkout itself is not
built yet.

**Verified**: `dotnet test` - 598 backend tests, ten new ones. Six against the handlers (a
registrant is emailed a link containing their own ticket number, with wording that is *not* the
promotion sentence; nothing is emailed on a refused registration; the promoted participant -
not the person who cancelled - is emailed with the promotion sentence and their own new
ticket's number; nothing is emailed when the waitlist is empty or the cancellation itself is
refused), plus four directly against `TicketConfirmationEmail` itself for the case no handler
on this branch can reach yet - a party of two lists both tickets in one email, each ticket
number appearing exactly once, the subject unchanged from the single-ticket case, and the
promotion email keeping its own wording. Mutation-checked: swapping `wasPromoted: false` to
`true` in the registration path turned the "not the promotion sentence" assertion red;
replacing the party's `string.Join('\n', lines)` with `string.Join('\n', lines[0])` - joining
one ticket's characters instead of every ticket's line - turned both party-listing assertions
red, confirming the multi-ticket path is real and not merely typed. Both reverted after.

Exercised against the real API and the real `FileEmailSender`, not only the in-memory suite: a
temporary free event, a direct registration, and a waitlist promotion, both `.eml` files read
back afterward -

```
To: participant1@eventticket.local
Subject: Your ticket for Email Verification Meetup
Hi Pat Participant,
You're going to Email Verification Meetup. Your ticket number is EVT-2026-733453 ...

To: participant2@eventticket.local
Subject: Your ticket for Email Verification Meetup
Hi Robin Participant,
A seat opened up at Email Verification Meetup, and you've been moved off the waitlist
onto a ticket for it. Your ticket number is EVT-2026-343090 ...
```

- matching this ADR exactly, not just the generated C#. Event, tickets, waitlist entry and
both `.eml` files removed afterward.

## ADR-0310 - Checkout locks every line's event at once, in id order, and reuses registration's own refusal shape

**Status:** accepted

Issue #108: checkout (ADR-0020 §5) buys a cart of several events in one call, all or none,
under the same capacity lock registration already uses. Three decisions were made ahead of the
screen that calls this (#110), because the API shape they produce is not something the screen
can guess at correctly and then have handed to it later.

### One lock, every event, in ascending id order - not one lock per line

`IRowLock.OnEventAsync` opens a transaction per call; a second call on the same `DbContext`
cannot open a second transaction underneath the first, so locking a multi-line order one line
at a time was never actually available as an option, only as something that would compile.
`IRowLock.OnEventsAsync` takes every event in the order at once: one transaction,
`SELECT id FROM events WHERE id = ANY(...) ORDER BY id FOR UPDATE`.

**The `ORDER BY id` is not decoration.** Two checkouts that share two events but list them in
opposite request order would otherwise be free to take the two row locks in opposite order -
the textbook shape of a multi-resource deadlock, where each transaction holds what the other
is waiting for. Locking in one fixed order regardless of the request's own order removes the
possibility rather than making it merely unlikely: whichever checkout reaches the first row in
id order first, the other blocks behind it and proceeds once it is free, and neither can ever
be waiting on a row the other has yet to ask for.

### `TicketRegistrar`: one place decides whether a line issues, shared rather than duplicated

`RegisterForEventCommandHandler`'s window/deferred-fields/personal-cap/capacity checks moved
into `TicketRegistrar.ValidateAndIssueAsync`, called by both the free-registration handler and
`CheckoutCommandHandler` for each line. The alternative - checkout re-implementing its own
version of the same four checks - is exactly the shape #108's own issue warned against: "the
capacity lock exists in two versions and one of them is wrong," except now for four rules
instead of one. `EVENT_NOT_FREE` stays outside the shared method and specific to registration -
checkout is the paid door, so a free event reaching it is not a rule the shared code needs to
know about.

`CartRules.MaxQuantityPerLine` and `TicketRules.MaxTicketsPerPersonPerEvent` are one constant
now rather than two that happened to agree on ten - `CartRules`'s own doc comment asked for
this the day the bound was added, once #108 landed the ticket-side cap it was mirroring.

### The refusal is registration's own, unchanged - not a new shape, and not an array

`ConflictException.Extensions` and `RegistrationConflicts.ForEvent` already existed anticipating
this call: their own doc comments name checkout specifically as the reason a 409 carries
`eventId` at all. Checkout throws through the identical helper a single registration already
does, on the first line that fails - not a list of every line that would have failed.

**Deliberately not an array of every failing line.** `RegisterForEventCommandHandler` already
reports the first problem it finds rather than every one; a five-line order that is wrong in
two places is still wrong, and the caller fixes the first, resubmits, and learns about the
second then. ADR-0020 §4's "the screen has to say which line failed and what is left of the
order" does not need more than that: naming one line is saying which, and touching nothing
about the others - the whole order rolls back together on any failure - is what is left of it.

**"First" means the locked order (ascending event id), not the order the request listed its
lines in.** Evaluating in request order would make which refusal comes back a fact about how
the client happened to build the array rather than about the order itself, and two logically
identical requests that merely listed their lines differently would disagree about which line
gets named.

### The cart is cleared of what checkout just bought, in the same transaction

Every line that becomes tickets has its `CartItem` removed before `SaveChangesAsync`, scoped to
this order's own events only. The alternative - leaving the cart for a later, separate call -
allows a window where the cart shows a line that has already become a ticket, which is worse
than doing it here: nothing about clearing the cart can partially succeed if it shares the
transaction that decided the order fit.

**Verified**: `dotnet test` - 735 backend tests, six new ones on `CheckoutCommandHandler`
(issues across lines under one `purchaseId`; refuses the whole order and saves nothing when one
line cannot fit, even though an earlier line would have succeeded alone; locks every event in
ascending id order regardless of the request's own order; the first failure is always the
lowest-id line regardless of request order; clears only the cart lines this checkout bought,
leaving an unrelated line alone; refuses when the caller's profile is incomplete) plus the
existing `RegisterForEventCommandHandlerTests` unchanged and still green against the extracted
`TicketRegistrar`. `dotnet build` - 0 warnings, 0 errors.

Raced against the real container, `tools/race-checkout.py`, both scenarios 6 of 6 clean:

```
checkout oversell, 6 trials              cross-event lock order, 6 trials
  201/409 -> 1 ticket in the database      201/201 in 0.1s -> A=2 B=2
  409/201 -> 1 ticket in the database      201/201 in 0.0s -> A=2 B=2
  201/409 -> 1 ticket in the database      201/201 in 0.1s -> A=2 B=2
  409/201 -> 1 ticket in the database      201/201 in 0.0s -> A=2 B=2
  409/201 -> 1 ticket in the database      201/201 in 0.1s -> A=2 B=2
  201/409 -> 1 ticket in the database      201/201 in 0.1s -> A=2 B=2
  ... 6 of 6 clean, none oversold          ... 6 of 6 clean, no deadlock
```

The right column is two participants each checking out the same two events in opposite line
order, timed - a real deadlock would show up as a timeout or a Postgres `deadlock_detected`
error after roughly its one-second `deadlock_timeout`, not as a slow success, so 0.0-0.1s
completion on every trial is the absence of one, not merely the absence of an error.

**No "without the ordering" column, and that is worth saying rather than leaving quiet.** Every
other guard in this codebase that got a two-column table had a one-line toggle - delete the
lock, delete the check - that turned a real code path into the broken one. `ORDER BY id` has no
equivalent one-line removal that stays a real implementation: dropping it leaves Postgres free
to choose whatever scan order it likes for `= ANY(...)`, which is not guaranteed to reproduce
opposite orders either way, and the only faithful "without it" would be locking each event with
its own `OnEventAsync` call in request order - which the interface's own doc comment already
says cannot work at all on one `DbContext`, not "works but risks a deadlock." There is no
working alternative implementation to race this against; there is only this one and a program
that does not compile.

## ADR-0400 - Check-in is one transaction, and the database is the last word on a double scan

**Status:** accepted

`ValidateAndCheckInCommand` writes the `CheckIn` row and sets `Ticket.Status` to `CheckedIn`
in a single `SaveChanges`. The door is told 409 by the handler when the ticket is already
`Cancelled` or `CheckedIn`; two scanners hitting the same Active ticket at the same instant
are stopped by the unique index on `check_ins.ticket_id` and by `xmin` on `tickets`.

A SignalR push that fails after that commit is logged and swallowed. The person is already
in the room; a dropped dashboard socket must not turn the admission into an error at the
gate. The organizer screen reloads the counters on its next `GET` or on reconnect.

## ADR-0401 - Compose can run the API too, behind an opt-in profile

**Status:** accepted

`docker-compose.yml` gains an `api` service built from a root `Dockerfile`, behind
`profiles: ["api"]`. `docker compose up -d` still starts PostgreSQL only;
`docker compose --profile api up -d --build` starts the backend as well.

**Why opt-in rather than default.** The everyday loop is the API running from an IDE with a
debugger attached. If the API were an ordinary service, `docker compose up -d` - which is in
the README, in the setup scripts and in muscle memory - would start a second API on port 5080
and collide with the one being debugged, and every code change would need an image rebuild
before it was visible. The bonus asks that the whole thing *can* run in Compose, not that
this becomes how we develop.

**Why the container runs as Development.** `Program.cs` applies migrations and seeds the
development accounts only outside Production, and serves Swagger only in Development. A
container started as Production would come up against an empty schema with no seeded accounts
and no Swagger - correct for a deployment and useless for cloning the repository and having a
working system a minute later.

**Why configuration comes from the environment here and user-secrets there.** User-secrets
live on the host; a container cannot see them and should not. The API already reads standard
.NET configuration, so `ConnectionStrings__Default` is all the container needs. `dotnet run`
still reads user-secrets and ignores every variable in `.env`.

**Why `Jwt__Key` and `Ai__ApiKey` have no fallback value in the compose file.** They are
passed through from `.env`, which is git-ignored. A committed fallback is how a weak signing
key ends up in a real deployment. Empty is already documented behaviour: a missing `Jwt:Key`
mints a random one per start, and a missing `Ai:ApiKey` registers `DisabledAiService` per
ADR-0010.

**Why the host port stays 5080, on the loopback interface.** Every URL in the README, in
Swagger and in `tools/rehearse.ps1` keeps working whichever way the API was started. The two
ways cannot be up simultaneously on the same port, which is a feature: a request going to the
unexpected process is a confusing half hour. Loopback binding matches the reasoning already
applied to PostgreSQL.

## ADR-0402 - Which events the front-door cover showcase shows, and in what order

**Status:** accepted

Issue #197. The rotating cover at the top of `/` is `app-cover-showcase` in
`frontend/src/app/features/home/cover-showcase`. It loads its own list rather than receiving
one from the home page, so Emir's front-door layout (#196) and this carousel can land in
either order.

**The query.** `GET /api/events` with `status=Published`, `timeframe=Upcoming`, and
`pageSize=8`. The API already orders by `StartDate` ascending, so the showcase shows the
eight soonest published events that have not ended yet. No client-side filter over a larger
page: if the public list cannot express "worth showing on the door", that is an API change,
not a hundred rows trimmed in the browser.

**The photograph.** The wide **cover** only (`coverImageUrl`), never the portrait poster
(ADR-0212). An event whose cover URL is blank after trim is omitted from the slide list rather
than painted as an empty frame.

**Zero, one, and many.** Zero published upcoming events with a paintable cover: the component
renders nothing — the seed database's normal state. One slide: no automatic rotation and no
previous/next controls; the single cover is still a link. Two or more: advance every five
seconds (the lead's number from #197), wrap at the end, pause on hover and focus, and honour
`prefers-reduced-motion` with manual controls only.

**Why soonest first rather than newest or random.** The door is a shop window for what is
coming next, not a recency feed. An organizer whose event starts tomorrow should appear before
one three months away when both fit the cap.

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

## ADR-0502 - The assist runs on a thinking model, and its budgets are measured rather than guessed

**Status:** accepted

The assist endpoints were written against `gemini-2.5-flash` with a five second attempt
deadline and a 600 token output cap. Those numbers were reasonable when they were written and
every one of them was wrong by the time a real key arrived.

**The model was gone.** The provider answered `404`: *"This model models/gemini-2.5-flash is
no longer available to new users."* Our own logging is what surfaced it - the service reports
a bad model name as `ProviderError`, which is indistinguishable from a bad key from the
outside, and the provider's message is only in the log. That is the intended behaviour and it
is worth knowing about: **a `ProviderError` on a fresh key is a model name before it is a
credentials problem.**

**The replacement thinks before it answers.** Left to its own default, `gemini-3.6-flash`
spent **thirty-four seconds** producing two sentences. Every call died on the attempt
deadline, which reported a perfectly accurate `Timeout` that told nobody anything useful.

Three settings come out of measuring it rather than reasoning about it:

| Setting | Was | Is | Why |
| --- | --- | --- | --- |
| `Model` | `gemini-2.5-flash` | `gemini-3.6-flash` | the old one is refused for new keys |
| `ThinkingBudget` | - | 256 | 34s to 13-14s |
| `MaxOutputTokens` | 600 | 1500 | 600 was consumed by thinking |
| `AttemptTimeoutSeconds` | 5 | 30 | a real draft takes 13-14s |
| `TotalTimeoutSeconds` | 12 | 45 | one retry, but not two full attempts |

Two of those need the reasoning kept, because both look like waste to anybody tidying up
later.

**`MaxOutputTokens` covers the thinking as well as the answer.** At 600 the model reported 575
thinking tokens and 21 tokens of prose, and returned a sentence chopped off mid-word with
`finishReason: MAX_TOKENS`. Nothing failed. `success` was `true`, no warning was logged, and
the organizer simply got a broken draft. This is the most dangerous failure in the whole
integration precisely because it does not look like one, and lowering this number back to
something that "looks like enough for a paragraph" reintroduces it.

**`ThinkingBudget` is a hint, not a ceiling.** Asked for 256, the model still reported 448 to
575 thinking tokens. It is worth setting anyway - the latency difference is the whole
difference between a usable assist and one nobody waits for - but it cannot be relied on as a
cap, which is exactly why `MaxOutputTokens` has to have room above it. Zero is a legal value
on some models and this one rejects it with a `400`, so it is not a way to switch thinking
off. `null` omits the field, which is the right setting for a provider that does not
understand it.

The total deadline is deliberately less than two full attempts. A connection that drops fast
still gets a genuine second try, but an attempt that burns its whole thirty seconds does not
get to double the wait - the organizer is told it failed, and both screens offer a **Try
again** they control themselves. A retry the user can see beats one that silently doubles a
long wait.

None of this changes the shape of the integration. `IAiService` is unchanged, the failure
reasons are unchanged, and ADR-0009 and ADR-0010 still hold: the prompt is built in the
backend, and no key still means a registered "off" implementation. What changed is that the
numbers now come from the provider we actually call.

## ADR-0504 - The assist envelope is re-measured, and a legal setting has to start

**Status:** accepted

ADR-0502 set the assist deadlines by measuring the provider instead of guessing, and said so
about itself: *"They are the shape of the envelope, not constants: re-run the table rather
than trusting it."* This is that re-run. Walking the ten-step demo script end to end on
`develop` is what forced it - **step 10 failed**, four times out of four.

### What the numbers are now

Eighteen live calls across three envelopes, `gemini-3.6-flash`, unchanged prompts and
unchanged `ThinkingBudget`.

| | ADR-0502 | 2026-09-04 |
| --- | --- | --- |
| An answer that arrives | 13-14s | **5, 6, 6, 6, 6, 20, 24, 27, 41, 48s** |
| An answer that does not | not seen | the call **stalls** and returns nothing inside either attempt budget tried - 30s or 60s |

Two separate findings sit in that table, and they want opposite fixes. Reading only one of
them is how this gets tuned in the wrong direction.

**Answers that arrive are slower and far more spread than 13-14s.** At
`AttemptTimeoutSeconds: 30` every answer past thirty seconds - and 41s and 48s were both
observed - was cut off **while the provider was still writing it**. That argues for a wider
attempt budget.

**Some calls do not answer at all.** Three attempts sat for the full sixty seconds and
returned nothing; the same behaviour is in the 30s runs. A stall is not slowness and a wider
budget does not rescue it - only abandoning the attempt and asking again does. That argues
for keeping the budget tight.

Both are true, so the envelope has to do both: an attempt long enough for a real answer, and
a total with room left to ask again when nothing comes back.

### Why that failed the whole call rather than costing one attempt

Every failure had the same shape in the log:

1. attempt 0 runs to the full 30s attempt deadline and is cut - `Handled: True`, so it retries
2. the retry starts with the 15s left of the 45s total budget
3. the retry is cancelled by `TotalRequestTimeout` at ~13-14s
4. the caller is told `Timeout`

Measured against the endpoints: the summary assist failed **4 of 4** and the description assist
**1 of 3**.

### What the change bought, and what it did not

Re-measured on the settings this ADR ships, against the live provider:

| | Before (30/45) | After (60/75) |
| --- | --- | --- |
| Description assist | 2 of 3 | **5 of 6** |
| Feedback summary | **0 of 4** | **4 of 6** |

**This is an improvement, not a cure, and the difference matters for the demo.** Every
remaining failure is a stall, not a slow answer: attempt 0 sits for the full sixty seconds,
the retry inherits fifteen, and neither comes back. Nothing in this repository can fix that -
the provider is simply not answering.

What the retry does buy is real and worth keeping. One summary succeeded on **attempt 1, in
6.5 seconds, after attempt 0 had stalled for the full sixty** - that call is a failure under
any single-attempt configuration and a success under this one. That is the retry doing exactly
the job ADR-0502 kept it for.

So the demo should not be built on a single assist call landing. Both screens already offer a
**Try again** the organizer controls, and against a provider that either answers in six seconds
or not at all, clicking it is the mitigation - which is the behaviour ADR-0010 and ADR-0502
designed for, now with a measurement saying why it is needed rather than a hypothetical.

Step 4 is worth keeping separately in mind. One of those calls had attempt 0 answer **`503` in
2.5 seconds** - a fast, genuine provider error, exactly the case the retry exists for. The
retry then ran the full attempt deadline and the total budget cancelled it, so the reported
reason was `Timeout` and the `503` survived only in the log. **A reported `Timeout` is not
evidence that the provider was slow.** Read the log line above it before tuning anything.

| Setting | Was | Is | Why |
| --- | --- | --- | --- |
| `AttemptTimeoutSeconds` | 30 | 60 | covers the slowest answer observed, 48s; 60 is this range's ceiling |
| `TotalTimeoutSeconds` | 45 | 75 | keeps ADR-0502's shape: more than one attempt, less than two |

The retry's semantics do not change and neither does the shape of the envelope. Only the
numbers moved, and they moved because the provider did.

**This is a re-measurement, not a constant.** It was taken in one afternoon and the provider
was visibly under load in it, returning `503`s and stalling. The right response to the assists
failing again is to re-run the measurement, not to widen the envelope by reflex - and there is
little room left to widen anyway, since `AttemptTimeoutSeconds` is capped at 60 by its own
range and raising that cap would mean an organizer watching a spinner for over a minute.

If the stalls become the normal case rather than a third of it, the answer is not a longer
budget. It is a shorter attempt with more retries - abandon a stalled call in ten seconds and
ask twice more inside the same 75s - and that is a different measurement, on a different day,
against a provider behaving differently from this one.

### `MaxRetryAttempts: 0` took the whole API down

Found in the same session, and it is a bug rather than a deadline. `AiOptions` declared
`[Range(0, 5)]`; the resilience handler underneath requires at least 1. So the value this
codebase called legal passed its own `ValidateDataAnnotations` and then failed the handler's
validation during `ValidateOnStart` - and the process exited before Kestrel bound a port, in
the handler's own vocabulary:

```
MaxRetryAttempts: The field IAiService-standard.Retry.MaxRetryAttempts
must be between 1 and 2147483647
```

which names no setting anybody can edit and no file it lives in. **ADR-0010 promises that a
misconfigured assist costs the assists and nothing else.** A value `AiOptions` accepts has to
start, so the range is now `[Range(1, 5)]` and zero is refused by name, in the section it was
written in, with the range it is allowed.

`AiOptionsStartupTests` pins this by running `IStartupValidator` - the same validator that
runs during host startup, rather than an approximation of it - over every retry count the
range accepts. The mutations: putting `[Range(0, 5)]` back turns exactly the zero test red;
setting the total budget equal to the attempt budget, and again to twice it, turns exactly the
budget-shape test red.

## ADR-0104 - The profile gate is one flag on the account, not a per-event check

**Status:** accepted

`AttendeeField` (#77) is the vocabulary an *event* asks from: an organizer picks a subset,
and #78 will collect exactly that subset onto each ticket, including for a friend with no
profile of their own to draw from. This ADR is a different, narrower thing: whether the
*account* doing the registering may register for anything at all.

**Four fields, on `User` directly, not a side table.** `DateOfBirth`, `Gender`, `Nationality`
and `NationalIdNumber`, all nullable until set. A side table would suit a value collected
once and read rarely; these are read on every registration attempt, by the same query that
already has the user row, so a join buys nothing a nullable column does not already give for
free.

**`Gender` and `Nationality` are enums with a short, fixed vocabulary, not free text - and
the vocabulary is not this ADR's to invent.** The dashboard (#79) already charts by
`dashboard.slice.Female` / `.Male` / `.PreferNotToSay` and `.UnitedKingdom` / `.Turkiye` /
`.Deutschland` / `.Russia` / `.Italia` / `.Other` on the frontend - one nationality per
language the product ships in, plus a catch-all, rather than an exhaustive country list
nobody downstream asked for. Both enums are named to match those keys exactly, so a value
stored here resolves on the chart without a translation table standing between them. Stored
as strings, per ADR-0006.

**`IsComplete` reads `DateOfBirth` and `Gender` together, and there is no partial credit
between those two** - a profile with one set and not the other registers for nothing, the
same as one with neither set. `ProfileRules` stays one pure predicate for this pair
precisely so the handler and a test that never opens a database agree on the same answer.

`Nationality` and `NationalIdNumber` are **not** part of `IsComplete` any more - this is
ADR-0022's correction, not this ADR's original design. The first version of this paragraph
read all four together and rejected a per-event check outright, on the reasoning that it
would make the same account's own completeness depend on which event it is registering for.
That reasoning still holds for `DateOfBirth` and `Gender`, which is why they stay here - but
it was wrong to extend it to the other two, because ADR-0019 §5 already ruled that the ID
number is asked for only when an event's own selection asks for it, and reading all four
together in `IsComplete` violated that ruling for every event with a smaller selection, or
none at all.

Where they moved to is not a second read of the account, either. #78 landed between the two
ADRs and changed what there is to check: registration now carries a fresh `AttendeeDetails`
per attendee - the caller's own included - rather than only ever reading the caller's stored
profile, because a friend has no profile to read. So `RegisterForEventCommandHandler` checks
`Nationality`/`NationalIdNumber` against **what was submitted for that attendee**, against
**that event's own `RequiredFields`**, not against the account at all. `AttendeeDetails`'
own doc comment already said as much - "an event's own required-field set decides which of
them registration actually asked for, and that is not known at this layer" - this is that
check, one layer up, in the one place that has both the event's selection and the party being
registered. The frontend's attendee form (`register-button.ts`) already asks for exactly
this selection per attendee; this is the server-side check behind it, not a second source of
truth for what to ask.

**The national ID number is never returned in full.** `CurrentUserDto.FromUser` is the one
place a `User` becomes the response shape, and it is where the last-four-digits mask is
applied - see `AttendeeField.IdNumber`'s own doc comment for why the number is treated as a
different class of data from the rest of the profile. `PUT /api/auth/me` treats a blank or
missing value as "leave it as it is" rather than "clear it", since a client that only ever
receives the masked form has nothing genuine to round-trip back unedited the way it does for
every other field on the same request.

**The account-level gate lives in `RegisterForEventCommandHandler`, checked before the event's
row lock is taken.** It is a fact about the caller, not about the event or the seat count, so
there is nothing to gain by holding a lock while refusing it - and it is checked with a plain
read, not `IRowLock`, because a profile finishing between the check and the insert is not a
race anything downstream needs serialized against.

The event-level check ADR-0022 added sits lower in the same handler, after the event (and its
`RequiredFields`) has been loaded - it cannot run any earlier, since it needs to know what
that event actually asks for. It is inside the row lock as a consequence of where the event
load already sits, not because anything about it needs serializing either.

## ADR-0505 - The cart is a server-side wish list, and it is deliberately not a reservation

**Status:** accepted

ADR-0020 §4 rules that the cart holds no seats and leaves two things to this module: where the
cart lives, and how long it survives. Both are answered here, along with the smaller rulings
that fell out of building it.

### The cart lives on the server, one row per participant per event

`cart_items (user_id, event_id, quantity, updated_date)`, unique on `(user_id, event_id)`.

The obvious alternative is `localStorage`, and it is cheaper: no table, no migration, no
endpoints. It loses on three counts, and the third is the one that settles it.

- **It does not follow the participant.** A cart filled on a phone is gone on a laptop, and
  "where did my basket go" is not a question a ticketing site should produce.
- **It leaks between accounts on a shared machine.** Browser storage is per-origin, not per
  user. Signing out and signing in as somebody else inherits their cart unless the client
  remembers to clear it, and "unless the client remembers" is not a security boundary.
- **Checkout cannot trust it anyway.** The server has to re-read what is being bought, at the
  current price, under the event row lock. A client-supplied basket - with a client-supplied
  price - is the oldest bug in online retail. Once the server must hold the authoritative copy
  at checkout, keeping the draft anywhere else is two sources of truth for one thing.

It survives until it is checked out or emptied. No expiry: a cart that quietly empties itself
overnight is a support question, and nothing about a line costs anything to keep.

### A line is refused, never clamped

Adding four to a line of eight asks for twelve. That is refused with a message naming what the
line already holds - it does not silently become ten.

Clamping is the failure this exists to avoid. A cart that holds ten when eleven were asked for
has told the participant something untrue about their own order, and they find out at the till.
`CartRules.CombinedQuantity` returns the requested total rather than a bounded one precisely so
the caller cannot clamp by accident.

### The line maximum is input validation, not the rule

`CartRules.MaxQuantityPerLine` is ten, mirroring ADR-0019's ten tickets per person per event.

**It is not that rule.** ADR-0019's cap counts tickets the person *already holds* as well as the
ones being bought, which a cart cannot know without asking a question whose answer is stale
before it renders - ADR-0020 §4 puts that check at checkout, under the lock, and it is Intern
3's (#108). This number exists so a line cannot say 5000, and it matches ten so the two never
disagree where a participant would notice.

**Knowingly duplicated, and it should not stay that way.** When #108 lands the ticket-side cap,
these two want to become one constant rather than two that happen to agree. Recorded here rather
than left as a coincidence for somebody to find.

### Adding checks the window; editing and removing do not

Adding an event whose registration has closed is refused - the participant hears it now rather
than at checkout.

Changing a quantity on a line already in the cart, or removing it, keeps working after the
window closes. Refusing there would leave "remove it and start again" as the only way out of a
stale line, so a participant who still wants two of the five loses the other three as well.
Whether a line can be *bought* is checkout's question, and checkout asks it under the lock.

This is the ruling most likely to look like an oversight later, so it has a test that fails if
somebody tidies it up.

### Every write returns the whole cart

A command that changes one line answers with the entire cart rather than the line it touched.

One projection, shared by the query and every command, so the shape cannot drift between "the
cart you read" and "the cart you get back after changing it". And a client that has to
reassemble the cart from a single line gets it wrong the first time two tabs are open.

### What is deliberately absent

**Prices.** `Event.Price` does not exist until #107 lands, so a line reports what it intends to
buy and not what it will cost. When the field arrives, the unit price and the line total are
computed on the server from the event's current price - **never from anything the client sends**.

**An empty-the-cart endpoint.** Checkout will clear what it bought, and until there is a
checkout there is nothing that needs to. Removing lines one at a time is not a hardship for a
cart this size.

## ADR-0506 - The simulated payment decides in the browser, and the browser is all it touches

**Status:** accepted

ADR-0020 §6 settles that payment is simulated and that the card number never leaves the
browser. This records the three decisions taken while building the form, all of which are
easy to get backwards later.

### There is no request, which is stronger than not putting a card in one

`PaymentCardForm` injects no HTTP client and calls no service. It emits an outcome and the
last four digits, and that is the whole of its output.

"Do not send the PAN" is a rule somebody has to keep obeying. **A component with nowhere to
send anything cannot break it**, including by accident, including in six months when somebody
adds a "save this card" checkbox. The spec asserts it directly with
`HttpTestingController.verify()` rather than by inspecting a payload - a test that reads the
request body only fails once the mistake is already made, and only for the field it thought of.

The masked number is `•••• 4242`, and a second test pins the emitted object's keys, so a raw
number cannot be added later "just for the receipt" without a test going red.

### An unrecognised card number is approved

The opposite of a real gateway, and deliberate.

Refusing everything outside the four test numbers would make the *happy path* reachable only
by pasting one exact string. A demo where the ordinary case needs a cheat sheet teaches the
wrong thing about the product, and every reviewer would learn to keep `4242 4242 4242 4242`
in their clipboard rather than to use the form.

The four known numbers exist to reach the **failures** on purpose - the same job
`tools/ai-stub.mjs` does for the assist, which is why they are one click each rather than
something to retype. Anything else that passes Luhn is a card that works.

### Not a `ReactiveFormsModule` form

Three fields, each rewritten on every keystroke by its own formatter, is the case where
signals plus explicit input handlers read better than a `FormGroup` and three custom
validators. It also keeps every rule in `payment.ts`, testable with no component at all,
which is where the boundary cases actually live - a card is good through the *end* of its
expiry month, and getting that wrong is a month-long window of wrongly refused cards.

**The consequence is worth writing down, because it fails silently.** `(ngSubmit)` is an
output on a *directive*, not a DOM event. Bound on a `<form>` in a component that imports
neither forms module, it compiles, renders, and never fires - no error, no warning. This uses
the native `(submit)` with `preventDefault()`. Seven tests failed on exactly this before the
cause was obvious.

### Two things found by opening it in a browser, which no test here could have caught

- **`--colour-warning-surface` does not exist.** The theme defines success, danger, neutral
  and info. A `var(--colour-warning-surface, #fdf6e6)` fallback compiles, passes every test,
  and renders a hard-coded cream panel in the middle of a dark-mode page. jsdom resolves
  neither custom properties nor the theme, so the suite cannot see it. The notice uses
  `--colour-info*` now, which is defined for both themes.
- The simulation notice is **not optional decoration**. A form asking for a card number
  without saying it is fake is the one thing this screen must never be mistaken for, so it
  renders before anything is typed, in all six languages, and a test asserts it in two of them.

## ADR-0309 - The ticket is a festival pass now, and the photo is the event's own

**Status:** accepted

The ticket detail screen was a plain stub: one flat card, no imagery, a label/value list. This
replaces it with a banner shaped like a real pass - a dark date stub, the event's own photo
behind its title, and a QR panel - and gives every ticket a picture that actually belongs to
the event it is for, not a generic one shared by everything in its category.

### `Event.ImageUrl` reaches the ticket; the category still is the fallback, not the source

`Ticket.PricePaid` already snapshots what the ticket needs to remember about its event rather
than joining back to it (ADR-0307's own reasoning). `EventImageUrl` on `TicketDetailsDto` is
the same kind of field, but it is not a snapshot - it is read live from `Event.ImageUrl`
through both `GetTicketDetailsQueryHandler` and `RegisterForEventCommandHandler`, because an
organizer correcting a wrong photo should fix every ticket for that event at once, not leave
old ones showing the mistake forever the way a snapshotted price is supposed to.

`ticket-detail-page.poster.ts` picks the picture: the event's own `ImageUrl` first, and only
when that is null does it fall back to a still frame from the category's own reveal clip
(`ticket-intro.videos.ts`'s clips, sampled partway through so the frame is never a title card
or a fade). Two Video Demo events made this concrete before it shipped: given the wrong
category's photo on purpose - a concert-themed event tagged with a cinema photo - the ticket
still showed the cinema photo, proving the field genuinely drives the picture rather than the
category quietly winning underneath it.

### The banner is a fixed shape, not a card that grows to fit its content

Every other panel on this page sizes itself to what it holds. This one does not -
`aspect-ratio` on `.stub` pins it to the wide, short rectangle a printed festival pass is cut
to, the same shape real ones use for the reason real ones use it: a ticket is meant to be
recognised at a glance, not read top to bottom like a form.

That only works if the banner never has to hold content whose length is not under this
screen's control. Attendee details - date of birth, gender, nationality, a masked ID number -
are exactly that: `#78`'s optional per-event fields, zero to four of them, each a
name and a value with no length limit worth trusting. Cramming them into a fixed-height pane
would either overflow through `overflow: hidden` (invisible data loss, the worst kind) or force
the banner to abandon the shape it exists for. They render instead in
`.ticket-detail__attendee`, a plain card below the banner that only appears when at least one
of the four was actually collected - same rule the old `.stub__facts` list used, moved rather
than dropped.

### One local ink palette, not the app's shared tokens, for the pass itself

The date stub, the pass panel and the scrim over the photo all read `--stub-ink`/
`--stub-ink-text`/`--stub-accent`, three custom properties declared once on `.stub` and
inherited down rather than three separate hard-coded darks. `ticket-intro.scss`'s own
`--intro-accent` already sets the precedent for this: colours that belong to one illustration,
not the shared palette, stay local instead of pretending to be reusable tokens. The status
chips (`.stub__chip--active` etc.) follow the same reasoning - fixed hex per status rather than
`--colour-success`/`--colour-danger`/`--colour-info`, because those are tuned for a surface
that follows the app's own light/dark theme, and this panel does not; it is always the ink
tone, so a token built for both app themes could still land low-contrast against this one
background in either of them.

### The perforation lost its notch circles

An earlier pass drew a small circle at each end of the tear line between panels, meant to read
as a torn edge the way a real ticket stub does. At this card's size the circles read as stray
dots rather than a tear - flagged directly as looking wrong - and came out. The dashed line
alone already says "perforation" without them, and removing the notches also removed the
`::before`/`::after` pair that existed only to draw them, along with the border-colour clash
they carried (the app's `--colour-primary`, not this panel's own ink tone).

### Addendum (#198): the cover, not the poster, and the photo is never absent any more

ADR-0212 split the event's one photograph into two - a wide cover and a portrait poster - and
left which of them belongs on a ticket to this ADR's own module (#198). This section is that
answer, written here rather than as a new ADR because it is a continuation of the decision
above, not a different one: the reasoning below only refines "the photo is the event's own,"
it does not replace it.

**The cover.** `.stub`'s `aspect-ratio: 2.7` and `.stub__photo`'s `background-size: cover`
pin the photo panel to a fixed wide/short rectangle - "recognised at a glance," in this ADR's
own words above. That is a description of a banner, not a poster. Measured rather than assumed:
a portrait image forced into a strip that wide via `background-size: cover` crops to a thin
vertical sliver of itself, center-cropped - the opposite of showing the organizer's own picture
recognizably. `TicketDetailsDto.EventCoverImageUrl` (renamed from `EventImageUrl`, which said
nothing about which of the two photographs it held) is read from `Event.CoverImageUrl`, not
`PosterImageUrl`, and the field name now says so.

**Still read live, not snapshotted.** The reasoning two sections up - "an organizer correcting a
wrong photo should fix every ticket for that event at once" - is about the photo being the
event's own rather than the ticket's own, which is exactly as true with two photographs as it
was with one. Nothing here reopens that call.

**The category-still fallback is gone, not merely unused.** ADR-0212 made both of an event's
photographs required, so `EventCoverImageUrl` can no longer be null - a ticket's event row
always has one, by a `NOT NULL` constraint the migration enforces, not by a convention a caller
could forget. `ticket-detail-page.poster.ts` supplied that fallback and nothing else, so it was
deleted along with the branch that called it; `posterFor`'s slug-then-name category matching
lives on unchanged in `ticket-intro.videos.ts` for the reveal animation, which is a separate
concern this addendum does not touch.

## ADR-0507 - Every event is checked out, free ones included, and attendee details are asked for once

**Status:** accepted

Accepted in the pull request that landed the screen (#110/#161), exactly as this ADR said it
would be. It was recorded as `proposed` until the code existed to keep this file honest about
what the repository actually does - the same reason ADR-0205 was withdrawn rather than left
standing over a branch that never landed.

**Amends ADR-0020 §3.** That section's ruling that a free event "skips checkout
entirely" is withdrawn. Its other ruling - that `Price >= 0` and zero is free, with no nullable
price and no second concept in the schema - stands untouched and is the reason this amendment is
the smaller change rather than the larger one.

### What was actually happening

The event page offered **Register** and **Add to cart** side by side on every published event.
Register issues the ticket immediately, and the endpoint behind it had no price check, so a
participant could take a priced ticket for nothing and find it in My tickets having passed no
payment at all. Reproduced against the running API with a free event as a control before any of
this was written; both returned `201` and both left an `Active` row (#159).

The immediate hole is closed: **#167** hid Register on a priced event and is merged, and
`EVENT_NOT_FREE` (ADR-0307) refuses it in the handler. **This ADR is about the shape that
produced the hole**, not about either fix - a screen that offered two calls to action where one
claimed a seat instantly and the other did not.

### The decision

**One path. Every event goes cart -> checkout, whatever it costs.**

1. The event page offers **Add to cart** and nothing else. `RegisterButton` leaves it.
2. The cart holds events and quantities, as it already does.
3. **Checkout asks for the attendee details, once, for every seat in the order** - grouped by
   line, only the fields each event's own `AttendeeField` selection asks for, the caller's own
   entry prefilled from their profile.
4. Payment is last. **On a zero total there is no payment step**: the same screen confirms the
   order instead of collecting a card.

### Why, given §3 said the opposite three weeks ago

**§3's own title is the argument.** "Free is a price of zero, not a separate concept" - and then
its second paragraph gave free events a separate concept anyway: a separate button, a separate
endpoint, a separate moment for collecting attendee details, and a separate set of screens to
keep working. The schema half of §3 was right and the flow half quietly contradicted it.

Three things that were not visible when §3 was written:

- **The two buttons sat next to each other and meant different things.** §3 was written before
  the cart existed on screen. Once it did, the event page had two calls to action where one
  claimed a seat instantly and the other did not, distinguishable only by reading them
  carefully. That is what the lead hit.
- **Attendee details moved.** #161 established that a cart holds events and quantities, not
  people, so the details belong at checkout. Keeping a second collection point on the event page
  means the same form lives in two places, drifts in one, and is tested twice.
- **The refusals are the same refusals.** Window closed, personal cap, not enough seats, missing
  deferred field - `TicketRegistrar` decides all of them for both callers already (#164). Two
  entry points do not buy two behaviours; they buy one behaviour reached two ways.

### What it costs, stated rather than discovered

**A free ticket goes from one click to three.** That is a real loss and it is the reason to write
this down rather than assume it is obviously right. It buys: a quantity on a free event, a party
registered in one order, several events bought together, and one place where attendee details are
collected. The judgement is that a free event on this platform is not a different kind of thing
from a paid one, and the flow should stop insisting that it is.

**The waitlist offer has to move.** Today it appears inside `RegisterButton`, and only after a
registration has been refused as fully booked - so removing that button removes the only way to
reach it. Checkout refuses a full line with the same message, and that is where the offer
belongs. **Until it moves, a full event has no waitlist path on screen**, which is a regression
this ADR accepts as temporary and names so that it is fixed rather than found.

### What does not change

- **`POST /api/events/{id}/tickets` stays.** It stops being the participant's path; it does not
  stop existing. *Corrected in #155's pull request: the reason first given here - "waitlist
  promotion issues tickets through it" - was wrong. Promotion issues through
  `TicketIssuer.IssueAsync` inside `CancelTicketCommandHandler`, under the lock that frees the
  seat, and never reaches this endpoint (@ziyaberkalas, on #161). It stays because it is the
  unattributed-seat path #156's profile fill was written for, and because the race harnesses in
  `tools/` drive the shared `TicketRegistrar` through it.*
- **`Price >= 0`, zero means free, no nullable price** - ADR-0020 §3's first paragraph.
- **Nothing in the backend needs adding.** `AddToCartCommandHandler` has no price gate, and
  `CheckoutCommandHandler` issues a line at `pricePaid: @event.Price` with no gate either, so a
  zero-priced line already checks out correctly. This is a screen change and a decision, not a
  schema or API change.
- **Details are snapshotted onto the ticket at issue** (ADR-0306), never joined from the profile
  later.

### Consequences for work in flight

- **#164** (checkout issues the tickets) needs nothing for this. Its validator requires at least
  one attendee per line, which is exactly what a checkout collecting details produces.
- **#125**'s `EVENT_NOT_FREE` stays correct and becomes harder to reach, which is the right
  direction for a refusal.
- **#161 / #110** is the screen this describes, and is the work this unblocks.
- **ADR-0020 §3 is cited 22 times across 19 files, and exactly one of them has to change.**
  Counted rather than guessed, because the number is the argument: twenty-one of those cite the
  price ruling ("zero means free", "`0.00`, not a missing card"), which this amendment leaves
  standing. The one that states the withdrawn flow ruling is
  `frontend/src/app/features/events/events.models.ts:45` - *"registers exactly the way it did
  before tickets were sold - no checkout"* - and it becomes wrong the moment the screen lands.
  That ratio is the evidence that this amendment is narrow: if withdrawing §3's flow paragraph
  had meant touching nineteen files, it would have been the wrong shape.

### What the screen actually did with it

**The count held.** The one citation named above is the one that changed;
`events.models.ts:45` now reads that a free event is checked out like any other. Nothing else
in those nineteen files needed touching, which is the prediction this ADR made and the reason
it was worth counting rather than guessing.

**The waitlist offer moved in the same pull request**, so the temporary regression this ADR
accepted never actually shipped: `checkout-page.ts` offers it on a line the server refuses as
fully booked, which is the same refusal `RegisterButton` was matching on. The ADR was right
that it had to move and wrong that it would be gone for a while - it cost about twenty lines
to bring along, which was cheaper than leaving a known hole to be found later.

**`RegisterButton` itself is untouched and still in the repository.** It stopped being the
participant's path; it did not stop existing, exactly as this ADR said.

### Item 3, finished: the order says which entry is the caller (#155)

**"The caller's own entry prefilled from their profile" was only ever half true.** The screen
could prefill the name, the date of birth, the gender and the nationality from
`GET /api/auth/me`, but never the ID number: that endpoint answers with a mask and nothing else
(ADR-0104), and it is the only read of the number anywhere in the API. So a participant whose
profile already held one, buying for an event that asks for it, was refused with
`409 MISSING_REQUIRED_ATTENDEE_FIELD` for something they had already given - #155's complaint,
arriving through the door this ADR made the only one. @ziyaberkalas measured it on `develop`
and set out the options on the issue.

**Ruled by the lead on 2026-09-11: the order says which entry is the caller's own, and the
server fills that one from the profile.**

- **`CheckoutLine.SelfIndex`**, at most one per line by shape: an index rather than a flag on
  each attendee, so two "me" entries on one line cannot be expressed at all.
- **The rule registration already had, now shared.** `SelfAttendee` fills only ADR-0022's two
  deferred fields, only the ones the line's event asks for (ADR-0019 §5), and only where the
  entry left them empty - a typed passport number wins over the profile's. Registration's
  unattributed entry (#156) and checkout's marked entry go through the same method, so the two
  doors cannot drift into two answers.
- **Never inferred.** An entry the order does not mark is taken exactly as sent, however much it
  looks like the caller. The screen sets the mark only from "use my details", says so on the
  card with a "Not me" beside it, and gives it back the moment a different name is typed over
  the one it wrote - #78's boundary, kept at both ends.

**This is the one place "nothing in the backend needs adding" did not hold.** Items 1, 2 and 4
were a screen change. Item 3 needed one optional field on the checkout request, because the
server cannot tell which sent entry is the caller unless the order says so.

## ADR-0508 - The checkout screen: one route, the cart as its source, and the receipt as its last step

**Status:** accepted

The four decisions #110 said it would write down once the screen existed, plus the one the
screen turned out to need. ADR-0505 settled where the cart lives and ADR-0507 settled that
every event goes through this door; this is about the door itself.

### 1. The receipt is this screen's last step, not its own route and not a section of My tickets

#110 left this open, to be decided with @emirkanktk since My tickets is theirs. It is decided
without touching their screen at all, which is the argument for it.

**A route could not survive being visited.** The receipt is the answer to a `POST` - the list
of tickets `POST /api/checkout` returned, together with the four digits of the card, which
exist only in this browser for the length of this screen (ADR-0020 §6). A `/checkout/receipt`
that somebody bookmarked, refreshed, or reached with the back button would have nothing to
render and no honest way to get it: re-posting would buy the order twice, and reading it back
from `GET /api/tickets/mine` would produce a *list of tickets*, which is not the same thing as
*what this order did*.

**My tickets is every ticket, which is the opposite of a receipt.** It groups by event and
answers "what am I going to". A receipt answers "what just happened, and what did it cost" -
one purchase, one total, one card. Putting it there would mean teaching a screen that has no
concept of an order about `purchaseId`, and it would still be wrong for the card digits, which
the server has never seen and never will.

So: the third step of the same screen, listing the tickets grouped by event with a link to each,
the total actually paid (summed from what came back, not from the cart), and the masked card
when there was one. It ends with a link to My tickets, which is where a ticket lives afterwards.

### 2. Three steps, one route

`/checkout` renders details, then payment, then the receipt, from one component holding one
`step` signal. No `/checkout/details`, `/checkout/payment`, `/checkout/receipt`.

Same reason as above, generalised: **each step is only reachable as the result of the one
before it.** A URL for the payment step promises something a browser can type in, and what it
would find is a card form over an order that was never filled in. The steps are not places;
they are what this screen is currently doing.

The cost is the back button, which leaves the checkout entirely rather than stepping back one.
The screen answers that with its own Back, on both branches. It is a real cost and it is
smaller than three routes that lie about being reachable.

### 3. Attendee forms are built from the cart's own answer

`GET /api/cart` now carries `requiredAttendeeFields` per line (`CartLineDto`), so the screen
learns which fields each event collects from the same response that told it what the lines are.

The alternative was `GET /api/events/{id}` per line. That is one round trip per line to learn
one small set, and - the part that actually decided it - **it lets the forms disagree with the
lines they were drawn for.** Between reading the cart and reading three events, the cart can
change. One answer cannot be internally inconsistent with itself.

The addition is additive and it is a quote, not a promise, exactly as `unitPrice` already is on
the same line: what the event asks for now, re-read on every call. A cart line holds no more of
a claim on a field selection than it does on a seat (ADR-0020 §4), and what a ticket is issued
against is fixed at checkout by the event, not by the cart.

### 4. The quantity stepper is on the checkout screen as well as on the cart

#161's "done when" asks that changing a quantity **not lose details already typed for the other
lines**. That requirement decides where the stepper goes.

If quantity is changeable only on the cart, then changing one means leaving this screen, and
every attendee field typed so far is either lost or has to be kept somewhere. "Kept somewhere"
means a draft in browser storage - **including, on an event that asks for one, somebody's
national ID or passport number**. ADR-0019 §5 is that the number is collected only when an
organizer asked and is never collected-and-kept; writing it into `sessionStorage` so a
round trip to the cart survives is exactly the shape that rule exists to prevent, and a version
that excluded that one field would silently lose it on every quantity change instead.

So the change happens here, against these forms. `sync()` reconciles the form to the new cart
rather than rebuilding it: growing a line appends an empty attendee, shrinking drops the last
one, and every other line keeps every value it holds. The test that pins this fails on a
rebuild and passes on a reconcile, which is the whole of the requirement in one assertion.

Two consequences worth stating:

- **The cart is still the one source of the quantity.** The stepper calls the same
  `PUT /api/cart/{eventId}` the cart screen does and re-syncs from the answer, so the two
  screens cannot disagree.
- **The screen keeps its own line order.** `GET /api/cart` sorts by `updatedDate` descending
  and changing a quantity bumps that date, so the line just stepped up would jump to the top of
  a form somebody is halfway through. Lines stay in the order they were first drawn; new ones
  are appended.

### 5. Payment is decided before anything is asked of the server, and a lost answer is not retried

**A declined card never becomes a request.** `PaymentCardForm` decides the outcome in the
browser from ADR-0020 §6's test numbers and hands back an outcome and four digits; only
`approved` calls `POST /api/checkout`. This is #110's "a declined payment must not leave a
ticket" solved by ordering rather than by compensation: there is no window in which the payment
failed and the seats were already claimed, because there is only one call.

The other half - "a lost response must not leave two" - has no such clean answer, and this ADR
records what was done instead of pretending it does:

**A request that does not come back is treated as unknown, not as failed.** On a transport
error or a `5xx`, the screen says it could not confirm whether the order went through and
offers a link to My tickets. It deliberately does **not** offer to place the order again on
that path, because a retry is the one action that turns "we do not know" into two orders. Every
other failure - a `409` naming a line, a `400`, a `404` - is a definite no with nothing saved,
and those do return to the details step to be fixed.

**This is a mitigation, not a guarantee.** The guarantee would be an idempotency key on
`POST /api/checkout`, so a repeat of the same order is answered with the first one's tickets
rather than a second set. That is a change to the endpoint, which is #108's and not this
screen's to make, and the ten-ticket personal cap bounds the damage in the meantime. Worth
raising if checkout is ever called by anything that retries automatically; nothing does today.

### 6. A line that cannot be bought stops the order, and says so on the line

A cart can hold a line whose event has since closed or been withdrawn. The order is all or none
(ADR-0020 §5), so the server refuses the whole thing rather than that one line - and silently
dropping it here would charge the participant for four events when they asked for five.

The screen blocks instead: the line is marked, the way on is disabled, and **Remove sits on the
line itself** so the answer is one click rather than a trip back to the cart. The cart screen
still offers Checkout in that state on purpose - this screen names the line, and a disabled
button there would leave the participant to work out which of five lines is the problem.

### What this does not decide

- **Whether the two uncoded refusals get error codes.** They do not have them today, so a
  fully-booked or closed-registration line shows the server's English on a translated screen,
  and the waitlist offer depends on matching that sentence byte for byte. #186 asks for the
  codes; this screen keys on the three codes that do exist and falls through for the two that
  do not, which is what `register-button.ts` already did.
- **Whether the receipt should be printable or e-mailed.** The confirmation e-mail already goes
  out per event from `CheckoutCommandHandler` (ADR-0308), and the ticket detail screen is the
  thing anybody actually shows at a door.

## ADR-0509 - What a public feedback read carries, and what it deliberately does not

**Status:** accepted

Until now feedback has been an organizer's tool: `GET /api/events/{id}/feedback` is
`[Authorize(Roles = OrganizerOrAdmin)]`, and a participant could leave a review without ever
being able to read one. #199 puts the reviews on the event page, where a signed-out visitor
sees them. That is an authorization change and a privacy decision, not a component, and this
is the decision.

It was taken while `feedbacks` was empty, which is the whole reason it could be taken cleanly:
**nothing already written is published by it.**

### 1. A second endpoint with its own shape, not the organizer's list with the role check taken off

`GET /api/events/{eventId}/feedback/public`, `[AllowAnonymous]`, answering
`PublicEventFeedbackDto`. The organizer's `GET .../feedback` and `.../feedback/summary` are
untouched.

Relaxing the existing endpoint would have been one line and it would have made the wrong thing
easy: `FeedbackDto` carries `UserId`, so every future field added for the organizer's screen
would become public the day it was added, silently. Two endpoints means the public shape is a
type somebody has to deliberately widen, and `Carries_no_user_id_on_the_public_shape` fails
when they do.

It answers both halves in one call - the numbers over every rating, and a page of the reviews
that carry a sentence - because the section renders them together and two calls can disagree
with each other between them.

### 2. It carries the display name, the rating, the comment and the date. It does not carry the user id

The name is already what the organizer sees, and it is what a review is worth reading with -
an anonymous wall of stars is not the same page. The **user id is not on it**: nothing on
screen needs it, and it is a durable handle to a person that would otherwise be readable
without an account at all. An id in a response is a join key for whoever finds it next.

The alternative considered and rejected was an anonymous public list, with the name kept for
the organizer only. It protects more, and it costs the thing the section exists for: "Pat
said this" is a review, "somebody said this" is a rumour. The lead chose the named shape.

### 3. It applies from now on, and the form says so before anybody writes anything

We are not publishing under a rule that did not exist when the text was written. Today that
costs nothing - there are no rows - so the rule is simply that **the submit form tells the
participant their comment appears on the event page**, in all six languages, and it says it
before the box rather than after the button. The wording lands with the section itself (#199);
this ADR is what obliges it to.

If this is ever revisited with rows in the table, the same reasoning applies to those rows and
they are not swept in by an endpoint change.

### 4. An event nobody has approved answers 404 here too

The same door `GetEventByIdQueryHandler` leaves by, for the same reason: a draft answers the
code an unknown id answers, to an anonymous caller as well as to a signed-in one, because a
403 against a 404 is a confirmation that the draft exists (Rule 1). Its organizer and an admin
read it normally.

This matters more here than it looks: reviews only exist for a `Completed` event, so the case
is rare - and "rare" is exactly how a leak survives review.

### 5. A rating with no comment counts, and is not listed

`TotalCount` and `AverageRating` are over every review. `Comments.TotalCount` is how many of
them also wrote something, and only those are in `Comments.Items`. The two numbers are
different on purpose and the page shows both: a rating on its own belongs in the average, and
as a card it would be an empty box with stars on it.

### What this does not decide

- **Sorting or filtering the public list.** Newest first, one page size, no "most helpful" and
  no filter by star. The section can grow them; nothing here is in the way.
- **Replies.** An organizer answering a review in public is a feature, not a read, and it needs
  its own rules about who may edit what.
- **Moderation.** There is no report button and no hidden flag. A comment is 2000 characters of
  somebody's text on a public page, escaped by Angular's interpolation and bound nowhere near
  `[innerHTML]`; that is a rendering guarantee, not a policy one, and the policy question is
  open.

## ADR-0311 - A CAPTCHA seam, not a CAPTCHA

**Status:** accepted

Part of a purchase-flow hardening pass: the ask was a structure a real bot check could be
wired into under suspicious traffic, without adding a dependency the project does not need
today and without a real provider's key ever living in source control.

### The decision

**`ICaptchaVerifier`, one registered implementation, and that implementation always answers
`true`.** The same shape `IAiService`/`AiOptions`/`DisabledAiService` already use for the
assist feature: Application depends on the interface only, Infrastructure decides what
actually answers it, and the "off" state is a real, registered class rather than a missing
one - so the application builds, runs and is demonstrated identically to how it would with a
provider configured, because as far as any handler can tell, there is one, and it always
lets the request through.

`CheckoutCommandHandler` calls it, right after the caller is known and before anything else
about the order is even read. Checkout, not registration, cart or the waitlist: it is the one
door this pass's own investigation could not already show is safe against everything else
being hardened here, and CAPTCHA is a different kind of defense than the rest of that work -
aimed at traffic that looks automated rather than at a request that is malformed, racing, or
lying about a price. `CaptchaToken` travels on `CheckoutCommand` and `CheckoutRequest` as an
optional field nothing populates yet.

### Why a seam and not an integration

Every real CAPTCHA provider is a third-party script on the frontend and a verify call on the
backend, and this project has no established pattern for the former - no external script
tag anywhere in the codebase today. Adding one to satisfy a "be ready" requirement, for a
provider nobody has chosen and a key nobody has, would be exactly the unnecessary dependency
the request asked not to add. What is genuinely useful today is that the *decision point*
exists and is provably inert: `NoopCaptchaVerifier.VerifyAsync` always returns `true`, so
`CheckoutCommandHandler` and everything upstream of it never change when a real provider
lands.

`CaptchaOptions` is bound from configuration today (`Captcha:Enabled`, `Captcha:SecretKey`)
but nothing reads it yet - `AddCaptchaVerification` registers `NoopCaptchaVerifier`
unconditionally. That is deliberate, not an oversight: there is no second implementation for
it to switch to, and a branch with only one real arm is a branch nobody can test the other
side of. Wiring in a real provider is therefore two things, not one - the new class, and
`AddCaptchaVerification` actually consulting `IsConfigured` to choose between it and the
no-op, the same switch `AddAiIntegration` already makes for `AiOptions`. Until then the
config key stays out of `appsettings.json` (nothing reads it, and a setting nobody reads that
says "enabled" is worse than no setting) - only `user-secrets` or the environment, once a
provider exists to configure.

### Why wired into the handler rather than left unreferenced

An interface with no call site does not prove the seam is in the right place - it proves an
interface compiles. Calling it from `CheckoutCommandHandler`, even though the only registered
implementation always agrees, is what makes "the seam sits where a real check would actually
run" a checked fact rather than an assumption, and mutation-testing it (see the PR) is what
proves flipping the no-op's answer genuinely blocks checkout rather than being dead code
nobody would notice going wrong.

### What this does not decide

- **Which provider, if any.** reCAPTCHA, hCaptcha, Turnstile, or none - not decided here, and
  not blocked by anything here either.
- **What counts as suspicious traffic.** Rate-limit rejections, a burst of refusals from one
  account, anything else - a separate decision for whoever eventually configures a real
  provider and decides when to ask for a token.
- **A frontend challenge widget.** Nothing renders one; `CaptchaToken` has no producer today.

## ADR-0312 - Rate limiting on the purchase path extends ADR-0103's shape, not a new one

**Status:** accepted

ADR-0103 put `Microsoft.AspNetCore.RateLimiting` on one endpoint: forgot-password, fixed
window, partitioned per client IP. Everything else that can be hammered by script - login,
register, add-to-cart, checkout, event registration - had no ceiling at all. This closes that
gap by adding five more named policies to the same `AddRateLimiter` call and the same
`RateLimiterPolicies` class, not by introducing a second mechanism. A sixth, `Waitlist`, was
added alongside these and removed with the feature it guarded - see ADR-0314.

**Still a fixed window, for the same reason ADR-0103 gave.** None of these endpoints need
smoothing, only a ceiling a reviewer can check by reading two numbers next to the policy name.
A token bucket or sliding window would be a second kind of limiter to reason about for no
behavioural gain here.

**Two partition strategies, chosen by whether the caller has a token yet.** `AuthLogin` and
`AuthRegister` run before authentication, so they are partitioned per client IP exactly like
`ForgotPassword`. The other three - `Cart`, `Checkout`, `EventRegistration` - sit
behind `[Authorize(Roles = Roles.Participant)]`, and `app.UseRateLimiter()` in `Program.cs`
already runs after `app.UseAuthentication()`/`app.UseAuthorization()`, so `HttpContext.User`
carries the caller's claims by the time the partition key is read. Partitioning those four by
the JWT `sub` claim (`PartitionByCaller`, falling back to the connection's IP only if the
claim is somehow absent) rather than by IP means two participants behind the same NAT or
office network do not share one bucket, and one participant cannot exhaust another's window by
sharing a network. This was checked against a running instance, not just reasoned about: two
different participants' tokens from the same `localhost` connection were used to exhaust one
account's `Checkout` window and confirm the other account's was untouched.

**Why `TicketsController.Register` gets a policy called `EventRegistration` instead of
`Register`.** `AuthController.Register` and `TicketsController.Register` are two different
actions on two different controllers that happen to share a method name. A policy named
`Register` would compile against either without a hint that it was wired to the wrong one;
naming it for what it actually guards removes that ambiguity at the call site.

**The starting numbers are deliberately generous, not tuned, and read from configuration
rather than fixed in `Program.cs`.** Ten logins per five minutes, five registrations per
fifteen, thirty cart writes per minute, ten checkouts and ten event registrations per minute -
each partitioned per caller or per IP as above, and each its own
`RateLimiterLimits` property (`EventTicket.API.Common`) so a number can be revisited on its
own later without touching the others. These are a ceiling against scripted abuse, not a
throttle a real participant should ever feel during normal use of the app - except on a
development machine, where several seeded accounts commonly sign in from the same `localhost`
IP in quick succession and would otherwise share `AuthLogin`'s one bucket.
`appsettings.Development.json` raises `AuthLogin` and `AuthRegister` for exactly that reason,
the same way a developer would turn any other setting up for their own machine rather than the
limiter needing to detect "is this a development machine" itself.

**`Cart` guards all three cart-editing actions, not only the add.** `POST /api/cart`,
`PUT /api/cart/{eventId}` (the steppers) and `DELETE /api/cart/{eventId}` share the one
policy and its one bucket - a participant editing a line by hand exercises the same endpoint
family a scripted add would, and splitting them into three separate ceilings would only make
three numbers to keep in sync instead of one.

**No automated test covers this, matching `ForgotPassword`'s own precedent.** This repository
has never had an automated test for a rate-limit window - `RateLimiterPolicies.ForgotPassword`
has none either - because asserting a fixed window without a fake clock means either a slow
test or a brittle one. `docs/TESTING.md` gains a manual verification recipe (a short curl
loop against each policy) instead, matching the discipline already applied to the endpoint
this one extends.

### What this does not decide

- **Per-endpoint tuning from production traffic.** The numbers above are a starting ceiling;
  nothing here commits to them being final.
- **A distributed limiter.** `AddRateLimiter`'s in-memory partitions reset if the process
  restarts and do not share state across instances. Fine for this deployment today; the first
  time the API runs as more than one instance, this needs revisiting the same way any
  in-memory state would.
- **CAPTCHA or any other secondary signal.** This is a request-count ceiling only. ADR-0311
  covers the separate, still-inert CAPTCHA seam.
- **A reverse proxy in front of the API.** Nothing here calls `UseForwardedHeaders`, so the
  two IP-partitioned policies (`AuthLogin`, `AuthRegister`, and `ForgotPassword` before them)
  key on `HttpContext.Connection.RemoteIpAddress` directly. That is correct today - nothing
  puts a proxy in front of this API - and would become wrong the day something does: every
  caller behind the proxy would then share its one IP and its one bucket. Whoever adds a proxy
  needs to add `UseForwardedHeaders` (and trust only that proxy's `X-Forwarded-For`) in the
  same change, not discover this note afterward.

## ADR-0313 - An `Idempotency-Key` header, not a client-generated request id folded into every body

**Status:** accepted

Checkout and event registration both issue tickets from a `POST`, and nothing before this
stopped a resubmitted request from genuinely buying a second time - a double-tapped button, a
mobile network that retries a timed-out request itself, or a participant who sees no
confirmation and presses Pay again. Neither is the race `IRowLock` already guards: two
*different* requests correctly contending for the same seat is working as designed, and two
copies of the *same* request each succeeding is the actual gap.

#185 landed after this ADR was first written and independently closes the identical-attendee
case of that gap: since #185, a resubmit that repeats the same attendee is refused outright,
`409 DUPLICATE_ATTENDEE`, whether or not it carries a key. What a key still changes is *how*
that resubmit is answered. Without one, the caller's second attempt is a plain refusal - correct,
but indistinguishable from a first-time mistake, and the caller has to go find the ticket their
first attempt already bought. With one, the same resubmit gets that original ticket back instead,
`201` again, a live re-read rather than a new refusal - and a resubmit that is truly concurrent
with the first, rather than merely resubmitted after it, gets `409 IDEMPOTENCY_KEY_IN_FLIGHT`
instead of racing the attendee guard for the answer.

**A header, carried optionally into the command rather than made a required body field.**
`CheckoutCommand`/`RegisterForEventCommand` both gained an optional `IdempotencyKey` (default
`null`) implementing a new `IIdempotentRequest` marker interface, read from the `Idempotency-Key`
HTTP header by their controllers. Absent, both commands behave exactly as they did before this
ADR - every existing caller, and every other command, is untouched. This is deliberately the
opposite shape from a required field: making it mandatory would have meant a breaking change to
two contracts for a caller that does not need it yet, and the frontend is the only caller there
is today.

**One pipeline behavior, not four handler edits.** `IdempotencyBehavior<TRequest, TResponse>`
sits in the MediatR pipeline, registered in `DependencyInjection.AddApplication` between
`ValidationBehavior` and `AuditLoggingBehavior` - after validation, so a request that fails
validation never claims a key; before audit logging, so a replayed response is returned before
the handler or `AuditLoggingBehavior` ever run, and nothing is recorded twice for one purchase.
Neither `CheckoutCommandHandler` nor `RegisterForEventCommandHandler` know this exists.

**The claim is a row, not an in-memory lock.** `IdempotencyKey` (`UserId`, `RequestName`, `Key`,
`RequestHash`, `CompletedAt` nullable, `TicketIds`) with a unique index on
`(UserId, RequestName, Key)` - the same shape `PasswordResetToken` already established for "one
row, looked up by exact value, a nullable timestamp for whether it is spent." Scoped to the
caller and the request type, so the same key value sent by two different users, or reused for a
different kind of request, claims a different row rather than colliding.

**Three outcomes for a key that already has a row, and only one of them replays:**

- **Completed, same request body** (matched by `RequestHash`, a SHA-256 of the serialized
  request) - a replay, rebuilt from `TicketIds` rather than a stored response (see below). The
  handler never runs a second time.
- **Completed, different request body** - refused, `IDEMPOTENCY_KEY_REUSED`. The key means "the
  same attempt," not "a token that authorizes anything sent under it" - reusing one for a
  different order is a caller bug the API says so about rather than silently answering for the
  wrong request.
- **Not yet completed** (`CompletedAt` still null) - refused, `IDEMPOTENCY_KEY_IN_FLIGHT`. A
  concurrent duplicate arrived while the first attempt was still being handled; there is nothing
  yet to replay.

**A replay is rebuilt from the ticket ids the first attempt issued, not a stored copy of the
response.** The row keeps only `TicketIds` (a JSON array of `Guid`) - not the earlier design,
which stored `JsonSerializer.Serialize(response)` whole: every attendee's name, date of birth,
gender and nationality, and the QR image that gets its holder through the door, kept a second
time with nothing ever expiring it. Found in review: ADR-0019 §5's rule for these details is to
hold less of it, not to hold it more carefully, and a stored response also meant a replay could
answer `"status": "Active"` for a ticket cancelled since the first attempt. `IdempotencyBehavior`
now rebuilds a replay by sending `GetTicketDetailsQuery` for each stored id - the same query
`GET /api/tickets/{id}` already uses - so a replay reads the ticket live and reflects whatever
its current state actually is. This is why only requests answering with
`IReadOnlyList<TicketDetailsDto>` can use this behavior today: `IdentifyForReplay` has to know
the shape well enough to extract an id from it, and `CheckoutCommand`/`RegisterForEventCommand`
are the only two that do. A third idempotent request with a different response shape needs this
behavior taught how to identify and rebuild it - deliberately not a silent fallback to storing
the response wholesale again, which is the thing this redesign moved away from.

**Claiming a brand-new key races the same way a duplicate cart line already does** - two
requests reading "no row yet" and both inserting is answered by the unique index, not by a
lock: the behavior inserts and saves immediately, and a second copy
losing that race gets `IdempotencyPersistenceConflicts.MapDuplicateClaimRace` mapping the
`23505` straight to `IDEMPOTENCY_KEY_IN_FLIGHT`, the same refusal the pre-check above answers
with when it wins the read. Checked live rather than only reasoned about - see
`tools/race-checkout-idempotency.py` in `docs/TESTING.md`.

**Freeing a key after a failed attempt uses raw SQL, not the tracked `DbSet`.** When `next()`
throws, `IApplicationDbContext.DeleteIdempotencyKeyAsync` deletes the claimed row directly
(`DELETE FROM idempotency_keys WHERE id = ...`) rather than `context.IdempotencyKeys.Remove(...)`
followed by another `SaveChangesAsync`. The handler that just threw may have left other entities
staged on the same tracked `DbContext` - mid-way through `TicketRegistrar`, before `IRowLock`'s
own transaction rolled back - and a second `SaveChangesAsync` through the change tracker would
try to flush those too, on a connection whose transaction state the behavior does not control.
Raw SQL touches exactly the one row this behavior owns and nothing else. Not provable against
the in-memory test database, which does not support relational raw SQL at all -
`EventTicket.Tests`' `TestApplicationDbContext` overrides the method with an equivalent tracked
delete for that reason alone, and the real path is proven live the same way `PostgresRowLock`'s
locking is.

**The frontend generates the key, once per checkout attempt.** `CheckoutPage.toPayment()` calls
`generateIdempotencyKey()` when the participant reaches the card step, `place()` sends whatever
was minted, and it is cleared on `backToDetails()` and once an order succeeds - so retrying the
*same* attempt (a network hiccup, a double-tap on Pay) resends the same key, while a refused
order that sends the participant back to details and forward again mints a fresh one for what is,
from the caller's own side, a new attempt. `RegisterForEventCommand`'s own header support exists
on the backend for the same reason `CaptchaOptions` (ADR-0311) exists ahead of a provider: the
free-registration screen already has its own double-click guard (`RegisterButton`'s synchronous
`busy()` check) and nothing forced it to grow a second mechanism for the same problem today - the
header is there, wired and tested, the day something does.

**`generateIdempotencyKey()` falls back to `crypto.getRandomValues` when `crypto.randomUUID` is
missing.** Found in review: `crypto.randomUUID()` needs a secure context - HTTPS, or
`localhost` - and is `undefined` anywhere else on plain HTTP (an address on the local network, a
hostname). Without a fallback, `toPayment()` would throw there and nobody could reach the
payment step at all. `crypto.getRandomValues` carries no such restriction, so a v4-shaped UUID
is built from sixteen random bytes by hand instead - the version and variant bits are the only
two bytes that matter for shape, the rest is just hex formatting.

### What this does not decide

- **Expiring an abandoned claim.** A row whose owning request crashed between claiming the key
  and either finishing or freeing it (a killed process, a dropped connection) sits with
  `CompletedAt` null forever, and every retry with that key answers `IDEMPOTENCY_KEY_IN_FLIGHT`
  indefinitely rather than eventually being allowed through. Not handled here - it needs a
  decision about how long "in flight" is allowed to mean, and this ADR does not make one.
- **A second way a claim can outlive its request.** The point above covers a crash between
  claim and completion. Symmetrically, if the *final* `SaveChangesAsync` - the one that writes
  `CompletedAt` and `TicketIds`, after the handler has already committed the tickets - itself
  fails (a dropped connection at exactly that moment), the tickets exist but the claim is
  stuck `IDEMPOTENCY_KEY_IN_FLIGHT` forever, the same open question as the first case and not
  a new one this ADR answers either.
- **`RequestHash` is a plain `SHA-256` of the whole request, identity number included.** Not
  the number itself, but an eleven-digit number with the rest of the request body known (event
  id, name, everything but the number) is cheap to recover offline by hashing every candidate
  and comparing - fast enough on ordinary hardware to not need the actual database, only a
  captured hash. Two ways to close it were considered and both deferred rather than picked
  under review pressure: an HMAC over the same bytes with a server-side key defeats offline
  brute-forcing, but Application has no server secret it is allowed to reach for (the JWT
  signing key lives in Infrastructure, and reaching past that boundary for this would be the
  same layering violation `IAppUrlProvider` exists to avoid elsewhere); stripping `idNumber`
  from the hash source before hashing avoids the new dependency, but weakens what "reused"
  actually catches - two requests differing *only* in the id number would then hash equal and
  replay the first one's ticket instead of being refused as reused, silently accepting a
  changed identity number under an unchanged key. Both are real trade-offs, not obviously
  better than the other, and are left for whoever picks a provider for ADR-0311's CAPTCHA seam
  to revisit at the same time - that work already has to decide where a first real server
  secret lives.
- **Wiring the frontend header into event registration.** The backend command and controller
  both accept one; no screen sends it yet.
- **A distributed claim.** The unique index is what actually serializes two concurrent claims;
  nothing here assumes single-instance in the way ADR-0312's in-memory rate limiter does, but
  nothing here has been run against more than one API instance either.

## ADR-0314 - The waitlist is removed, not hidden, and `CancelTicketCommandHandler` loses its lock along with it

**Status:** accepted

Product decision (#234): joining a full event's queue and being promoted automatically when a
ticket frees up is coming out of the app. This removes it end to end rather than gating it
behind a flag - `WaitlistEntry`, its table, `WaitlistController`, the `Waitlist` feature folder
(`JoinWaitlist`/`LeaveWaitlist`/`GetMyWaitlistEntries`), the `Waitlist` rate-limiter policy
(ADR-0312), the register-button and checkout-page offers, and the promotion branch in
`CancelTicketCommandHandler` that ADR-0302 designed. ADR-0302 is marked superseded above rather
than deleted - the race it measured and the reasoning for reusing `IRowLock.OnEventAsync` are
still a correct account of a problem this codebase no longer has, and a reader who finds
`WaitlistEntries` in an old migration or an old ADR reference can follow the pointer here rather
than wonder whether something was missed.

**The removal is not just deleting the promotion branch - `CancelTicketCommandHandler` no
longer takes a row lock at all.** ADR-0302's entire case for reusing `IRowLock.OnEventAsync`
was "the promotion decision needs the event serialized against another cancellation on it."
Cancelling a ticket does not itself contend on anything: it frees a seat rather than claiming
one, and the only other thing that could race a cancellation - a check-in landing on the same
ticket - is a single-row concern `Ticket.Version`/`xmin` already answers correctly, lock or no
lock. With the promotion gone, nothing in `CancelTicketCommandHandler` reads a second row under
the lock any more, so the lock was guarding a decision that no longer exists rather than
anything about the cancel itself. `CancelTicketCommandHandlerTests.cs`'s remaining coverage
(ownership, status, the audit trail) asserts nothing about locking or waitlist state, because
there is neither left to assert about - but a passing suite only shows the reasoning is
internally consistent, not that it survives a real race, and this repo does not accept that
substitute (`docs/TESTING.md`).

**Raced rather than only reasoned about, since this claim is exactly the shape ADR-0300 warns
against trusting on paper.** A capacity-1 event, one participant holding the only ticket: their
own cancel and a second participant's registration fired at once, both started before either is
awaited, against the real database, 8 trials:

```
cancel / register                          active tickets after
  204 / 409                                  0
  204 / 409                                  0
  204 / 409                                  0
  204 / 201                                  1
  204 / 201                                  1
  204 / 409                                  0
  204 / 201                                  1
  204 / 201                                  1
  ... 8 of 8 clean, never more than 1 active ticket on a capacity-1 event
```

Both outcomes are correct and both appear, depending on which side's transaction reads the
ticket count first - a registration racing a cancel for the seat it is in the middle of
freeing is not a bug to prevent, it is a coin flip to allow. What the trials rule out is the
one outcome that would matter: two active tickets on a one-seat event. None of the eight
produced it. A second check - two participants each cancelling their own ticket on the same
capacity-2 event at the same instant - completed with no delay and no deadlock, both `204`,
final count `0`, confirming two cancels on different tickets of the same event never contend
on anything now that neither takes the event lock.

**A new migration drops the table; the old ones are not rewritten.** `AddWaitlistEntries`
(2026-09-02) and every migration after it that touched an unrelated table stay exactly as they
were - `DropWaitlistEntries` is a new migration on top, the same discipline this repo already
uses for every other schema change (add, never edit history). `IApplicationDbContext` and
`ApplicationDbContext` both drop the `WaitlistEntries` `DbSet`; `WaitlistEntryConfiguration` is
deleted rather than left unregistered, since an `IEntityTypeConfiguration` nothing applies is
dead code, not a seam.

**What a full event answers with now.** Registration still refuses a full event with `409`
`FULLY_BOOKED` (`TicketRegistrar`, unchanged) - that refusal never depended on the waitlist
existing, only on there being nothing to offer instead. Checkout's own `FULLY_BOOKED` refusal is
unaffected the same way. Neither screen offers a second action on that refusal any more; the
message is the whole answer.

### What this does not decide

- **A different way to be notified when a seat frees up.** This removes the mechanism that
  existed, not the general idea - if the product decides seat availability should be
  communicated some other way later, that is a new decision, not a revival of this one.
- **`PurchaseAttemptLoggingBehavior`'s coverage of `AddToCartCommand`, `RegisterForEventCommand`
  and `CheckoutCommand`.** Those three doors are unaffected; only the `JoinWaitlistCommand`
  branch is gone, because the type it matched no longer exists.

## ADR-0315 - A "most favourited" row, built from counts alone, with the caller's own favourites excluded

**Status:** accepted

Taken at the project lead's request: a social-proof row - "other people's favourites" on My
favourites, "most liked events" on the cart - as a cross-sell nudge, the same shape a shopping
site's "customers also liked" or "trending now" row is. `GET /api/events/trending` answers it,
`GetTrendingEventsQueryHandler` groups `favourites` by `EventId` and counts.

### 1. No denormalized counter - the count is computed on read, from `favourites` alone

`Favourite` carries no count anywhere, and none was added. A `GROUP BY EventId` over the table
is cheap at this scale (the same reasoning `GetEventCitiesQueryHandler` already applies to
computing its own list live rather than caching it), and a stored counter is a second number
that can drift from the rows behind it - a classic source of "the count says 4 but only 3 rows
exist" bugs that this table has no mechanism to catch if the counter and the rows ever disagree.
Revisit only if this query is ever measured as slow, not before.

### 2. `AllowAnonymous`, the same reasoning as the rest of the public catalogue

`GET /api/events` and `GET /api/events/cities` are both open to a signed-out visitor, on the
grounds that a catalogue nobody can read until they have an account is a shop with the shutters
down (`EventsController`'s own doc comment). This row sits next to both of them for the same
reason - a visitor deciding whether to make an account is exactly who social proof is for.

### 3. The caller's own favourites are excluded, not just deduplicated against them client-side

The row is titled "what OTHER people like" on both screens it appears on. Left in, an event the
caller already favourited would earn its own recommendation back to them - technically correct
and instantly recognisable as pointless, the way a shop that suggests you buy the thing already
in your basket reads as not paying attention. Excluded server-side rather than filtered out of
a fixed-size list by the frontend afterwards, which could hand back fewer than `take` cards even
when enough qualify once the caller's own favourites are set aside.

### 4. Only `Published` events, regardless of how many people favourited them before or since

A favourite outlives the event's own status (`Favourite`'s own doc comment: cancelled, sold out,
still favourited). This row exists to sell tickets, not to record history - nothing that cannot
be bought belongs in a cross-sell row, however many people liked it while it still could be.

### 5. Ties break on event id, not on whatever order the query plan happens to produce

`OrderByDescending(Count)` alone leaves equally-favourited events - the common case early on,
before any one event has pulled ahead - in an order nothing pins, including at the `take`
cut-off, where it decides which tied event is shown at all rather than merely what order it
shows in. `ThenBy(EventId)` makes a re-run repeat the same row, not a different one.

### What this does not decide

- **Any change to `Favourite` itself, or to the existing `GET /api/favourites/mine` endpoints.**
  This is a new read over the same table, not a change to what favouriting means or does.
- **A recommendation engine.** This is a single global ranking (most-favourited, published,
  not already the caller's own) - nothing here is personalised beyond that one exclusion, and
  nothing here decides whether it ever should be.

## ADR-0510 - The page photograph is site-wide, on `body`, with its own pair of on-photo tokens

**Status:** accepted

Started as a home-page-only photograph, confined to a `:host::before` on the home component
(#243's own first description). Two rounds later it moved to `body` and now sits behind every
route - `--page-photo` swaps per theme through the same mixin ADR-0301 already uses for the rest
of `styles.scss`'s tokens, `body` carries it with `background-color` underneath as a fallback
ground while it loads or if it never does.

### 1. No opaque panel added under a page's own heading or lead

The alternative tried and rejected: give every page root the same solid `--colour-background`
plate every page's own content already sits on, so nothing behind the text ever changes. This
read as 18 near-identical white/near-black rectangles stamped over the photograph, front to
back on the way to landing here - the opposite of the point, which is that the photograph is
visible. Kept instead: `.card`, `.note` and `.field__control` already carry their own opaque
surface (ADR-0301 predates this and never needed to say so, because nothing sat outside one
before). The **few lines that do** - a page's `<h1>`, its lead paragraph, a back link - draw
straight onto the photograph.

### 2. Two tokens for those lines, not a literal per screen

`--colour-on-photo` and `--shadow-on-photo`, alongside `--page-photo` in the same mixin.
Tried first as a literal per component (`color: #fff; text-shadow: 0 1px 2px rgb(0 0 0 / 85%),
0 0 12px rgb(0 0 0 / 55%);`, repeated in eighteen files) - keeps whichever theme's value it was
written under when the page switches, which is exactly what broke first: light theme measured
1.01:1 with the dark-theme literal still in place. As tokens, both themes' text and shadow
travel through the same mixin `--page-photo` does, and a route not yet reviewed for this cannot
silently carry the wrong theme's colour the literal version could.

### 3. Light theme also gets a scrim; dark theme does not

A halo shadow alone reached 4.5:1 in dark theme (measured, worst 15.17:1 on real routes) but not
in light theme, where the photograph is pale and a dark-on-light halo has less to push against -
measured as low as 1.01:1 on `/admin/venues` with the halo alone. `--scrim-on-photo` is a
translucent plate of the page's own ground colour behind each on-photo line in light theme
(`rgb(250 246 239 / 72%)`), and `transparent` in dark theme, where it is not needed. Doubling the
shadow itself (a tight near-opaque ring plus a wider soft glow, both themes) closed most of the
gap; the scrim is what closes the rest without becoming the same opaque panel section 1 rejects -
it wraps only the text's own `fit-content` box, not the page around it.

### 4. The header is neither: one variant sits on the photo, the other never did

Sections 1-3 are for a page's own content, which the header is not: it is a fixed brand
element with five short, densely-packed lines (`app-header.scss`), not one heading and a lead.
Its two variants diverge instead of sharing one answer. `.app-header--over-hero` (`/` only) is
meant to sit on the photograph, so it keeps its translucent diagonal wash and gets a flat,
theme-appropriate scrim behind it (#255) to guarantee a floor under how dark or light the
photograph can ever leave it - the same halo-vs-scrim tradeoff as section 3, decided the same
way. The in-flow header (every other route) was never built to sit on a photograph at all - its
`--hdr-*` text colours were picked against a solid ground from the start (#250), moving the
photo onto `body` just took that ground out from under it. So it gets that ground back outright
(`background-color: var(--colour-background)` on the in-flow selector) rather than a second set
of photo-tuned colours: the one case on this page where the answer is "give the surface back,"
not "recolour the text for the surface that's there now."

### What this does not decide

- **Whether a future route added to the app needs its own on-photo review.** It does, the same
  way any new UI needs its own contrast check - this ADR fixes the pattern to reach for, not a
  guarantee that reaching for it is automatic.
- **The photographs themselves**, their licensing, or their file size - unchanged from #243's
  own description, and not a decision this ADR revisits.

## ADR-0316 - Approving an organizer's account is a separate decision from approving their event

**Status:** accepted

Organizer accounts were created only by `DatabaseSeeder`, which does not run outside
Development - there was no self-service way to become an organizer. Registration now accepts
a second shape, `POST /api/auth/register-organizer`, that creates a `User` with
`Role = Organizer` instead of hard-coding `Participant`.

**Why the new account starts unapproved rather than trusted immediately.** ADR-0016 already
gates the other end of the same worry: nothing an organizer writes reaches a participant
without an Admin approving the event first. That gate assumes the organizer submitting the
event is who the team already vetted - true when every Organizer account came from a seed
script or an Admin typing one in by hand, not true the moment anybody can create one from the
sign-up page. `User.IsApproved` closes that gap at the account level, defaulting `true` so
every existing account - seeded or real - is unaffected, and set `false` only by
`RegisterOrganizerCommandHandler`.

**Why this is a second queue and not a filter on the first.** The event-approval queue
(`GET /api/events/pending-approval`, `admin-approvals`) answers "should this specific event go
public" - an Admin reading a title, a description, a schedule. Account approval answers "should
this person be allowed to run events on this platform at all" - a different question, asked
once per organizer rather than once per event, and not something the event-approval screen's
shape has anywhere to show. Bolting a second concept onto `EventStatus` or onto that screen
would have made both harder to read for no shared benefit; `GET /api/organizers` and
`POST /api/organizers/{id}/approve` (`OrganizersController`, `admin-organizers`) are their own
surface instead.

**Why the gate is only on submitting an event, not on signing in or drafting one.** An
unapproved organizer can sign in immediately and reach `/organizer/dashboard` - the account is
real, just not yet trusted with anything public. `SubmitForApprovalCommandHandler` is where a
draft stops being private, so that is where `IsApproved` is checked: an unapproved organizer
can draft, edit and delete on their own account's word, but the room-claiming, publicly-visible
step needs an Admin to have looked at the account first, same as ADR-0016 needs one to look at
the event. Signing in without that check would leave a pending organizer nothing useful to do;
gating the whole account would make `/organizer/dashboard` pointless to visit before approval.

**Why `IsApproved` rides a JWT claim instead of a fresh database read.** `Role` already
answers the same kind of question - "what is this caller allowed to do" - from a claim on the
token rather than a `Users` lookup on every request, and every existing authorization check in
this codebase trusts that claim for the token's lifetime (`ICurrentUser.Role`, `EventRules
.CanBeManagedBy`). `IsApproved` follows the same convention rather than becoming the one
authorization fact in the application that is re-read from the database while everything else
is not. The consequence is the same one `Role` already has: approving an organizer does not
retroactively fix an access token issued before the approval - the next refresh or sign-in
picks it up, same as a role change would.

### What this does not decide

- **A "rejected" organizer-account state, or a reason field for it.** Only pending and
  approved exist. Rejecting an organizer account outright was not asked for; if it is later,
  that is a new decision; a bare `IsApproved` becoming a status enum belongs with it.
- **Whether `RegisterOrganizerCommandHandler` and `RegisterCommandHandler` should share more
  code.** The two are close to identical - it was flagged in review as worth a shared base if a
  third registration shape ever appears, not decided here.
