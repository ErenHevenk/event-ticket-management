#!/usr/bin/env python3
"""Race two simultaneous check-ins against a running API + Postgres container.

Usage:
  python3 tools/race-checkin.py

Needs Colima/Docker, the API on http://localhost:5080, and the usual local setup.
Prints the two-column trial table described in docs/TESTING.md.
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
TRIALS = 8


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
    # Read through `dotnet user-secrets` rather than the raw secrets.json path - the direct
    # path (this tool's original approach) is a macOS/Linux convention this repo has since moved
    # off of, and separately mangles on a machine whose username has a non-ASCII character (#170
    # found this tool still broken here; race-registration.py already carries the fix).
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
    before, so main() can put it back once racing is done - this tool already cleans up its
    events and tickets afterward, and a participant's profile deserves the same discipline."""
    original = read_profile(user_id)
    if original[0] is None or original[1] is None:
        write_profile(user_id, "1995-06-01", "PreferNotToSay")
    return original


def request(method: str, path: str, token: str | None, body: dict | None = None) -> tuple[int, dict | str]:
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


def check_in(token: str, code: str) -> tuple[int, dict | str]:
    return request("POST", "/api/check-ins", token, {"qrToken": code})


def main() -> int:
    signing_key = jwt_signing_key()

    staff_id, staff_name, _ = user_row("staff@eventticket.local")
    admin_id, admin_name, _ = user_row("admin@eventticket.local")
    staff_token = mint_token(signing_key, staff_id, staff_name, "staff@eventticket.local", "Staff")
    admin_token = mint_token(signing_key, admin_id, admin_name, "admin@eventticket.local", "Admin")

    organizer_id, organizer_name, _ = user_row("organizer@eventticket.local")
    organizer_token = mint_token(
        signing_key, organizer_id, organizer_name, "organizer@eventticket.local", "Organizer"
    )

    participant_id, participant_name, _ = user_row("participant1@eventticket.local")
    participant_token = mint_token(
        signing_key, participant_id, participant_name, "participant1@eventticket.local", "Participant"
    )

    venue_id = sql("SELECT id::text FROM venues WHERE name='Main Auditorium';")
    # Not a name, on purpose: the founding four (Software, Music, Business, Sports) were
    # replaced in ADR-0020 §8 and only survive a fresh seed if they already have events on this
    # machine (ADR-0208's migration). Any category works for a check-in race (#170).
    category_id = sql("SELECT id::text FROM categories LIMIT 1;")

    day = (datetime.now(timezone.utc) + timedelta(days=200)).replace(hour=0, minute=0, second=0, microsecond=0)

    def event_body(title: str) -> dict:
        return {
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
            "capacity": 100,
        }

    # #76's gate refuses every trial's own registration on a clean seed (#170) - fill what it
    # needs and put it back once racing is done, whatever else happens below.
    participant_original_profile = ensure_profile_complete(participant_id)

    try:
        title = f"Double-scan race {int(time.time())}"
        status, created = request("POST", "/api/events", organizer_token, event_body(title))
        if status != 201:
            print(f"Could not create event: {status} {created}", file=sys.stderr)
            return 1
        event_id = created["id"]

        # There is no /publish endpoint - an event reaches Published through the approval
        # workflow (submit-for-approval, then an Admin approves), the same two calls
        # race-checkout.py and race-registration.py already make. This tool's own /publish call
        # was stale (#170) and 404s on the current API.
        status, _ = request("POST", f"/api/events/{event_id}/submit-for-approval", organizer_token, None)
        if status != 200:
            print(f"Could not submit event for approval: {status}", file=sys.stderr)
            return 1

        status, _ = request("POST", f"/api/events/{event_id}/approve", admin_token, None)
        if status != 200:
            print(f"Could not approve event: {status}", file=sys.stderr)
            return 1

        print("double-scan race, 8 trials (staff + admin, same ticket, both started together)")
        print()
        clean = 0

        for trial in range(1, TRIALS + 1):
            # #78/ADR-0306: registration returns a list, one ticket per attendee - an empty
            # body still means exactly one, unattributed ticket, so index 0 is always there.
            # This tool's own single-ticket assumption was stale (#170).
            status, tickets = request("POST", f"/api/events/{event_id}/tickets", participant_token, {})
            if status != 201:
                print(f"trial {trial}: registration failed {status} {tickets}", file=sys.stderr)
                return 1

            code = tickets[0]["ticketNumber"]

            with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
                left = pool.submit(check_in, staff_token, code)
                right = pool.submit(check_in, admin_token, code)
                (s1, b1), (s2, b2) = left.result(), right.result()

            ordered = sorted([(s1, b1), (s2, b2)], key=lambda item: item[0])
            low_status, low_body = ordered[0]
            high_status, high_body = ordered[1]

            loser_code = None
            if isinstance(high_body, dict):
                loser_code = high_body.get("errorCode") or high_body.get("extensions", {}).get("errorCode")
            if high_status == 409 and loser_code != "TICKET_ALREADY_CHECKED_IN":
                # ProblemDetails puts errorCode in extensions; some clients flatten it.
                if isinstance(high_body, dict):
                    loser_code = high_body.get("errorCode")

            ok = low_status == 201 and high_status == 409 and loser_code == "TICKET_ALREADY_CHECKED_IN"
            if ok:
                clean += 1

            print(f"  {high_status}/{low_status} -> 1 admitted, loser errorCode={loser_code!r}  {'ok' if ok else '** unexpected **'}")

            sql(f"DELETE FROM check_ins WHERE ticket_id IN (SELECT id FROM tickets WHERE event_id = '{event_id}');")
            sql(f"DELETE FROM tickets WHERE event_id = '{event_id}';")

        print()
        print(f"... {clean} of {TRIALS} clean")

        # Tear down the fixture rows so the database stays tidy.
        sql(f"DELETE FROM check_ins WHERE ticket_id IN (SELECT id FROM tickets WHERE event_id = '{event_id}');")
        sql(f"DELETE FROM tickets WHERE event_id = '{event_id}';")
        sql(f"DELETE FROM events WHERE id = '{event_id}';")

        return 0 if clean == TRIALS else 2
    finally:
        write_profile(participant_id, *participant_original_profile)


if __name__ == "__main__":
    raise SystemExit(main())
