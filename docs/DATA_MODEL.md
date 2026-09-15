# Data model

PostgreSQL 18. Twenty migrations, in order: `InitialSchema`, `AddWaitlistEntries`,
`AddCityToVenue`, `AddEventRejectionReason`, `AddPasswordResetTokens`,
`AddEventRequiredFields`, `AddAttendeeSnapshotToTickets`, `AddCartItems`, `AddEventPrice`,
`AddProfileFieldsToUsers`, `AddCategorySlugAndVocabulary`, `AddTicketPriceSnapshot`,
`AddCities`, `AddFavourites`, `RenameCityPlateCodeToOrdinal`, `AddEventPhotographs`,
`RequireEventPhotographs`, `DropWaitlistEntries`, `AddEventReminders`, `AddIdempotencyKeys`.

Counted from the migrations folder itself, not carried forward from whatever the last edit
said - this line has drifted before.

## Conventions

| Decision | Why |
| --- | --- |
| `uuid` primary keys, generated with `Guid.CreateVersion7()` | time-ordered, so inserts stay at the right-hand edge of the index instead of scattering across it |
| `timestamptz` for every instant, mapped from `DateTimeOffset` | one storage type, always UTC, and no way to write a local time by accident |
| Enums stored as `varchar`, not `int` | `Completed` survives a reordering of the enum and is readable in `psql`; `4` is neither |
| `Restrict` on deletes that would orphan history | an organizer with events, or a user with tickets, cannot silently disappear |

## Tables

### users

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `name` | varchar(150) | |
| `email` | varchar(256) | **unique** |
| `password_hash` | varchar(512) | PBKDF2, from ASP.NET Core Identity |
| `role` | varchar(30) | `Admin` `Organizer` `Staff` `Participant` |
| `date_of_birth` | date | nullable - part of the profile gate, see below |
| `gender` | varchar(30) | nullable, `Female` `Male` `PreferNotToSay` - part of the profile gate |
| `nationality` | varchar(30) | nullable, `UnitedKingdom` `Turkiye` `Deutschland` `Russia` `Italia` `France` `Other` |
| `national_id_number` | varchar(50) | nullable, **raw** - masked to the last four digits at the DTO boundary, never at rest (ADR-0019 §5) |
| `created_date` | timestamptz | |

Email is lower-cased with the **invariant** culture before it is stored. Under a Turkish
locale `"I".ToLower()` is `"ı"`, not `"i"`, so folding with the current culture would let two
accounts differ by a dotted capital I and both slip past the unique index.

**All four profile columns are nullable, and that is a decision rather than a gap.** An account
exists from the moment somebody signs up, and sign-up asks for none of these - so there is no
point at which the database could require them without refusing to create the account at all.

**Only two of the four decide whether a profile is complete**: `date_of_birth` and `gender`
(`ProfileRules.IsComplete`). `nationality` and `national_id_number` are **deferred** - ADR-0022
narrowed the rule to these two because ADR-0019 §5 says the other pair is collected only when an
event's own field selection asks for it, and checking all four here refused people registering
for events that never wanted them. Those two are checked per registration instead, against the
event actually being registered for.

That is also why the four columns cannot carry a `NOT NULL` between them: completeness is a rule
about *when* the row is read, not a shape the row can be held to. See
`docs/BUSINESS_RULES.md` for where it is decided and what does - and does not - guarantee it.

### venues

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `name` | varchar(200) | |
| `address` | varchar(500) | |
| `capacity` | int | `ck_venues_capacity_positive` |

### cities

The 81 provinces of Türkiye, from the Ministry of the Interior's list. Reference data the
product ships: seeded whole, never written to by any endpoint, and the only table in the model
with no create or update path (ADR-0210).

| column | type | notes |
| --- | --- | --- |
| `name` | `varchar(100)` | **primary key.** The display form, and the value `venues.city` holds |
| `ordinal` | `int` | the Ministry list's own 1-81 row number, unique, `CHECK (1..81)` - **not** a vehicle plate code (#179) |
| `slug` | `varchar(100)` | lower-case ASCII, unique. What a typed value is matched on |

The name is the key rather than a surrogate id, the second such table after
`event_required_fields`: a province has no identity apart from its name, and an id would put
a join in front of the five projections that read `venue.City` today. `venues.city` is a
foreign key to it, `ON DELETE RESTRICT`.

The one source is `data/turkiye-provinces.json`; `tools/provinces.mjs` generates the C# list
from it and the seed fills the table from that. A test compares all three and names whatever
drifted.


