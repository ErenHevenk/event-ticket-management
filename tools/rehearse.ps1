# ---------------------------------------------------------------------------
# Drives the API through the failure scenarios the brief says the final demo has
# to cover, and prints what the API actually answered.
#
#   powershell -ExecutionPolicy Bypass -File tools\rehearse.ps1
#
# It needs the API running and the database at seed state:
#
#   powershell -ExecutionPolicy Bypass -File tools\setup.ps1
#   dotnet run --project src\EventTicket.API
#
# Everything it creates, it deletes. It ends by asserting the database is back at
# seed state, so it can be run repeatedly and before a rehearsal.
#
# It signs in as the seeded accounts through POST /api/auth/login, so it exercises
# the same path a person does. It used to mint tokens with tools\dev-token.ps1;
# that script went away with the login endpoint, as ADR-0014 said it would.
#
# DEVELOPMENT ONLY: the seeded password is a default in the parameters below.
# ---------------------------------------------------------------------------
[CmdletBinding()]
param(
    [string] $BaseUrl = "http://localhost:5080",

    # The seeded development accounts all share this. See the README.
    [string] $SeedPassword = "Passw0rd!"
)

$ErrorActionPreference = "Continue"
$repoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $repoRoot

$script:pass = 0
$script:fail = 0

function Sql($query) {
    docker compose exec -T postgres psql -U eventticket -d eventticket -t -A -c $query
}

function Token($email) {
    $response = Req POST "/api/auth/login" $null @{ email = $email; password = $SeedPassword }

    if ($response.Status -ne 200) {
        throw "Could not sign in as $email ($($response.Status)). Is the database seeded?"
    }

    ($response.Body | ConvertFrom-Json).accessToken
}

function Req($method, $path, $token, $body, $timeoutSec = 25) {
    $headers = @{}
    if ($token) { $headers["Authorization"] = "Bearer $token" }

    $parameters = @{
        Method = $method; Uri = "$BaseUrl$path"; Headers = $headers
        UseBasicParsing = $true; TimeoutSec = $timeoutSec
    }
    if ($null -ne $body) {
        $parameters["Body"] = ($body | ConvertTo-Json -Compress)
        $parameters["ContentType"] = "application/json"
    }

    try {
        $response = Invoke-WebRequest @parameters
        return @{ Status = [int]$response.StatusCode; Body = $response.Content }
    }
    catch {
        $response = $_.Exception.Response
        if ($response) {
            $reader = New-Object System.IO.StreamReader($response.GetResponseStream())
            return @{ Status = [int]$response.StatusCode; Body = $reader.ReadToEnd() }
        }
        return @{ Status = -1; Body = $_.Exception.Message }
    }
}

function Detail($response) {
    try { ($response.Body | ConvertFrom-Json).detail } catch { "" }
}

function ErrorCode($response) {
    try { ($response.Body | ConvertFrom-Json).errorCode } catch { "" }
}

function Check($label, $expected, $actual, $note) {
    if ($expected -eq $actual) {
        $script:pass++
        Write-Host ("  {0,-52} {1}  {2}" -f $label, $actual, $note) -ForegroundColor Green
    }
    else {
        $script:fail++
        Write-Host ("  {0,-52} expected {1}, got {2}  {3}" -f $label, $expected, $actual, $note) -ForegroundColor Red
    }
}

function Section($title) {
    Write-Host ""
    Write-Host "  $title" -ForegroundColor Cyan
    Write-Host ("  " + ("-" * $title.Length)) -ForegroundColor DarkGray
}

# --- identities and fixtures ----------------------------------------------------

# Read before anything signs in, because signing in is itself audited. The database's clock
# rather than this machine's: the rows are stamped by PostgreSQL, and a second of skew here
# would either leave rows behind or delete somebody else's.
$startedAt = (Sql "SELECT now();").Trim()

# What the fixtures looked like before this run, so the last check can say they are unchanged
# rather than pin a number. It pinned 4/2 once; the seeder has written ten categories since
# #116, and a count in a script goes stale the same way a count in a document does.
$fixturesAtStart = (Sql "SELECT (SELECT count(*) FROM categories)||'/'||(SELECT count(*) FROM venues);").Trim()

$organizer = Token "organizer@eventticket.local"
$admin = Token "admin@eventticket.local"
$staff = Token "staff@eventticket.local"
$participant1 = Token "participant1@eventticket.local"
$participant2 = Token "participant2@eventticket.local"

