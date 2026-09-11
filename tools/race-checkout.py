#!/usr/bin/env python3
"""Race concurrent checkouts against a running API + Postgres container (ADR-0020 §5, #108).

Two scenarios, both fired with every request started before any is awaited:

  A. oversell  - two different participants racing for the last seat of a
                 capacity-1 event, through checkout rather than registration -
                 the same mechanism (TicketRegistrar), a new caller.
  B. deadlock  - two different participants, each checking out a two-line
                 order across the *same two* events but listed in *opposite*
                 order in the request body. Proves IRowLock.OnEventsAsync's
                 own ORDER BY id actually prevents the deadlock two requests
                 taking multi-row locks in opposite orders would otherwise
                 hit, not merely that it looks tidy.

Usage:
  python3 tools/race-checkout.py

Needs Docker, the API on http://localhost:5080, and the usual local setup.
Prints the two-column trial tables described in docs/TESTING.md.
"""
from __future__ import annotations

import base64
import concurrent.futures
import hashlib
import hmac
import json
import subprocess
import sys
import time
import urllib.error
import urllib.request
from datetime import datetime, timedelta, timezone
from pathlib import Path

BASE = "http://localhost:5080"
REPO = Path(__file__).resolve().parent.parent
TRIALS = 6


def b64url(raw: bytes) -> str:
    return base64.urlsafe_b64encode(raw).decode().rstrip("=")


def mint_token(signing_key: str, user_id: str, name: str, email: str, role: str) -> str:
    header = b64url(json.dumps({"alg": "HS256", "typ": "JWT"}, separators=(",", ":")).encode())
    now = int(time.time())
    payload = b64url(
        json.dumps(
            {
                "sub": user_id,
                "name": name,
                "email": email,
                "role": role,
                "iss": "EventTicket",
                "aud": "EventTicket.Client",
                "iat": now,
                "exp": now + 7200,
            },
            separators=(",", ":"),
        ).encode()
    )
    signing_input = f"{header}.{payload}".encode()
    signature = b64url(hmac.new(signing_key.encode(), signing_input, hashlib.sha256).digest())
    return f"{header}.{payload}.{signature}"


def jwt_signing_key() -> str:
    result = subprocess.run(
        ["dotnet", "user-secrets", "--project", "src/EventTicket.API", "list"],
        cwd=REPO,
        capture_output=True,
        text=True,
        check=True,
    )
    for line in result.stdout.splitlines():
        if line.startswith("Jwt:Key"):
            return line.split("=", 1)[1].strip()
    raise RuntimeError("Jwt:Key not found in user-secrets")


def sql(query: str) -> str:
    result = subprocess.run(
        ["docker", "compose", "exec", "-T", "postgres", "psql", "-U", "eventticket", "-d", "eventticket", "-t", "-A", "-c", query],
        cwd=REPO,
        capture_output=True,
        text=True,
        check=True,
    )
    return result.stdout.strip()


def user_row(email: str) -> tuple[str, str, str]:
    row = sql(f"SELECT id::text, name, role FROM users WHERE email = '{email}';")
    parts = row.split("|")
    return parts[0], parts[1], parts[2]


def read_profile(user_id: str) -> tuple[str | None, str | None]:
    row = sql(f"SELECT coalesce(date_of_birth::text, ''), coalesce(gender, '') FROM users WHERE id = '{user_id}';")
    dob, gender = row.split("|")
    return dob or None, gender or None


def write_profile(user_id: str, date_of_birth: str | None, gender: str | None) -> None:
    dob_sql = f"'{date_of_birth}'" if date_of_birth else "NULL"
    gender_sql = f"'{gender}'" if gender else "NULL"
    sql(f"UPDATE users SET date_of_birth = {dob_sql}, gender = {gender_sql} WHERE id = '{user_id}';")


def ensure_profile_complete(user_id: str) -> tuple[str | None, str | None]:
    """#76's gate refuses every registration - and every checkout line, through the same
    TicketRegistrar - for a caller with no date of birth or gender on file. A clean seed leaves
    both null, which reads as a false "concurrency failure": both racers get 409 and zero
    tickets, indistinguishable from the guard actually working. Returns what was there before,
    so main() can put it back once racing is done - the same read/write/restore trio
    race-checkin.py and race-registration.py already use (#170), rather than writing over a
    profile and leaving it there on every run, clean or not."""
    original = read_profile(user_id)
    if original[0] is None or original[1] is None:
        write_profile(user_id, "1995-06-01", "PreferNotToSay")
    return original