Table and column names are `snake_case` (`EFCore.NamingConventions`), so the schema is
readable in `psql` without quoting every identifier. .NET keeps PascalCase.

### categories

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `name` | varchar(100) | **unique** |
| `slug` | varchar(50) | nullable, **unique where present** (`ux_categories_slug`) - the machine key for the ten the product ships; null for any an Admin adds (ADR-0208) |

### events

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `organizer_id` | uuid | FK users, `Restrict` |
| `venue_id` | uuid | FK venues, `Restrict` |
| `category_id` | uuid | FK categories, `Restrict` |
| `title` | varchar(250) | |
| `description` | varchar(8000) | nullable |
| `cover_image_url` | varchar(1000) | the wide banner across the top of the page; required (ADR-0212) |
| `poster_image_url` | varchar(1000) | the portrait artwork beside the description; required (ADR-0212) |
| `start_date` `end_date` | timestamptz | |
| `registration_start_date` `registration_end_date` | timestamptz | |
| `capacity` | int | |
| `price` | numeric(10,2) | `ck_events_price_not_negative`; zero means free (ADR-0020 §3) |
| `status` | varchar(30) | `Draft` `PendingApproval` `Published` `RegistrationClosed` `Completed` `Cancelled` |
| `rejection_reason` | varchar(500) | nullable - why an Admin sent the event back; cleared on resubmission |
| `created_date` | timestamptz | |

Check constraints: `ck_events_capacity_positive`, `ck_events_price_not_negative`,
`ck_events_end_after_start`,
`ck_events_registration_window`.

Indexes: `(status, start_date)` for the participant list, `(organizer_id)` for the organizer
screen, `(venue_id, start_date)` for the double-booking check.

### event_required_fields

The attendee details registration must collect for an event - the organizer's selection.
Read by three modules: written here, collected onto the ticket by Intern 3, and used by
Intern 4 to decide which distribution charts an event has any data for.

| Column | Type | Notes |
| --- | --- | --- |
| `event_id` | uuid | FK events, `Cascade` |
| `field` | varchar(30) | `FirstName` `Surname` `DateOfBirth` `Gender` `Nationality` `IdNumber` |

```sql
ALTER TABLE event_required_fields
  ADD CONSTRAINT pk_event_required_fields PRIMARY KEY (event_id, field);
```

**The only table here without a surrogate key,** and deliberately: the natural key is the
whole row, and making it the primary key is what stops an event asking for nationality
twice. A `uuid id` would buy nothing and would still need a unique index over the same two
columns to say what the key already says.

`DateOfBirth` rather than an age: an age stored as a number is wrong the following year and
nothing in the row says whether a `24` is stale. The age is derived where it is shown, and
the dashboard charts age *bands* (ADR-0019, decision 3).

**`FirstName` and `Surname` are in every set.** `AttendeeFieldRules.Normalize` adds them to
whatever the organizer sent, so the set is never empty - a ticket bought for a friend has no
profile to take a name from, and a ticket with nobody's name on it is of no use at the door.
The migration backfills those two rows for every event that already existed, so no event
answers with an empty set.

**The set is fixed once the event leaves `Draft`** (ADR-0207). That is a handler rule, not a
constraint: "may these rows change" depends on a column in another table, which is a trigger's
job rather than a check constraint's, and the row lock the venue claim already takes covers
the only race that matters - the event has to be a `Draft`, and only its own organizer can
move it out of one.

### tickets

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `event_id` | uuid | FK events, `Cascade` |
| `user_id` | uuid | FK users, `Restrict` - the account that registered, not necessarily the attendee (see below) |
| `ticket_number` | varchar(40) | **unique**, human-readable |
| `qr_token` | varchar(128) | **unique**, the secret the door scans |
| `status` | varchar(30) | `Active` `Cancelled` `CheckedIn` |
| `attendee_first_name` | varchar(100) | nullable |
| `attendee_surname` | varchar(100) | nullable |
| `attendee_date_of_birth` | date | nullable - a birth date, not an age (ADR-0019 §3) |
| `attendee_gender` | varchar(30) | nullable, `Female` `Male` `PreferNotToSay` |
| `attendee_nationality` | varchar(30) | nullable, `UnitedKingdom` `Turkiye` `Deutschland` `Russia` `Italia` `France` `Other` |
| `attendee_id_number` | varchar(50) | nullable, **raw** - masked only at the DTO boundary, never at rest (ADR-0019 §5) |
| `price_paid` | numeric(10,2) | not null, default `0`, `>= 0` (check constraint) - what this ticket cost, snapshotted at issue time (ADR-0020 §1, ADR-0307) |
| `purchase_id` | uuid | nullable - groups tickets bought together in one checkout; null on every ticket issued so far, since nothing free-issuing sets it (ADR-0020 §9, ADR-0307) |
| `created_date` | timestamptz | |
| `xmin` | system column | concurrency token, mapped to `Version` |

