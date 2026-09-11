#!/usr/bin/env python3
"""Race two simultaneous waitlist joins, same participant, same event, against a running
API + Postgres container.

This is a confirmation, not a proof of a newly-added lock: `ux_waitlist_entries_event_user`
already makes a second row impossible (see docs/BUSINESS_RULES.md). What this checks is that
the *loser* of the race gets the same coded refusal the sequential check gives
(`ALREADY_ON_WAITLIST`), not the exception handler's generic, uncoded "This record already
exists." - see `WaitlistPersistenceConflicts`.

Usage:
  python3 tools/race-waitlist-join.py

Needs Docker, the API on http://localhost:5080, and the usual local setup.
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
    # docker compose exec scopes by the current directory's project name, which breaks from a
    # git worktree whose directory does not match whatever project name the compose stack was
    # started under. docker exec against the container by name sidesteps that entirely and
    # works the same from any worktree.
    result = subprocess.run(
        ["docker", "exec", "-i", "eventticket-postgres", "psql", "-U", "eventticket", "-d", "eventticket", "-t", "-A", "-c", query],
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
    """The filler registers for real (to fill the one seat), and ADR-0104's gate refuses that
    for a caller with no date of birth or gender on file - same trap race-checkin.py already
    names. Returns what was there before, so main() can put it back once racing is done."""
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


def join_waitlist(token: str, event_id: str) -> tuple[int, dict | str]:
    return request("POST", f"/api/events/{event_id}/waitlist", token, None)


def main() -> int:
    signing_key = jwt_signing_key()

    organizer_id, organizer_name, _ = user_row("organizer@eventticket.local")
    organizer_token = mint_token(
        signing_key, organizer_id, organizer_name, "organizer@eventticket.local", "Organizer"
    )
    admin_id, admin_name, _ = user_row("admin@eventticket.local")
    admin_token = mint_token(signing_key, admin_id, admin_name, "admin@eventticket.local", "Admin")

    # The one who fills the single seat, so the event is full before the race starts.
    filler_id, filler_name, _ = user_row("participant1@eventticket.local")
    filler_token = mint_token(
        signing_key, filler_id, filler_name, "participant1@eventticket.local", "Participant"
    )
    # The one racing themselves for a waitlist spot.
    racer_id, racer_name, _ = user_row("participant2@eventticket.local")
    racer_token = mint_token(
        signing_key, racer_id, racer_name, "participant2@eventticket.local", "Participant"
    )

    venue_id = sql("SELECT id::text FROM venues WHERE name='Main Auditorium';")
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
            "capacity": 1,
            "price": 0,
        }

    # The filler registers for real to occupy the one seat - ADR-0104's gate refuses that on a
    # clean seed. Fill what it needs and put it back once racing is done, whatever else happens.
    filler_original_profile = ensure_profile_complete(filler_id)

    title = f"Waitlist race {int(time.time())}"
    status, created = request("POST", "/api/events", organizer_token, event_body(title))
    if status != 201:
        print(f"Could not create event: {status} {created}", file=sys.stderr)
        return 1
    event_id = created["id"]

    status, _ = request("POST", f"/api/events/{event_id}/submit-for-approval", organizer_token, None)
    if status != 200:
        print(f"Could not submit event for approval: {status}", file=sys.stderr)
        return 1

    status, _ = request("POST", f"/api/events/{event_id}/approve", admin_token, None)
    if status != 200:
        print(f"Could not approve event: {status}", file=sys.stderr)
        return 1

    print("waitlist duplicate-join race, 8 trials (same participant, two joins started together)")
    print()
    clean = 0

    try:
        for trial in range(1, TRIALS + 1):
            # Fill the one seat, so the event is full and the racer's joins can succeed at all.
            status, tickets = request("POST", f"/api/events/{event_id}/tickets", filler_token, {})
            if status != 201:
                print(f"trial {trial}: filler registration failed {status} {tickets}", file=sys.stderr)
                return 1

            with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
                left = pool.submit(join_waitlist, racer_token, event_id)
                right = pool.submit(join_waitlist, racer_token, event_id)
                (s1, b1), (s2, b2) = left.result(), right.result()

            ordered = sorted([(s1, b1), (s2, b2)], key=lambda item: item[0])
            low_status, low_body = ordered[0]
            high_status, high_body = ordered[1]

            loser_code = high_body.get("errorCode") if isinstance(high_body, dict) else None

            entry_count = sql(
                f"SELECT count(*) FROM waitlist_entries WHERE event_id = '{event_id}' AND user_id = '{racer_id}';"
            )

            ok = (
                low_status == 201
                and high_status == 409
                and loser_code == "ALREADY_ON_WAITLIST"
                and entry_count == "1"
            )
            if ok:
                clean += 1

            print(
                f"  {high_status}/{low_status} -> 1 joined, loser errorCode={loser_code!r}, "
                f"rows in db={entry_count}  {'ok' if ok else '** unexpected **'}"
            )

            # Tear down this trial's rows so the next one starts from the same clean state.
            sql(f"DELETE FROM waitlist_entries WHERE event_id = '{event_id}';")
            sql(f"DELETE FROM tickets WHERE event_id = '{event_id}';")

        print()
        print(f"... {clean} of {TRIALS} clean")

        return 0 if clean == TRIALS else 2
    finally:
        sql(f"DELETE FROM waitlist_entries WHERE event_id = '{event_id}';")
        sql(f"DELETE FROM tickets WHERE event_id = '{event_id}';")
        sql(f"DELETE FROM events WHERE id = '{event_id}';")
        write_profile(filler_id, *filler_original_profile)


if __name__ == "__main__":
    raise SystemExit(main())