# Getting an event in front of participants is two acts now: its organizer submits it, and an
# Admin approves it (ADR-0016). Submitting is also what claims the room (ADR-0206), so the
# venue scenarios below still go through the API and are unaffected by any of this.
function Publish($id) {
    Req POST "/api/events/$id/submit-for-approval" $organizer $null | Out-Null
    Req POST "/api/events/$id/approve" $admin $null | Out-Null
}

$venueId = (Sql "SELECT id::text FROM venues WHERE name='Main Auditorium';").Trim()

# Any category will do - the scenarios are about seats, rooms and doors, not taxonomy. This
# asked for 'Software' by name until #116 replaced the founding four; on a fresh seed the lookup
# came back empty and every event below was refused before a single scenario began.
$categoryId = (Sql "SELECT id::text FROM categories ORDER BY name LIMIT 1;").Trim()

# #76's gate refuses every registration from a participant with no date of birth or gender on
# file, and a fresh seed leaves both empty - so every registration below answered 409 about the
# profile rather than about the scenario. Fill in what is missing for this run and put back
# what was there during the clean-up, the way tools/race-registration.py does.
$participantEmails = "participant1@eventticket.local", "participant2@eventticket.local"
$originalProfiles = @{}
foreach ($email in $participantEmails) {
    $originalProfiles[$email] = (Sql "SELECT coalesce(date_of_birth::text, '')||'|'||coalesce(gender, '') FROM users WHERE email='$email';").Trim()
    Sql "UPDATE users SET date_of_birth = coalesce(date_of_birth, '1995-06-01'), gender = coalesce(gender, 'PreferNotToSay') WHERE email='$email';" | Out-Null
}

$eventDay = (Get-Date).ToUniversalTime().Date.AddDays(200)

function EventBody($day, $title, $capacity, $startHour, $endHour) {
    @{
        venueId = $venueId; categoryId = $categoryId; title = $title
        description = $null
        # Both required since #202 (ADR-0212). URLs, not uploads - the same two the race
        # harnesses send.
        coverImageUrl = "https://cdn.example.com/events/cover.jpg"
        posterImageUrl = "https://cdn.example.com/events/poster.jpg"
        startDate = $day.AddHours($startHour).ToString("o")
        endDate = $day.AddHours($endHour).ToString("o")
        registrationStartDate = (Get-Date).ToUniversalTime().AddDays(-1).ToString("o")
        registrationEndDate = $day.AddHours($startHour).ToString("o")
        capacity = $capacity
    }
}

Write-Host ""
Write-Host "Event & Ticket Management - failure scenario rehearsal" -ForegroundColor White

# --- 1. capacity, and the registration that is refused --------------------------

Section "1. The event fills up, and the next registration is refused"

$soldOut = Req POST "/api/events" $organizer (EventBody $eventDay "Sold out" 1 10 14)
$soldOutId = ($soldOut.Body | ConvertFrom-Json).id
Publish $soldOutId

Check "the one seat is taken" 201 (Req POST "/api/events/$soldOutId/tickets" $participant1 @{}).Status ""
$full = Req POST "/api/events/$soldOutId/tickets" $participant2 @{}
Check "the next participant is refused" 409 $full.Status (Detail $full)

# --- 2. the same person twice, and one ticket too many --------------------------

# "The same participant registering twice" meant one account, one ticket, until #78 (Rule 5,
# ADR-0306): an account may now hold up to ten tickets for an event - its own and its friends'.
# What is refused twice is a person: since #185 the same attendee details cannot hold a second
# seat at the same event. So this scenario shows both - the same guest again, then an eleventh
# ticket. The room holds twenty so that it is those rules refusing, not capacity, and the ten
# go in one request: EventRegistration's rate limit (ADR-0312) is ten requests a minute per
# caller, and ten separate ones would spend this participant's whole minute here.
Section "2. The same person twice, and one ticket past the personal cap"

$twice = Req POST "/api/events" $organizer (EventBody $eventDay "Ten and no more" 20 16 18)
$twiceId = ($twice.Body | ConvertFrom-Json).id
Publish $twiceId

