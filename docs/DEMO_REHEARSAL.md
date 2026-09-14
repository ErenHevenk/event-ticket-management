# Demo rehearsal

The brief is explicit that a happy path is not enough:

> Final sunumda yalnızca happy-path gösterilmesi yeterli değildir. Ekipten kapasite dolması,
> duplicate kayıt, ikinci check-in, yetkisiz erişim ve LLM servisinin cevap vermemesi gibi
> hata senaryolarını da açıklaması beklenmektedir.

Rehearsing those is on the board as a shared item. This file is the half that can be
written down: what to show, in what order, and the sentence worth saying while it is on
screen. The rehearsal itself is still something we do together.

## Running it

```powershell
powershell -ExecutionPolicy Bypass -File tools\setup.ps1
dotnet run --project src\EventTicket.API
powershell -ExecutionPolicy Bypass -File tools\rehearse.ps1
```

`tools\rehearse.ps1` drives the API through every scenario below and prints what it actually
answered, including the API's own refusal text. It deletes everything it created and asserts
the database is back at seed state, so it is safe to run repeatedly and worth running once
immediately before the demo.

It exits non-zero if anything did not behave as documented. If a line is red, read it before
the demo rather than after.

**Scenario 8 can pause for the better part of a minute** and has not hung: with a provider
that never answers, the assist call waits out `Ai:TotalTimeoutSeconds` before the API reports
the timeout. That wait is the thing being demonstrated.

**It signs in through `POST /api/auth/login`** as the seeded accounts, using the development
password the README documents. It used to mint tokens with `tools\dev-token.ps1`; that script
was deleted with the real login (ADR-0014), which left this script calling a file that no
longer exists, so it now does what this paragraph always said it should.

## What each scenario is for

### 1. The event fills up

A one-seat event, one participant takes it, the next is refused with **409 "This event is
fully booked."**

Worth saying: the count is not a column that could drift - it counts the tickets that are
actually held, and it is read inside a transaction that holds a row lock on the event, so
two people clicking at the same instant cannot both get the last seat. That was raced
against the real database, not just unit tested (ADR-0300, `docs/TESTING.md`).

### 2. The same person twice, and one ticket too many

The brief says "duplicate registration", and what counts as a duplicate has moved:

- since #78 (Rule 5, ADR-0306) an account may hold up to ten tickets for one event - its own and
  its friends' - so a second registration from the same account is not refused on its own;
- since #185 **the same person** cannot hold two seats at the same event, whether they arrive in
  one party or in two registrations.

So the scenario shows both. Ten guests in one request succeed. The first of them again is
**409 "You already hold a ticket for this event with these attendee details."**, code
`DUPLICATE_ATTENDEE`. And an eleventh, unnamed ticket - nobody in particular, so it can only meet
the cap - is **409 "You already hold 10 ticket(s) for this event; registering 1 more would pass
the 10-ticket limit."**, code `PERSONAL_CAP_EXCEEDED`.

The event is for twenty, so it is those two rules refusing and not capacity. Both read the held
tickets under the same row lock as Rule 4 - a unique index can say neither "at most ten" nor
"the same person", which is why the old partial index was replaced rather than relaxed.

### 3. Two events want the same room

Two overlapping drafts are both allowed to exist - a draft is private to its organizer, and
letting an invisible draft block a Saturday evening is worse than letting two organizers
sketch the same evening. **Submitting for approval is where the room is claimed**
(ADR-0206), so this scenario stays one organizer against another rather than an Admin
arbitrating. The second submission is refused with the name of the event in the way:

> Main Auditorium is already taken by 'Draft A' from ... to ...

Then a *new* draft into that slot is refused too, at creation. That is deliberate: filling in
a whole draft that could never be submitted is not kindness (ADR-0201).

Same story as the capacity: the claim is serialized on the venue row, and it was raced both
ways - eight trials clean with the lock, five of six double-booked without it (ADR-0203).

### 4. The numbers cannot be edited out from under people

Three refusals in a row, and they are different kinds:

- capacity `0` is **400** - a validator, before any business rule is consulted;
- capacity below the tickets already issued is **409**, naming how many are held;
- shrinking the *venue* under an event standing in it is **409** as well.