def request(method: str, path: str, token: str | None, body, timeout: float = 30) -> tuple[int, dict | str]:
    headers = {"Accept": "application/json"}
    data = None
    if token:
        headers["Authorization"] = f"Bearer {token}"
    if body is not None:
        headers["Content-Type"] = "application/json"
        data = json.dumps(body).encode()
    req = urllib.request.Request(f"{BASE}{path}", data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            raw = resp.read().decode()
            try:
                return resp.status, json.loads(raw)
            except json.JSONDecodeError:
                return resp.status, raw
    except urllib.error.HTTPError as err:
        raw = err.read().decode()
        try:
            return err.code, json.loads(raw)
        except json.JSONDecodeError:
            return err.code, raw


def checkout_line(event_id: str, attendee_count: int) -> dict:
    return {
        "eventId": event_id,
        "attendees": [
            {"firstName": f"A{i}", "surname": "Attendee", "dateOfBirth": None, "gender": None, "nationality": None, "idNumber": None}
            for i in range(attendee_count)
        ],
    }


def checkout(token: str, lines: list[dict], timeout: float = 30) -> tuple[int, dict | str]:
    return request("POST", "/api/checkout", token, {"lines": lines}, timeout=timeout)


def create_published_event(
    organizer_token: str, admin_token: str, title: str, capacity: int, price: float,
    venue_id: str, category_id: str, day_offset: int = 250,
) -> str:
    # day_offset lets two events in the same trial share a venue without ADR-0201/ADR-0203's
    # venue claim refusing the second as an overlap - the scenarios below only care about the
    # *event* row lock, not the venue one, so staggering the date is simpler than a second venue.
    day = (datetime.now(timezone.utc) + timedelta(days=day_offset)).replace(hour=0, minute=0, second=0, microsecond=0)
    body = {
        "venueId": venue_id,
        "categoryId": category_id,
        "title": title,
        "description": None,
        "coverImageUrl": "https://cdn.example.com/events/cover.jpg",
        "posterImageUrl": "https://cdn.example.com/events/poster.jpg",
        "startDate": day.replace(hour=10).isoformat().replace("+00:00", "Z"),
        "endDate": day.replace(hour=14).isoformat().replace("+00:00", "Z"),
        "registrationStartDate": (datetime.now(timezone.utc) - timedelta(days=1)).isoformat().replace("+00:00", "Z"),
        "registrationEndDate": day.replace(hour=10).isoformat().replace("+00:00", "Z"),
        "capacity": capacity,
        "price": price,
    }
    status, created = request("POST", "/api/events", organizer_token, body)
    if status != 201:
        raise RuntimeError(f"could not create event: {status} {created}")
    event_id = created["id"]

    status, _ = request("POST", f"/api/events/{event_id}/submit-for-approval", organizer_token, None)
    if status != 200:
        raise RuntimeError(f"could not submit event: {status}")

    status, _ = request("POST", f"/api/events/{event_id}/approve", admin_token, None)
    if status != 200:
        raise RuntimeError(f"could not approve event: {status}")

    return event_id


def cleanup(*event_ids: str) -> None:
    ids = ", ".join(f"'{e}'" for e in event_ids)
    sql(f"DELETE FROM check_ins WHERE ticket_id IN (SELECT id FROM tickets WHERE event_id IN ({ids}));")
    sql(f"DELETE FROM tickets WHERE event_id IN ({ids});")
    sql(f"DELETE FROM cart_items WHERE event_id IN ({ids});")
    sql(f"DELETE FROM events WHERE id IN ({ids});")


def scenario_a_oversell(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id) -> bool:
    print(f"checkout oversell, {TRIALS} trials (two participants, one seat, both started together)")
    print()
    clean = 0

    for trial in range(1, TRIALS + 1):
        event_id = create_published_event(
            organizer_token, admin_token, f"Checkout oversell {int(time.time())}-{trial}",
            capacity=1, price=25, venue_id=venue_id, category_id=category_id, day_offset=200,
        )

        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            left = pool.submit(checkout, participant1_token, [checkout_line(event_id, 1)])
            right = pool.submit(checkout, participant2_token, [checkout_line(event_id, 1)])
            (s1, b1), (s2, b2) = left.result(), right.result()

        active_tickets = int(sql(f"SELECT count(*) FROM tickets WHERE event_id = '{event_id}' AND status <> 'Cancelled';"))
        ok = sorted([s1, s2]) == [201, 409] and active_tickets == 1
        if ok:
            clean += 1

        print(f"  {s1}/{s2} -> {active_tickets} ticket(s) in the database  {'ok' if ok else '** unexpected, oversold **'}")

        cleanup(event_id)

    print()
    print(f"... {clean} of {TRIALS} clean, none oversold" if clean == TRIALS else f"... {clean} of {TRIALS} clean")
    return clean == TRIALS


def scenario_b_deadlock(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id) -> tuple[bool, list[str]]:
    print()
    print(f"cross-event lock order, {TRIALS} trials (two participants, two events each, opposite line order)")
    print()
    clean = 0
    rows: list[str] = []

    for trial in range(1, TRIALS + 1):
        event_a = create_published_event(
            organizer_token, admin_token, f"Deadlock race A {int(time.time())}-{trial}",
            capacity=2, price=10, venue_id=venue_id, category_id=category_id, day_offset=250,
        )
        event_b = create_published_event(
            organizer_token, admin_token, f"Deadlock race B {int(time.time())}-{trial}",
            capacity=2, price=10, venue_id=venue_id, category_id=category_id, day_offset=251,
        )

        # participant1 orders [A, B]; participant2 orders [B, A] - the same two rows, opposite
        # request order. A short timeout so a real deadlock (Postgres's own detector waits on
        # its deadlock_timeout, ~1s, before killing one side) shows up as a timeout/error
        # rather than the script hanging.
        start = time.monotonic()
        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            left = pool.submit(
                checkout, participant1_token,
                [checkout_line(event_a, 1), checkout_line(event_b, 1)], 15)
            right = pool.submit(
                checkout, participant2_token,
                [checkout_line(event_b, 1), checkout_line(event_a, 1)], 15)
            try:
                (s1, b1), (s2, b2) = left.result(), right.result()
                elapsed = time.monotonic() - start
                tickets_a = int(sql(f"SELECT count(*) FROM tickets WHERE event_id = '{event_a}' AND status <> 'Cancelled';"))
                tickets_b = int(sql(f"SELECT count(*) FROM tickets WHERE event_id = '{event_b}' AND status <> 'Cancelled';"))
                ok = s1 == 201 and s2 == 201 and tickets_a == 2 and tickets_b == 2
                row = f"  {s1}/{s2} in {elapsed:4.1f}s -> A={tickets_a} B={tickets_b}  {'ok' if ok else '** unexpected **'}"
            except (concurrent.futures.TimeoutError, urllib.error.URLError) as err:
                elapsed = time.monotonic() - start
                ok = False
                row = f"  TIMEOUT/ERROR after {elapsed:4.1f}s ({err})  ** deadlocked or one side never returned **"

        if ok:
            clean += 1
        print(row)
        rows.append(row)

        cleanup(event_a, event_b)

    print()
    print(f"... {clean} of {TRIALS} clean, no deadlock" if clean == TRIALS else f"... {clean} of {TRIALS} clean")
    return clean == TRIALS, rows


def main() -> int:
    signing_key = jwt_signing_key()

    organizer_id, organizer_name, _ = user_row("organizer@eventticket.local")
    organizer_token = mint_token(signing_key, organizer_id, organizer_name, "organizer@eventticket.local", "Organizer")

    admin_id, admin_name, _ = user_row("admin@eventticket.local")
    admin_token = mint_token(signing_key, admin_id, admin_name, "admin@eventticket.local", "Admin")

    participant1_id, participant1_name, _ = user_row("participant1@eventticket.local")
    participant1_token = mint_token(signing_key, participant1_id, participant1_name, "participant1@eventticket.local", "Participant")

    participant2_id, participant2_name, _ = user_row("participant2@eventticket.local")
    participant2_token = mint_token(signing_key, participant2_id, participant2_name, "participant2@eventticket.local", "Participant")

    # #76's profile gate landed after this tool was written - a clean seed leaves both
    # participants' profiles empty, which refuses every checkout with 409 before the row lock
    # is ever reached and looks exactly like the race failing. Put back once racing is done,
    # whatever else happens below - the same discipline this tool already applies to the events
    # and tickets it creates.
    participant1_original_profile = ensure_profile_complete(participant1_id)
    participant2_original_profile = ensure_profile_complete(participant2_id)

    try:
        venue_id = sql("SELECT id::text FROM venues WHERE name='Main Auditorium';")
        # Not a name, on purpose: the founding four (Software, Music, Business, Sports) were
        # replaced in ADR-0020 §8 and only survive a fresh seed if they already have events on
        # this machine (ADR-0208's migration). Any category works for a capacity race - what
        # matters is that it exists.
        category_id = sql("SELECT id::text FROM categories LIMIT 1;")

        a_clean = scenario_a_oversell(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id)
        b_clean, _ = scenario_b_deadlock(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id)

        return 0 if a_clean and b_clean else 2
    finally:
        write_profile(participant1_id, *participant1_original_profile)
        write_profile(participant2_id, *participant2_original_profile)


if __name__ == "__main__":
    raise SystemExit(main())