$ten = @{ attendees = @(1..10 | ForEach-Object { @{ firstName = "Guest$_"; surname = "Rehearsal" } }) }
Check "ten tickets in one request succeed" 201 (Req POST "/api/events/$twiceId/tickets" $participant1 $ten).Status "exactly the cap"
$sameGuest = Req POST "/api/events/$twiceId/tickets" $participant1 @{ attendees = @(@{ firstName = "Guest1"; surname = "Rehearsal" }) }
Check "the same guest a second time is refused" 409 $sameGuest.Status (Detail $sameGuest)
Check "  ...with the duplicate-attendee code" "DUPLICATE_ATTENDEE" (ErrorCode $sameGuest) ""
# An unnamed ticket is nobody in particular, so it can only ever meet the cap.
$eleventh = Req POST "/api/events/$twiceId/tickets" $participant1 @{}
Check "the eleventh is refused" 409 $eleventh.Status (Detail $eleventh)
Check "  ...with the personal-cap code" "PERSONAL_CAP_EXCEEDED" (ErrorCode $eleventh) ""

# --- 3. the room is taken -------------------------------------------------------

Section "3. Two events want the same room at the same hours"

$clashDay = $eventDay.AddDays(1)
$draftA = Req POST "/api/events" $organizer (EventBody $clashDay "Draft A" 10 10 14)
$draftB = Req POST "/api/events" $organizer (EventBody $clashDay "Draft B" 10 12 16)
Check "two overlapping drafts both exist" 201 $draftB.Status "a draft does not hold the room"

$draftAId = ($draftA.Body | ConvertFrom-Json).id
$draftBId = ($draftB.Body | ConvertFrom-Json).id

Check "the first to submit takes the room" 200 (Req POST "/api/events/$draftAId/submit-for-approval" $organizer $null).Status ""
$secondSubmit = Req POST "/api/events/$draftBId/submit-for-approval" $organizer $null
Check "the second is refused, and named" 409 $secondSubmit.Status (Detail $secondSubmit)

$intoTakenSlot = Req POST "/api/events" $organizer (EventBody $clashDay "Too late" 10 11 13)
Check "and a new draft into that slot too" 409 $intoTakenSlot.Status "told early, not at approval time"

# --- 4. the numbers cannot be edited out from under people ----------------------

Section "4. Capacity cannot be cut below what is already held"

# A room for five, with two seats already taken.
$busy = Req POST "/api/events" $organizer (EventBody $eventDay "Two seats held" 5 20 22)
$busyId = ($busy.Body | ConvertFrom-Json).id
Publish $busyId
Req POST "/api/events/$busyId/tickets" $participant1 @{} | Out-Null
Req POST "/api/events/$busyId/tickets" $participant2 @{} | Out-Null

$zero = Req PUT "/api/events/$busyId" $organizer (EventBody $eventDay "Two seats held" 0 20 22)
Check "capacity of zero is refused" 400 $zero.Status "validation, before any rule"

$belowHeld = Req PUT "/api/events/$busyId" $organizer (EventBody $eventDay "Two seats held" 1 20 22)
Check "capacity below the tickets held" 409 $belowHeld.Status (Detail $belowHeld)

Check "exactly the tickets held is allowed" 200 (Req PUT "/api/events/$busyId" $organizer (EventBody $eventDay "Two seats held" 2 20 22)).Status "the boundary is inclusive"

# city is required on this shape and has been since #48, so leaving it out answered 400
# rather than the 409 this line is about - the check could not pass. It is one of the 81 now
# (ADR-0210), spelled the way the column stores it.
$venueShrink = Req PUT "/api/venues/$venueId" $admin @{
    name = "Main Auditorium"; address = "Teknopark İstanbul, Pendik, İstanbul"; city = "İstanbul"; capacity = 5
}
Check "the venue cannot shrink under its events" 409 $venueShrink.Status (Detail $venueShrink)

# --- 5. the wrong person -------------------------------------------------------

Section "5. Somebody reaches for what is not theirs"

Check "a participant asks for the organizer list" 403 (Req GET "/api/events/mine" $participant1 $null).Status ""
Check "a participant edits somebody's event" 403 (Req PUT "/api/events/$twiceId" $participant1 (EventBody $eventDay "Hijacked" 10 16 18)).Status ""
Check "an organizer creates a venue" 403 (Req POST "/api/venues" $organizer @{ name = "Mine now"; address = "Somewhere"; city = "Ankara"; capacity = 10 }).Status "venues are admin only"
# The catalogue is public now ([AllowAnonymous] on GET /api/events), so an anonymous request
# for it answers 200 by design. The organizer list two lines up is still closed to everybody
# who is not signed in.
Check "nobody at all" 401 (Req GET "/api/events/mine" $null $null).Status ""

# --- 6. giving a seat back ------------------------------------------------------

