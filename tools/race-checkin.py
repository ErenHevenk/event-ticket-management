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
SECRETS = Path.home() / ".microsoft/usersecrets/877f3023-c57f-4356-abf8-de6738b8dc71/secrets.json"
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
    secrets = json.loads(SECRETS.read_text(encoding="utf-8-sig"))
    signing_key = secrets["Jwt:Key"]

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
    category_id = sql("SELECT id::text FROM categories WHERE name='Software';")

    day = (datetime.now(timezone.utc) + timedelta(days=200)).replace(hour=0, minute=0, second=0, microsecond=0)

    def event_body(title: str) -> dict:
        return {
            "venueId": venue_id,
            "categoryId": category_id,
            "title": title,
            "description": None,
            "imageUrl": None,
            "startDate": day.replace(hour=10).isoformat().replace("+00:00", "Z"),
            "endDate": day.replace(hour=14).isoformat().replace("+00:00", "Z"),
            "registrationStartDate": (datetime.now(timezone.utc) - timedelta(days=1)).isoformat().replace("+00:00", "Z"),
            "registrationEndDate": day.replace(hour=10).isoformat().replace("+00:00", "Z"),
            "capacity": 100,
        }

    title = f"Double-scan race {int(time.time())}"
    status, created = request("POST", "/api/events", organizer_token, event_body(title))
    if status != 201:
        print(f"Could not create event: {status} {created}", file=sys.stderr)
        return 1
    event_id = created["id"]

    status, _ = request("POST", f"/api/events/{event_id}/publish", organizer_token, None)
    if status != 200:
        print(f"Could not publish event: {status}", file=sys.stderr)
        return 1

    print("double-scan race, 8 trials (staff + admin, same ticket, both started together)")
    print()
    clean = 0

    for trial in range(1, TRIALS + 1):
        status, ticket = request("POST", f"/api/events/{event_id}/tickets", participant_token, {})
        if status != 201:
            print(f"trial {trial}: registration failed {status} {ticket}", file=sys.stderr)
            return 1

        code = ticket["ticketNumber"]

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


if __name__ == "__main__":
    raise SystemExit(main())