The last one is business rule 3 held from the other side. The rule stops an event exceeding
its venue at submission time; nothing in it stops somebody shrinking the venue afterwards,
which would strand an event that was legal when it was submitted.

### 5. Somebody reaches for what is not theirs

A participant asking for the organizer's list, a participant editing somebody else's event,
an organizer creating a venue, and an anonymous request. **403, 403, 403, 401.**

Worth saying: the Angular guards are a convenience, not the boundary. Every one of these is
decided again on the server, which is the only place a hand-edited token gets caught. The
demo shows the API refusing, not the screen hiding a button.

And a draft belonging to somebody else answers **404**, not 403 - a 403 would confirm that a
draft with that id exists.

### 6. A cancelled ticket returns its seat

The full event from scenario 1, its holder cancels, and the seat is immediately available to
somebody else. Capacity counts seats that are held, not rows that exist.

### 7. The door admits once and refuses the rest

Staff scans a ticket number and the holder is admitted with **201**. The same value a second
time is **409** with `TICKET_ALREADY_CHECKED_IN` - the message the door screen uses to play
the "already used" sound rather than a generic conflict.

A cancelled ticket is refused with `TICKET_CANCELLED`. A participant who tries to scan gets
**403** - the Angular guard is a convenience; the API decides again.

The organizer dashboard endpoint counts the one admission. A true simultaneous double-scan
was also raced against Postgres (`python3 tools/race-checkin.py`, eight trials clean).

### 8. The assist fails, and nothing else does

An event two participants reviewed, and the organizer asking for a summary of the comments.
The assist answers **200 whether or not it worked**, and the comments, the average and the
spread are all still there underneath it.

Worth saying: this is the one scenario where **the interesting outcome is not an error code**.
A `5xx` here would be wrong - nothing the organizer asked for has broken. They asked for
optional help, did not get it, and the page they were reading is untouched (ADR-0007,
ADR-0008). The line the script prints says which of the two just happened, `answered` or the
reason it did not.

The script was run in all three provider states before this was written, and passes in each:

| The provider is | The line reads | The rest of the screen |
| --- | --- | --- |
| answering | `answered` | fine |
| hanging (`tools\ai-stub.mjs` on `hang`) | `Timeout`, after 45s | fine |
| not configured at all | `Disabled` | fine |

The third row is what every machine without a key does, so the script stays green on a
teammate's laptop. To force the others, see the failure table in `docs/TESTING.md`.

Two more things go past on the same screen: an event **nobody** reviewed answers
`NothingToProcess` without calling the provider at all - no key and no quota are spent on an
empty event - and a participant asking for the summary gets **403**, because reading feedback
in bulk is the organizer's.

### 9. The approval gate refuses what it should

Nothing reaches the public without an Admin saying so (ADR-0016), and there is **no publish
endpoint at all** - an event gets to `Published` only through `approve`. So "publishing an event
that was never approved" is shown as the two ways it could be tried:

- a participant registering for an event still waiting for its decision - **409 "Registration
  is not open for this event."**, code `REGISTRATION_NOT_OPEN`;
- an Admin approving a draft nobody submitted - **409 "A Draft event cannot be approved."**
  Skipping the submission is refused for an Admin too: an Admin who wrote an event submits it
  and then approves it.

Then who decides, and when:

- the organizer who submitted it calling approve - **403**. The person with the most reason to
  approve their own event is exactly who must not be able to;
- an Admin approving the same event a second time - **409 "A Published event cannot be
  approved."**

Last, a rejection with an empty reason is **400**, before any rule is consulted - the reason is
what the organizer acts on, and it reaches them by email (ADR-0017). The same call with a reason
goes through and the event is a `Draft` again. That is the control: it was the missing reason
that was refused, not the rejection.

Worth saying: this is the one scenario about *who* and *when* rather than *how many*. A demo that
only shows capacity and duplicates never shows the gate working.

## One thing to decide together

Who drives. The script proves the system behaves; it does not explain it. Each scenario above
has a sentence attached because the brief asks the team to *explain* the failure modes, not
only trigger them - and the person explaining rule 3 from both sides should probably be the
person who wrote it.