Section "6. A cancelled ticket returns its seat"

$held = (Req GET "/api/tickets/mine" $participant1 $null).Body | ConvertFrom-Json
$soldOutTicket = ($held | Where-Object { $_.eventId -eq $soldOutId } | Select-Object -First 1).id

Check "the holder gives it back" 204 (Req POST "/api/tickets/$soldOutTicket/cancel" $participant1 $null).Status ""
Check "and the seat is free again" 201 (Req POST "/api/events/$soldOutId/tickets" $participant2 @{}).Status "same event, previously full"

# --- 7. the door admits once and refuses the rest --------------------------------

Section "7. The door admits once and refuses the rest"

$door = Req POST "/api/events" $organizer (EventBody $eventDay "Check-in rehearsal" 10 23 24)
$doorId = ($door.Body | ConvertFrom-Json).id
Publish $doorId

$doorTicket = Req POST "/api/events/$doorId/tickets" $participant1 @{}
$doorTicketNumber = ($doorTicket.Body | ConvertFrom-Json).ticketNumber

Check "staff admits the holder" 201 (Req POST "/api/check-ins" $staff @{ qrToken = $doorTicketNumber }).Status ""

$again = Req POST "/api/check-ins" $staff @{ qrToken = $doorTicketNumber }
Check "the same ticket a second time" 409 $again.Status (Detail $again)
Check "  ...with the already-checked-in code" "TICKET_ALREADY_CHECKED_IN" (ErrorCode $again) ""

$metrics = Req GET "/api/events/$doorId/dashboard" $organizer $null
Check "the organizer dashboard loads" 200 $metrics.Status ""
Check "  ...and counts one check-in" 1 (($metrics.Body | ConvertFrom-Json).checkedInCount) ""

$cancelDay = $eventDay.AddDays(2)
$cancelled = Req POST "/api/events" $organizer (EventBody $cancelDay "Cancelled at door" 10 10 14)
$cancelledId = ($cancelled.Body | ConvertFrom-Json).id
Publish $cancelledId

$cancelTicket = Req POST "/api/events/$cancelledId/tickets" $participant1 @{}
$cancelTicketId = ($cancelTicket.Body | ConvertFrom-Json).id
$cancelTicketNumber = ($cancelTicket.Body | ConvertFrom-Json).ticketNumber
Req POST "/api/tickets/$cancelTicketId/cancel" $participant1 $null | Out-Null

$cancelScan = Req POST "/api/check-ins" $staff @{ qrToken = $cancelTicketNumber }
Check "a cancelled ticket is refused" 409 $cancelScan.Status (Detail $cancelScan)
Check "  ...with the cancelled code" "TICKET_CANCELLED" (ErrorCode $cancelScan) ""

$staffOnly = Req POST "/api/events" $organizer (EventBody $cancelDay "Staff only" 10 16 18)
$staffOnlyId = ($staffOnly.Body | ConvertFrom-Json).id
Publish $staffOnlyId
$staffOnlyTicket = Req POST "/api/events/$staffOnlyId/tickets" $participant2 @{}
$staffOnlyNumber = ($staffOnlyTicket.Body | ConvertFrom-Json).ticketNumber

Check "a participant cannot scan" 403 (Req POST "/api/check-ins" $participant1 @{ qrToken = $staffOnlyNumber }).Status ""

# --- 8. the assist -------------------------------------------------------------

Section "8. The assist fails, and nothing else does"

# A day of its own. The venue holds one event per slot, so picking an hour means knowing
# every hour the sections above already claimed - and section 3 already took AddDays(1).
# Getting it wrong fails as a venue conflict three lines later, which reads like an assist
# problem and is not one.
$assistDay = $eventDay.AddDays(3)

$reviewed = Req POST "/api/events" $organizer (EventBody $assistDay "Reviewed afterwards" 10 8 9)
$reviewedId = ($reviewed.Body | ConvertFrom-Json).id
Publish $reviewedId
Req POST "/api/events/$reviewedId/tickets" $participant1 @{} | Out-Null
Req POST "/api/events/$reviewedId/tickets" $participant2 @{} | Out-Null
Req POST "/api/events/$reviewedId/complete" $organizer $null | Out-Null

Check "a participant reviews the event" 201 (Req POST "/api/events/$reviewedId/feedback" $participant1 @{ rating = 5; comment = "The hands-on session was the best part." }).Status ""
Check "and so does the other one" 201 (Req POST "/api/events/$reviewedId/feedback" $participant2 @{ rating = 2; comment = "Started late and ran over." }).Status ""

