# Business rules

The twelve rules from the brief, where each one is decided, and where it is guaranteed.

"Decided" is the code that answers the caller. "Guaranteed" is what stops a race from
getting past it. A rule with only the first column is a bug waiting for two people to click
at once - see ADR-0011.

| # | Rule | Decided in | Guaranteed by | State |
| --- | --- | --- | --- | --- |
| 1 | An event no Admin has let through is invisible to participants - a draft **and** a submission waiting for approval. A cancelled event is off the **catalogue** (list, cities, cart, waitlist, reports) but still open to its organizer, an Admin, and anyone holding a non-cancelled ticket | `EventRules.IsVisibleToParticipants` | `Where` in `GetPublicEventsQueryHandler` and `GetEventCitiesQueryHandler`; `GetEventByIdQueryHandler` answers 404 unless the caller can manage the event or holds a seat; organizer `mine` includes cancelled rows | **done** |
| 2 | Capacity is never zero or negative | `EventRules.IsCapacityValid`, the create and update validators | `ck_events_capacity_positive` | **done** |
| 3 | An event cannot be published above its venue capacity | `EventRules.FitsInVenue`, checked on create, update and submission - submitting is where the room is claimed (ADR-0206) | `VenueRules.CanResizeTo` stops the venue shrinking underneath it | **done** |
| 4 | No ticket once capacity is full | `TicketRules.HasSeatsLeft` | `SELECT ... FOR UPDATE` on the event row, see ADR-0300 | **done** |
| 5 | At most ten tickets per person per event, counting only seats still held (replaces "no second registration" - ADR-0306) | `TicketRules.IsWithinPersonalCap`, in **both** handlers that issue a ticket: `RegisterForEventCommandHandler` and `CancelTicketCommandHandler`'s waitlist promotion | `SELECT ... FOR UPDATE` on the event row, the same lock Rule 4 uses - a unique index cannot express "at most ten" | **done** |
| 6 | A cancelled ticket cannot check in | `TicketRules.CanBeCheckedIn` | ticket status read under `xmin` | **done** |
| 7 | A checked-in ticket cannot be used again | `TicketRules.CanBeCheckedIn` | unique index on `check_ins.ticket_id` | **done** |
| 8 | No registration once the window closes | `EventRules.IsRegistrationOpen` | - | **done** |
| 9 | No feedback before the event is completed | `FeedbackRules.IsEventReviewable` | - | **done** |
| 10 | Only somebody who registered may leave feedback | `FeedbackRules.HasAttendingTicket` | - | **done** |
| 11 | An organizer manages only their own events | `EventRules.CanBeManagedBy` | every event command; the organizer list filters on the token | **done** for events |
| 12 | An assist failure blocks nothing | `AiResult`, `DisabledAiService` | - | **done** |

The rules the implementation added, which the brief did not name. **These are deliberately not
numbered**: the twelve above are the brief's, they are cited by number from code comments, and a
list that grows would renumber those citations out from under them.

