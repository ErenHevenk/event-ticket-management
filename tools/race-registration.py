#!/usr/bin/env python3
"""Race concurrent registrations against a running API + Postgres container (ADR-0306).

Three scenarios, all fired with both requests started before either is awaited:

  A. oversell       - two different participants racing for the last seat of a
                      capacity-1 event.
  B. cap-exceed     - one participant racing themselves with two multi-attendee
                      registrations that together would pass the ten-ticket cap.
  C. party-oversell - two different participants, each registering a party of
                      three, racing for a five-seat event - together they ask
                      for six, so exactly one party fits (#78).

Usage:
  python3 tools/race-registration.py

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
    # Read through `dotnet user-secrets` rather than the raw secrets.json path - this
    # machine's username contains a non-ASCII character that the direct file path mangles.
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
    """#76's gate refuses every registration for a caller with no date of birth or gender on
    file. A clean seed leaves both null, which refuses every trial with a 409 that reads exactly
    like a concurrency failure rather than like a missing profile (#170). Returns what was there
    before, so main() can put it back once racing is done - these tools already clean up their
    events and tickets afterward, and a participant's profile deserves the same discipline."""
    original = read_profile(user_id)
    if original[0] is None or original[1] is None:
        write_profile(user_id, "1995-06-01", "PreferNotToSay")
    return original


def request(method: str, path: str, token: str | None, body) -> tuple[int, dict | str]:
    headers = {"Accept": "application/json"}
    data = None
    if token:
        headers["Authorization"] = f"Bearer {token}"
    if body is not None:
        headers["Content-Type"] = "application/json"
        data = json.dumps(body).encode()
    req = urllib.request.Request(f"{BASE}{path}", data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=30) as resp:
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


def register(token: str, event_id: str, attendee_count: int) -> tuple[int, dict | str]:
    attendees = [
        {"firstName": f"A{i}", "surname": "Attendee", "dateOfBirth": None, "gender": None, "nationality": None, "idNumber": None}
        for i in range(attendee_count)
    ]
    return request("POST", f"/api/events/{event_id}/tickets", token, {"attendees": attendees})


def create_published_event(organizer_token: str, admin_token: str, title: str, capacity: int, venue_id: str, category_id: str) -> str:
    day = (datetime.now(timezone.utc) + timedelta(days=250)).replace(hour=0, minute=0, second=0, microsecond=0)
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


def cleanup(event_id: str) -> None:
    sql(f"DELETE FROM check_ins WHERE ticket_id IN (SELECT id FROM tickets WHERE event_id = '{event_id}');")
    sql(f"DELETE FROM tickets WHERE event_id = '{event_id}';")
    sql(f"DELETE FROM events WHERE id = '{event_id}';")


def scenario_a_oversell(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id) -> bool:
    print(f"oversell, {TRIALS} trials (two participants, one seat, both started together)")
    print()
    clean = 0

    for trial in range(1, TRIALS + 1):
        event_id = create_published_event(
            organizer_token, admin_token, f"Oversell race {int(time.time())}-{trial}", capacity=1, venue_id=venue_id, category_id=category_id
        )

        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            left = pool.submit(register, participant1_token, event_id, 1)
            right = pool.submit(register, participant2_token, event_id, 1)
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


def scenario_b_cap_exceeded(organizer_token, admin_token, participant1_token, venue_id, category_id) -> bool:
    print()
    print(f"cap-exceeded, {TRIALS} trials (one participant, two six-attendee registrations, cap is ten)")
    print()
    clean = 0

    for trial in range(1, TRIALS + 1):
        event_id = create_published_event(
            organizer_token, admin_token, f"Cap race {int(time.time())}-{trial}", capacity=100, venue_id=venue_id, category_id=category_id
        )

        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            left = pool.submit(register, participant1_token, event_id, 6)
            right = pool.submit(register, participant1_token, event_id, 6)
            (s1, b1), (s2, b2) = left.result(), right.result()

        active_tickets = int(sql(f"SELECT count(*) FROM tickets WHERE event_id = '{event_id}' AND status <> 'Cancelled';"))
        loser_body = b1 if s1 == 409 else b2
        loser_code = loser_body.get("errorCode") if isinstance(loser_body, dict) else None

        ok = sorted([s1, s2]) == [201, 409] and active_tickets == 6 and loser_code == "PERSONAL_CAP_EXCEEDED"
        if ok:
            clean += 1

        print(f"  {s1}/{s2} -> {active_tickets} ticket(s) held, loser errorCode={loser_code!r}  {'ok' if ok else '** unexpected **'}")

        cleanup(event_id)

    print()
    print(f"... {clean} of {TRIALS} clean, cap never exceeded" if clean == TRIALS else f"... {clean} of {TRIALS} clean")
    return clean == TRIALS


def scenario_c_party_oversell(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id) -> bool:
    print()
    print(f"party-oversell, {TRIALS} trials (two participants, three-attendee parties, five seats)")
    print()
    clean = 0

    for trial in range(1, TRIALS + 1):
        event_id = create_published_event(
            organizer_token, admin_token, f"Party race {int(time.time())}-{trial}", capacity=5, venue_id=venue_id, category_id=category_id
        )

        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            left = pool.submit(register, participant1_token, event_id, 3)
            right = pool.submit(register, participant2_token, event_id, 3)
            (s1, b1), (s2, b2) = left.result(), right.result()

        active_tickets = int(sql(f"SELECT count(*) FROM tickets WHERE event_id = '{event_id}' AND status <> 'Cancelled';"))
        loser_body = b1 if s1 == 409 else b2
        loser_code = loser_body.get("errorCode") if isinstance(loser_body, dict) else None

        ok = sorted([s1, s2]) == [201, 409] and active_tickets == 3 and loser_code == "NOT_ENOUGH_SEATS_FOR_PARTY"
        if ok:
            clean += 1

        print(f"  {s1}/{s2} -> {active_tickets} ticket(s) held, loser errorCode={loser_code!r}  {'ok' if ok else '** unexpected **'}")

        cleanup(event_id)

    print()
    print(f"... {clean} of {TRIALS} clean, no party half-succeeded" if clean == TRIALS else f"... {clean} of {TRIALS} clean")
    return clean == TRIALS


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

    venue_id = sql("SELECT id::text FROM venues WHERE name='Main Auditorium';")
    # Not a name, on purpose: the founding four (Software, Music, Business, Sports) were
    # replaced in ADR-0020 §8 and only survive a fresh seed if they already have events on this
    # machine (ADR-0208's migration). Any category works for a capacity race (#170).
    category_id = sql("SELECT id::text FROM categories LIMIT 1;")

    # #76's gate refuses every trial on a clean seed (#170) - fill what it needs and put it back
    # once racing is done, regardless of how the scenarios below turn out.
    participant1_original_profile = ensure_profile_complete(participant1_id)
    participant2_original_profile = ensure_profile_complete(participant2_id)

    try:
        a_clean = scenario_a_oversell(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id)
        b_clean = scenario_b_cap_exceeded(organizer_token, admin_token, participant1_token, venue_id, category_id)
        c_clean = scenario_c_party_oversell(organizer_token, admin_token, participant1_token, participant2_token, venue_id, category_id)
    finally:
        write_profile(participant1_id, *participant1_original_profile)
        write_profile(participant2_id, *participant2_original_profile)

    return 0 if a_clean and b_clean and c_clean else 2


if __name__ == "__main__":
    raise SystemExit(main())