**The six `attendee_*` columns are the attendee this ticket was issued to, snapshotted at
that moment - never joined against `users` later (ADR-0306).** A ticket bought for a friend
has no profile to join against, and a profile edited afterward must not rewrite a ticket
already issued. All six are nullable regardless of what an event's own `event_required_fields`
set asks for, because that set is not known at this table's level - a column has no way to
say "not applicable to this row" other than null. `attendee_first_name`/`attendee_surname`
being null (an old ticket issued before this existed) falls back to the account's own name
wherever a ticket's attendee is displayed.

One index used to carry a rule; it now carries only performance:

```sql
CREATE INDEX ix_tickets_event_user_active
  ON tickets (event_id, user_id)
  WHERE status <> 'Cancelled';
```

Until ADR-0306 this was `ux_tickets_event_user_active`, **unique** - a user could hold at
most one ticket per event that still occupied a seat, the partial filter being what let
re-registration after a cancellation through where a plain unique index would not.
Registering friends needed several tickets per person per event, capped at ten rather than
one, which a unique index cannot express - the cap is now counted (`TicketRules.
IsWithinPersonalCap`) inside the same row lock that already guards capacity (ADR-0300),
guaranteed by the lock rather than by this index. The index survives, minus `IsUnique()`,
purely so that count query still has one to use.

`xmin` as the concurrency token means an update carries the row version it read. Two doors
updating the same ticket at the same moment: the second `UPDATE` matches zero rows and
surfaces as `409`, instead of quietly overwriting the first.

`ix_tickets_purchase_id` (plain, not unique) backs "these were one purchase" lookups; sparse in
practice today, since only checkout (not yet merged) will ever set `purchase_id` to a non-null
value. `ck_tickets_price_paid_not_negative` is the database's own backstop on `price_paid >= 0`,
matching how `events.price` is already constrained.

`waitlist_entries` existed from `AddWaitlistEntries` until `DropWaitlistEntries` - the feature
it backed was removed (ADR-0314). The table is gone; the two migrations stay in history.

### check_ins

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `ticket_id` | uuid | FK tickets, `Cascade`, **unique** |
| `checked_in_by` | uuid | FK users, `Restrict` |
| `checked_in_date` | timestamptz | indexed, for the live feed |

The unique index on `ticket_id` is the real guarantee that a ticket admits its holder once.
If two scanners race, the loser hits it and gets a conflict rather than a second admission.

### feedbacks

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `event_id` | uuid | FK events, `Cascade` |
| `user_id` | uuid | FK users, `Restrict` |
| `rating` | int | `ck_feedbacks_rating_range`: 1 to 5 |
| `comment` | varchar(2000) | nullable |
| `created_date` | timestamptz | |

Unique index on `(event_id, user_id)`: one review per participant per event. The handler
checks first so the caller gets a `409` rather than a `500`, but this index is what makes it
true under a race.

### refresh_tokens

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `user_id` | uuid | FK users, `Cascade` |
| `token` | varchar(256) | **unique** |
| `expires_at` | timestamptz | |
| `revoked_at` | timestamptz | nullable; set on rotation or sign-out |
| `created_date` | timestamptz | |

### audit_logs

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | PK |
| `user_id` | uuid | FK users, `SetNull` - the trail outlives the account |
| `action` | varchar(100) | |
| `entity_name` | varchar(100) | |
| `entity_id` | uuid | nullable |
| `created_date` | timestamptz | indexed |

**What is written, and by whom.** ADR-0102 makes the trail opt-in on purpose: a handler calls
`IAuditTrail.Record` for the operations its owner decided are worth explaining later, and the
rest write nothing. That decision only means something if the list is somewhere a person can
read it, so this is the list. Add your row in the same pull request as the `Record` call.