# Longer than the API will take. Ai:TotalTimeoutSeconds is 45, so at the default 25 the
# script gives up first and reports -1 - hiding the honest answer this scenario exists to
# show. Raise both together if that budget ever changes.
$summary = Req POST "/api/ai/events/$reviewedId/feedback-summary" $organizer @{} 90
$assist = $null
try { $assist = $summary.Body | ConvertFrom-Json } catch { }
if ($null -eq $assist) { $outcome = "unreadable body" }
elseif ($assist.success) { $outcome = "answered" }
else { $outcome = $assist.failureReason }

# What the brief asks us to demonstrate is not that the assist works. It is that
# whether it works is invisible to everything else on the screen - so this passes
# on a machine with no key, with a dead provider, and with a working one, and
# prints which of those it just saw.
Check "the assist answers 200 either way" 200 $summary.Status $outcome
Check "the comments are still readable" 200 (Req GET "/api/events/$reviewedId/feedback" $organizer $null).Status "the summary is an extra view, never a replacement"
Check "so are the average and the spread" 200 (Req GET "/api/events/$reviewedId/feedback/summary" $organizer $null).Status ""

$empty = Req POST "/api/events" $organizer (EventBody $assistDay "Nothing to summarise" 10 20 21)
Check "an event nobody reviewed" 201 $empty.Status (Detail $empty)
$emptyId = ($empty.Body | ConvertFrom-Json).id
Publish $emptyId
Req POST "/api/events/$emptyId/complete" $organizer $null | Out-Null

$nothing = (Req POST "/api/ai/events/$emptyId/feedback-summary" $organizer @{}).Body | ConvertFrom-Json
Check "an event with no comments never calls out" "NothingToProcess" $nothing.failureReason "no quota spent on an empty event"

Check "a participant asks for the summary" 403 (Req POST "/api/ai/events/$reviewedId/feedback-summary" $participant1 @{}).Status "reading feedback is the organizer's"

# --- 9. the approval gate -------------------------------------------------------

Section "9. The approval gate refuses what it should"

# A day of its own, for the same reason as section 8: a submission claims its room (ADR-0206),
# and a clash with an hour the sections above already hold would fail as a venue conflict that
# reads like a gate problem.
$gateDay = $eventDay.AddDays(4)

# Nothing reaches the public without an Admin saying so (ADR-0016), and there is no publish
# endpoint at all - an event gets there only through approve. So "publishing an event that was
# never approved" has two ways to be tried: act on a submission still waiting for its decision,
# or skip the submission altogether.
$waiting = Req POST "/api/events" $organizer (EventBody $gateDay "Waiting for approval" 10 10 12)
$waitingId = ($waiting.Body | ConvertFrom-Json).id
Req POST "/api/events/$waitingId/submit-for-approval" $organizer $null | Out-Null

$notYet = Req POST "/api/events/$waitingId/tickets" $participant2 @{}
Check "nobody registers before it is approved" 409 $notYet.Status (Detail $notYet)
Check "  ...with the not-open code" "REGISTRATION_NOT_OPEN" (ErrorCode $notYet) ""

$unsubmitted = Req POST "/api/events" $organizer (EventBody $gateDay "Never submitted" 10 13 15)
$unsubmittedId = ($unsubmitted.Body | ConvertFrom-Json).id
$skipped = Req POST "/api/events/$unsubmittedId/approve" $admin $null
Check "an Admin cannot approve a draft nobody submitted" 409 $skipped.Status (Detail $skipped)

# The organizer who submitted it is exactly who must not be able to approve it.
Check "the organizer approves their own event" 403 (Req POST "/api/events/$waitingId/approve" $organizer $null).Status "approving is the Admin's"

Check "an Admin approves it" 200 (Req POST "/api/events/$waitingId/approve" $admin $null).Status ""
$reapproved = Req POST "/api/events/$waitingId/approve" $admin $null
Check "and cannot approve it a second time" 409 $reapproved.Status (Detail $reapproved)

# A rejection has to say why - the reason is what the organizer acts on, and it reaches them by
# email (ADR-0017). An empty one is refused before any rule is consulted; the same call with a
# reason is the control.
$sentBack = Req POST "/api/events" $organizer (EventBody $gateDay "Sent back" 10 16 18)
$sentBackId = ($sentBack.Body | ConvertFrom-Json).id
Req POST "/api/events/$sentBackId/submit-for-approval" $organizer $null | Out-Null