| Rule | Decided in | Guaranteed by |
| --- | --- | --- |
| A participant cannot register for anything until their profile carries a date of birth and a gender | `ProfileRules.IsComplete`, read by `RegisterForEventCommandHandler` before any lock is taken, and surfaced on `CurrentUserDto` so the screen can say so first | **- nothing, and deliberately nothing.** All four profile columns are nullable and have to be: an account exists from sign-up, which asks for none of them, so no `NOT NULL` could hold without refusing to create accounts. Nor is there a race to guard - the rule is about the caller's own row, so the worst a badly-timed profile edit can do is refuse a registration that succeeds on retry, never let an incomplete one through. ADR-0022 narrowed this to the two fields every event collects; nationality and the ID number are checked per registration instead (ADR-0019 §5) |
| One review per participant per event | `SubmitFeedbackCommandHandler` | unique index on `feedbacks (event_id, user_id)` |
| A rating is a whole number from 1 to 5 | `SubmitFeedbackCommandValidator` | `ck_feedbacks_rating_range` |
| Only an `Active` ticket can be cancelled | `TicketRules.CanBeCancelled` | ticket update carries `xmin`, so a ticket checked in a moment earlier loses the race with a `409` rather than being silently cancelled |
| No two events hold the same venue at the same hours | `EventRules.Overlaps` and `VenueAvailability` | `PostgresVenueScheduleLock` - a row lock on the venue, so two submissions cannot both read "free" (ADR-0203) |
| One waitlist seat per participant per event | `JoinWaitlistCommandHandler` | `ux_waitlist_entries_event_user` - the sequential check above the insert catches the ordinary case, and the loser of a genuine race (two joins landing at once) gets the same `ALREADY_ON_WAITLIST` refusal from `WaitlistPersistenceConflicts` rather than a generic constraint-violation 409, so a client sees one answer regardless of which path caught it |
| The oldest waiting participant is promoted first, and only once | `CancelTicketCommandHandler` | `SELECT ... FOR UPDATE` on the event row - the same lock capacity uses, so two concurrent cancellations cannot both promote the same entry (ADR-0302) |
| An event always collects a first name and a surname | `AttendeeFieldRules.Normalize`, on create and update | - the set is normalized before it is written, so an empty selection cannot be stored |
| The attendee details an event collects are fixed once it leaves `Draft` | `EventRules.RequiredFieldsAreMutable`, `UpdateEventCommandHandler` | - a handler rule; the only way out of `Draft` is the organizer's own submission or an Admin, so there is no race to guard (ADR-0207) |
| Registering several attendees at once is all-or-none | `TicketRules.HasSeatsLeftForParty`, `RegisterForEventCommandHandler` | the same `SELECT ... FOR UPDATE` as Rules 4 and 5 - one check against the whole party's size, one batched save, so a party that does not fit leaves zero tickets rather than some (ADR-0306) |
| A date of birth is a real one: 1900 or later, in the past, at least 13 years ago | `ProfileRules.IsPlausibleDateOfBirth`, read by `UpdateCurrentUserCommandValidator` | - a validator rule on the caller's own row. `MinimumAge` was always there; the 1900 floor is `ProfileRules.EarliestDateOfBirth` (#158), which is what stops `1400-01-01` being stored because a year was typed into wrong. Both are typo guards and neither claims anything about human lifespan |
| An identity number has the shape the nationality it belongs to actually uses | `ProfileRules.IsPlausibleIdentityNumber`, read by `UpdateCurrentUserCommandValidator` | - a validator rule; the column is `varchar(50)` and the rule is stricter, so nothing can overflow it. **See the ruling below** |
| A priced event cannot be registered for, or waitlisted for, outside checkout | `RegisterForEventCommandHandler` and `JoinWaitlistCommandHandler` both refuse when `Event.Price > 0` (`EVENT_NOT_FREE`) | - a handler check on both free-issuing doors; a waitlist promotion reuses `TicketIssuer` the same way registration does, so gating only one door would leave the other open (ADR-0020 §3, ADR-0307) |
| A participant can favourite an event at most once | `AddFavouriteCommandHandler` | `ux_favourites_user_event` (#106) |
| A ticket with the same attendee details cannot occupy a second seat at the same event | `TicketRules.AreTheSameAttendee`, in `TicketRegistrar` (registration and checkout) | the same `SELECT ... FOR UPDATE` as Rules 4 and 5 - the existing held rows are read under the event lock, so two parties cannot both read "free" for the same person |
| The reviews of an event nobody has approved are not readable by a stranger | `GetPublicEventFeedbackQueryHandler`, which reuses `EventRules.IsVisibleToParticipants` and answers the 404 an unknown id answers rather than a 403 | - a read of the event's own status, and the same door `GetEventByIdQueryHandler` leaves by, so the reviews cannot be more visible than the event they are about (ADR-0509) |

## The identity number: what "TC kimlik or passport number" was decided to mean

ADR-0019 §5 named this field *"a TC kimlik **or** passport number"* and settled the two things
that mattered then - it is collected only when an event asks, and it is masked on the way back.
It said nothing about what may be typed into it, and the validator had one rule:
`MaximumLength(50)`. So `abcdefg` was a valid identity number, and so was a single digit (#158).

The rule now depends on `Nationality`, which is on the same command:

| Nationality | Accepted |
| --- | --- |
| `Turkiye` | exactly **11 digits**, ASCII |
| anything else, including `Other` | **6 to 20** ASCII letters and digits |
| none given, with a number sent | refused - the number is not judged at all until it is known whose it is |

**Why keyed on nationality.** The two formats do not overlap and there is no single expression
that refuses letters for a Turkish number while allowing them for a French passport. `AB1234` is
a perfectly good passport number and not a TC kimlik number, and no context-free rule can say
both. This is the reason the profile form asks for the two together.

**Why the third row.** Without it there is a hole big enough to drive the original bug through:
a participant with no nationality set could still type `abcdefg` and have it stored, which is
the exact complaint. Refusing is cheap because the two fields are always presented together.

**Why no checksum, deliberately.** A TC kimlik number carries one, and checking it would catch a
transposed pair of digits that the length rule waves through. It is not checked, for two
reasons. Verifying an identity number implies this system can say whether a person is real, and
it cannot - the field is a snapshot on a ticket (ADR-0306), never checked against anything. And
the guard being bought here is a **typo guard**, the same kind as `EarliestDateOfBirth` above,
not an authentication of identity. `tools/` fixtures and `docs/API_CONTRACTS.md` both use
`12345678901`, which is eleven digits and fails the real checksum; that is a symptom of the
distinction, not the reason for it. Revisit it if this ever stops being a demonstration system.

## Where the rules live

`Domain/Rules` holds them as pure functions taking everything they need as arguments. That
is what lets the submit handler, the read model that decides whether to enable the form, and
the tests all get the same answer, instead of three slightly different opinions written
three weeks apart.

```csharp
public static bool CanSubmit(EventStatus eventStatus, TicketStatus? ticketStatus, bool alreadySubmitted) =>
    IsEventReviewable(eventStatus)
    && HasAttendingTicket(ticketStatus)
    && !alreadySubmitted;
```

`EventRules` and `TicketRules` are starting points written with the schema; their owners
should extend them rather than inventing a parallel set elsewhere.

## Two details worth not rediscovering

**A cancelled ticket does not earn a review.** Rule 10 says a registered participant may
review. Somebody who handed their ticket back gave the seat to somebody else, so
`HasAttendingTicket` accepts `Active` and `CheckedIn` and refuses `Cancelled` and "no ticket
at all". An `Active` ticket is enough without a check-in: they held a seat, which is what
the rule is about.

**Capacity counts seats that are held, not rows that exist.** A cancelled ticket has
returned its seat, so it must not be counted against capacity - that is exactly why
`ix_tickets_event_user_active` (the index Rule 5's personal-cap count reads) is filtered to
`status <> 'Cancelled'` rather than covering every row. It was a partial *unique* index until
ADR-0306 - a plain unique index cannot express "at most ten," only "at most one" - and is now
a plain partial index, kept for the count query's performance rather than for uniqueness.

**Dropping the uniqueness moved Rule 5 from guaranteed to decided, so every door has to ask
it.** While it was a unique index, a second active row was impossible no matter which handler
tried; the constraint covered paths nobody had thought about. A count under a lock only covers
the handler that performs the count. Registration is not the only door - the waitlist promotion
in `CancelTicketCommandHandler` issues a ticket too, and it went unguarded until it was made to
ask the same question. Reachable in ordinary use, because nothing removes a waitlist entry when
that account registers directly and `UpdateEvent` permits *raising* capacity, so a waiter can
reach the front of the queue already holding ten. Measured against the container, both ways -
see `docs/TESTING.md`. **Anything added later that issues a ticket must call
`TicketRules.IsWithinPersonalCap`; there is no longer a constraint that will catch it for you.**