| Action | `entity_name` | Written when | Owner |
| --- | --- | --- | --- |
| `UserRegistered` | `User` | a new account is created | Intern 1 |
| `UserProfileUpdated` | `User` | an account changes its own name or email | Intern 1 |
| `UserPasswordChanged` | `User` | an account changes its own password, ending every session it has | Intern 1 |
| `EventSubmittedForApproval` | `Event` | an organizer sends a draft to an Admin, claiming its room | Intern 2 |
| `EventApproved` | `Event` | an Admin lets a submitted event through | Intern 4 |
| `EventRejected` | `Event` | an Admin sends a submitted event back to Draft | Intern 4 |
| `EventRegistrationClosed` | `Event` | an organizer closes registration early | Intern 2 |
| `EventCompleted` | `Event` | an organizer marks the event as having happened | Intern 2 |
| `EventCancelled` | `Event` | an organizer calls the event off | Intern 2 |
| `TicketRegistered` | `Ticket` | a participant registers and a seat is issued | Intern 3 |
| `TicketCancelled` | `Ticket` | a participant cancels their own ticket | Intern 3 |
| `TicketCheckedIn` | `CheckIn` | a staff member admits a ticket holder at the door | Intern 4 |
| `FeedbackSubmitted` | `Feedback` | a participant leaves a review | Intern 5 |
| `AssistTimedOut` | `Assist` | the provider did not answer inside its deadline | Intern 5 |
| `AssistProviderFailed` | `Assist` | the provider answered with an error or something unreadable | Intern 5 |
| `AssistRateLimited` | `Assist` | the provider asked us to slow down | Intern 5 |
| `AssistReturnedNothing` | `Assist` | the provider answered successfully with empty text | Intern 5 |

`Assist` is not a table. Both assist endpoints persist nothing at all, so the trail names the
feature rather than a row; `entity_id` is the event a summary was asked about, and null for a
description draft, which belongs to no event yet.

**The assists record failures only, and only some of them** - see `AiAuditActions`. A
successful draft is not an event worth a row: nothing was written, and the organizer edits the
text before saving anything themselves. `Disabled` and `NothingToProcess` are not recorded
either, because neither is an external service failing - the first is this installation having
no key, the second is our own guard deciding there was nothing to send. Recording those would
put a row in the trail on every button press of an install that has no provider configured.

The provider's own error message is not here, because there is no free-text column. It stays
in the application log, where `GeminiAiService` writes it with the status code. If the trail
ever needs to carry it, that is a nullable `detail` column and a migration, not a longer
`action`.

### `cart_items` - Intern 5

What a participant intends to buy, one row per participant per event.

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | surrogate key |
| `user_id` | uuid | FK users, `Cascade` |
| `event_id` | uuid | FK events, **`Cascade`** |
| `quantity` | integer | 1-10, by check constraint |
| `updated_date` | timestamptz | when the line last **changed**, not when it was created |

```sql
ALTER TABLE cart_items
  ADD CONSTRAINT ck_cart_items_quantity_range CHECK (quantity BETWEEN 1 AND 10);
CREATE UNIQUE INDEX ux_cart_items_user_event ON cart_items (user_id, event_id);
CREATE INDEX ix_cart_items_user_id_updated_date ON cart_items (user_id, updated_date);
```

**A row here holds no seat.** Nothing in this table is reserved or counted against capacity;
the seat is claimed at checkout under the event row lock (ADR-0020 §4). A line can therefore
point at an event that filled up an hour ago, and that is discovered at checkout rather than
prevented here.

**`Cascade` on the event, where `tickets` restricts.** The two are opposites on purpose: a
ticket is a record and a record of a deleted event is still a record, while a cart line for an
event that no longer exists is nothing anybody wants and should not block its owner.

**The unique index is the handler check's backstop** - adding an event already in the cart
changes the quantity, and two taps on a slow connection is the ordinary way to try to write two
rows.

`updated_date` rather than a created date because a cart is ordered by what its owner touched
most recently, and changing a quantity is touching it.