$noReason = Req POST "/api/events/$sentBackId/reject" $admin @{ reason = "" }
Check "a rejection with no reason is refused" 400 $noReason.Status "validation, before any rule"
$withReason = Req POST "/api/events/$sentBackId/reject" $admin @{ reason = "The room is too small for this." }
Check "the same rejection with a reason goes through" 200 $withReason.Status ""
Check "  ...and the event is a draft again" "Draft" (($withReason.Body | ConvertFrom-Json).status) ""

# --- back to seed state ---------------------------------------------------------

Section "Cleaning up"

# One statement per call. psql -c runs a batch as one transaction, so a refusal in its last
# statement would silently undo the ones before it and the checks below would be the first
# anybody heard of it.
Sql "DELETE FROM check_ins;" | Out-Null
Sql "DELETE FROM tickets;" | Out-Null
Sql "DELETE FROM events;" | Out-Null

# Its own sessions only. Five sign-ins leave five refresh tokens behind, and this script claims
# to delete everything it creates - but a colleague signed in to the app on this machine is not
# something it created, and deleting the whole table signed them out.
Sql "DELETE FROM refresh_tokens WHERE created_date >= '$startedAt';" | Out-Null

# The two profiles filled in at the start go back to exactly what they were.
foreach ($email in $participantEmails) {
    $dob, $gender = $originalProfiles[$email] -split '\|', 2
    $dobSql = if ($dob) { "'$dob'" } else { "NULL" }
    $genderSql = if ($gender) { "'$gender'" } else { "NULL" }
    Sql "UPDATE users SET date_of_birth = $dobSql, gender = $genderSql WHERE email='$email';" | Out-Null
}

# The audit trail is the third thing this script now writes without meaning to: publishing,
# completing, reviewing and a failing assist are all recorded (ADR-0102), and audit_logs has
# no foreign key to events or tickets, so deleting those leaves eleven rows behind. Only the
# ones from this run go - deleting the table would take a colleague's real usage with it,
# which is the same reasoning that stopped this script pinning the user count.
Sql "DELETE FROM audit_logs WHERE created_date >= '$startedAt';" | Out-Null
# Same omission as the shrink above: this restore was answering 400 too, so the venue was
# never actually put back to 250 and the next run started from whatever the last one left.
Req PUT "/api/venues/$venueId" $admin @{
    name = "Main Auditorium"; address = "Teknopark İstanbul, Pendik, İstanbul"; city = "İstanbul"; capacity = 250
} | Out-Null

# What this asserts is that the script left nothing behind, not that the database is
# pristine. Pinning the user count was wrong: anybody who has signed up through the real
# registration screen would fail it, and a colleague trying the app is not contamination.
$leftBehind = (Sql "SELECT (SELECT count(*) FROM events)||'/'||(SELECT count(*) FROM tickets)||'/'||(SELECT count(*) FROM feedbacks);").Trim()
Check "events/tickets/feedbacks this script created" "0/0/0" $leftBehind ""

# Counted the same way it was deleted, so this catches a row written by an action nobody
# thought to clean up rather than only the ones already known about.
$auditLeft = (Sql "SELECT count(*) FROM audit_logs WHERE created_date >= '$startedAt';").Trim()
Check "audit rows this run wrote" "0" $auditLeft ""

# The fixtures it depends on, on the other hand, must still be there - as they were when the
# run started, whatever this machine's seed wrote.
$fixtures = (Sql "SELECT (SELECT count(*) FROM categories)||'/'||(SELECT count(*) FROM venues);").Trim()
Check "the categories and venues are as they were" $fixturesAtStart $fixtures ""

# And so must the two profiles it borrowed.
$profilesBefore = ($participantEmails | ForEach-Object { $originalProfiles[$_] }) -join ' '
$profilesNow = ($participantEmails | ForEach-Object { (Sql "SELECT coalesce(date_of_birth::text, '')||'|'||coalesce(gender, '') FROM users WHERE email='$_';").Trim() }) -join ' '
Check "the participants' profiles are as they were" $profilesBefore $profilesNow ""

Write-Host ""
if ($script:fail -eq 0) {
    Write-Host "  $script:pass scenarios behaved as documented." -ForegroundColor Green
}
else {
    Write-Host "  $script:pass passed, $script:fail did not. Read the lines above before the demo." -ForegroundColor Red
}
Write-Host ""

exit $script:fail