The check constraint's bound mirrors ADR-0019's ten tickets per person per event. It is input
validation rather than that rule: the real cap counts tickets already held and is enforced at
checkout (#108). Both were watched rejecting a row against the container - `0`, `11`, and a
duplicate `(user_id, event_id)`.

### `favourites` - Intern 3

One participant marking one event as a favourite (#106). The simplest of the three
participant-owned join tables - no quantity, no window, no promotion into anything else.

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | surrogate key |
| `user_id` | uuid | FK users, `Restrict` |
| `event_id` | uuid | FK events, `Cascade` |
| `created_date` | timestamptz | when it was favourited - the list order |

```sql
CREATE UNIQUE INDEX ux_favourites_user_event ON favourites (user_id, event_id);
CREATE INDEX ix_favourites_user_id_created_date ON favourites (user_id, created_date);
```

**Favouriting is not registering.** It checks nothing about the event's window, capacity or
status, and claims no seat - a draft, a full event, one that has already happened, all
favourite the same way, and a favourited event that later sells out is still favourited.

**`Cascade` on the event, `Restrict` on the user** - the same split `cart_items` already makes
and for the same reason: a favourite is not a record of anything that happened, so a deleted
event leaves nothing behind it is worth keeping.

**The unique index is the handler check's backstop**, the same shape `ux_cart_items_user_event`
already is - two taps on the heart from a slow connection is the ordinary way to try to write
the row twice. Watched rejecting a duplicate `(user_id, event_id)` against the container before
being trusted.

### `event_reminders` - Intern 2

One reminder email to one account about one event (the Event reminder notifications bonus,
ADR-0213). Written by the scheduler, never by a request.

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | surrogate key |
| `event_id` | uuid | FK events, `Cascade` |
| `user_id` | uuid | FK users, `Restrict` |
| `event_start_date` | timestamptz | the event's start at the moment the reminder was claimed |
| `sent_date` | timestamptz | when it was claimed, immediately before the send |

```sql
CREATE UNIQUE INDEX ux_event_reminders_event_user_start
    ON event_reminders (event_id, user_id, event_start_date);
CREATE INDEX ix_event_reminders_user_id ON event_reminders (user_id);
```

**A row means "claimed", and it is committed before the email is sent.** That is what makes a
reminder go out at most once: a restart, or a second instance, finds the row and sends
nothing. A send that fails after the commit is logged and not retried - see ADR-0213 for why
that order and not the other.

**`event_start_date` is part of the key**, not a copy kept for show. A Published event's dates
can still be edited, so a reminder about the old start says nothing about the new one; the new
start is a new key, and the moved event is reminded again when its own window opens.

**The unique index is the backstop for a race, not the everyday check** - the handler reads the
rows first and skips what is already there. Watched rejecting a duplicate
`(event_id, user_id, event_start_date)` against the container, and watched being caught and
skipped by the handler with its own check switched off (docs/TESTING.md).

**`Cascade` on the event, `Restrict` on the user**, the split `favourites` and `cart_items`
make: a reminder about an event that no longer exists is not a record anybody needs.

### `idempotency_keys` - Intern 3

One claimed `Idempotency-Key` for one caller and one kind of request (ADR-0313). Written by
`IdempotencyBehavior`, never by a handler.

| Column | Type | Notes |
| --- | --- | --- |
| `id` | uuid | surrogate key |
| `user_id` | uuid | FK users, `Cascade` |
| `request_name` | varchar(128) | the MediatR request's type name, e.g. `CheckoutCommand` |
| `key` | varchar(256) | the header value, verbatim |
| `request_hash` | varchar(64) | SHA-256 of the request the key was first claimed with |
| `completed_at` | timestamptz, nullable | null while the first attempt is still being handled |
| `ticket_ids` | text, nullable | JSON array of the ticket ids the first attempt issued |
| `created_date` | timestamptz | |

```sql
CREATE UNIQUE INDEX ix_idempotency_keys_user_id_request_name_key
    ON idempotency_keys (user_id, request_name, key);
```

**The row is the claim, and it is committed before the handler runs.** A second request with
the same key finds it - `IDEMPOTENCY_KEY_IN_FLIGHT` while `completed_at` is null, a replay once
it is set, `IDEMPOTENCY_KEY_REUSED` when the hash differs - or loses the insert to the unique
index, which is also answered `IDEMPOTENCY_KEY_IN_FLIGHT`. The index is what serializes two
truly concurrent claims; `tools/race-checkout-idempotency.py` goes red with it dropped
(docs/TESTING.md).

**It keeps ticket ids, not the response.** A replay re-reads the tickets live, so the row never
holds a second copy of attendee details or a QR image (ADR-0019 §5), and a ticket cancelled
since the first attempt replays as cancelled.

## Seed data

Applied on startup outside Production, and skipped entirely when the tables already have
rows. Five users (one per role, plus a second participant), the ten shipped categories,
two venues, and all 81 provinces.

The cities are seeded before the venues, because `venues.city` is a foreign key into them
(ADR-0210). They are the one seeded table that is not sample data: the other rows are there
so a demo has something to click, and these are the product.

No events and no tickets: those are created through the API during a demo, so what gets
shown is the real flow rather than rows somebody inserted.

Seed state is therefore:
`users=5 cities=81 categories=10 venues=2 events=0 tickets=0 feedbacks=0 cart_items=0`.

(`categories` said 4 here until now. The vocabulary became ten in ADR-0208 and this line was
not updated with it - counted from `CategoryVocabulary.All` rather than carried forward.)
Leave the database that way when you finish probing.
