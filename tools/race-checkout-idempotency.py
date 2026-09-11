#!/usr/bin/env python3
"""Race two concurrent checkouts carrying the same Idempotency-Key (ADR-0313) against a running
API + Postgres container.

Two columns, run back to back against a capacity-2 event so a legitimate second purchase would
have had room if idempotency were not the thing stopping it - isolating this from the separate
oversell protection ADR-0300/ADR-0310 already prove elsewhere (tools/race-checkout.py):

  with the key     - both requests carry the same Idempotency-Key header.
  without one      - the same two requests, no header at all (today's default for a caller that
                      has not adopted it) - reproduces the original gap this ADR closes.

Each column runs TRIALS trials of two concurrent requests, and each scenario uses its own
participant: Checkout (ADR-0312) allows ten requests a minute per caller, TRIALS=5 puts one
scenario's own ten requests right at that ceiling, and sharing a participant across both
scenarios would run the second one straight into the first one's exhausted window. A trial
where either request comes back 429 is its own outcome - rate limited, not counted either way -
rather than being read as "bought twice" or "only one ticket", which is what it would otherwise
look like.

Usage:
  python3 tools/race-checkout-idempotency.py

Needs Docker, the API on http://localhost:5080, and the usual local setup.
"""
from __future__ import annotations

import base64
import concurrent.futures
import hashlib
import hmac
import json
import subprocess
import time
import urllib.error
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone
from pathlib import Path

BASE = "http://localhost:5080"
REPO = Path(__file__).resolve().parent.parent
TRIALS = 5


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
    # docker compose exec is scoped to the compose project name, which Compose derives from the
    # directory it is run from - this tool may run from a git worktree whose directory name
    # differs from wherever the stack was first brought up, and compose then claims the service
    # is not running even though the container plainly is. Talking to the container directly by
    # name sidesteps that.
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
    """#76's gate refuses every checkout line for a caller with no date of birth or gender on
    file. A clean seed can leave both null, which would read as a false "idempotency failure":
    both racers get 409 and zero tickets, indistinguishable from the mechanism actually working.
    Returns what was there before, so main() can put it back once racing is done."""
    original = read_profile(user_id)
    if original[0] is None or original[1] is None:
        write_profile(user_id, "1995-06-01", "PreferNotToSay")
    return original


def request(
    method: str, path: str, token: str | None, body,
    idempotency_key: str | None = None, timeout: float = 30,
) -> tuple[int, dict | str]:
    headers = {"Accept": "application/json"}
    data = None
    if token:
        headers["Authorization"] = f"Bearer {token}"
    if idempotency_key:
        headers["Idempotency-Key"] = idempotency_key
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


def checkout_line(event_id: str) -> dict:
    return {
        "eventId": event_id,
        "attendees": [
            {"firstName": "A", "surname": "Attendee", "dateOfBirth": None, "gender": None, "nationality": None, "idNumber": None}
        ],
    }


def checkout(token: str, event_id: str, idempotency_key: str | None, timeout: float = 30) -> tuple[int, dict | str]:
    return request("POST", "/api/checkout", token, {"lines": [checkout_line(event_id)]}, idempotency_key, timeout=timeout)


def create_published_event(
    organizer_token: str, admin_token: str, title: str, capacity: int, price: float,
    venue_id: str, category_id: str, day_offset: int,
) -> str:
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


def cleanup(event_id: str, participant_id: str) -> None:
    sql(f"DELETE FROM idempotency_keys WHERE user_id = '{participant_id}';")
    sql(f"DELETE FROM tickets WHERE event_id = '{event_id}';")
    sql(f"DELETE FROM cart_items WHERE event_id = '{event_id}';")
    sql(f"DELETE FROM events WHERE id = '{event_id}';")


def scenario_with_key(organizer_token, admin_token, participant_token, participant_id, venue_id, category_id) -> bool:
    print(f"checkout idempotency, {TRIALS} trials (same participant, same Idempotency-Key, both started together, capacity 2)")
    print()
    clean = 0
    rate_limited = 0

    for trial in range(1, TRIALS + 1):
        event_id = create_published_event(
            organizer_token, admin_token, f"Idempotency race with key {int(time.time())}-{trial}",
            capacity=2, price=10, venue_id=venue_id, category_id=category_id, day_offset=270,
        )
        key = str(uuid.uuid4())

        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            left = pool.submit(checkout, participant_token, event_id, key)
            right = pool.submit(checkout, participant_token, event_id, key)
            (s1, b1), (s2, b2) = left.result(), right.result()

        if s1 == 429 or s2 == 429:
            rate_limited += 1
            print(f"  {s1}/{s2} -> rate limited, not counted")
            cleanup(event_id, participant_id)
            continue

        active_tickets = int(sql(f"SELECT count(*) FROM tickets WHERE event_id = '{event_id}' AND status <> 'Cancelled';"))

        same_purchase = True
        if s1 == 201 and s2 == 201:
            same_purchase = b1[0]["purchaseId"] == b2[0]["purchaseId"]

        ok = active_tickets == 1 and same_purchase
        if ok:
            clean += 1

        print(f"  {s1}/{s2} -> {active_tickets} ticket(s) in the database  {'ok' if ok else '** unexpected, bought twice **'}")

        cleanup(event_id, participant_id)

    counted = TRIALS - rate_limited
    print()
    if rate_limited:
        print(f"... {clean} of {counted} clean ({rate_limited} of {TRIALS} rate limited, not counted)")
    else:
        print(f"... {clean} of {TRIALS} clean, never bought twice" if clean == TRIALS else f"... {clean} of {TRIALS} clean")
    return counted > 0 and clean == counted


def scenario_without_key(organizer_token, admin_token, participant_token, participant_id, venue_id, category_id) -> None:
    print()
    print(f"checkout idempotency, {TRIALS} trials (same participant, no Idempotency-Key - today's default for a caller that has not adopted it)")
    print()
    doubled = 0
    rate_limited = 0

    for trial in range(1, TRIALS + 1):
        event_id = create_published_event(
            organizer_token, admin_token, f"Idempotency race no key {int(time.time())}-{trial}",
            capacity=2, price=10, venue_id=venue_id, category_id=category_id, day_offset=271,
        )

        with concurrent.futures.ThreadPoolExecutor(max_workers=2) as pool:
            left = pool.submit(checkout, participant_token, event_id, None)
            right = pool.submit(checkout, participant_token, event_id, None)
            (s1, _), (s2, _) = left.result(), right.result()

        if s1 == 429 or s2 == 429:
            rate_limited += 1
            print(f"  {s1}/{s2} -> rate limited, not counted")
            cleanup(event_id, participant_id)
            continue

        active_tickets = int(sql(f"SELECT count(*) FROM tickets WHERE event_id = '{event_id}' AND status <> 'Cancelled';"))
        bought_twice = active_tickets == 2
        if bought_twice:
            doubled += 1

        outcome = "bought twice, as expected with no key" if bought_twice else "only one ticket"
        print(f"  {s1}/{s2} -> {active_tickets} ticket(s) in the database  {outcome}")

        cleanup(event_id, participant_id)

    counted = TRIALS - rate_limited
    print()
    if rate_limited:
        print(f"... {doubled} of {counted} bought twice - the gap ADR-0313's header exists to close ({rate_limited} of {TRIALS} rate limited, not counted)")
    else:
        print(f"... {doubled} of {TRIALS} bought twice - the gap ADR-0313's header exists to close")


def main() -> int:
    signing_key = jwt_signing_key()

    organizer_id, organizer_name, _ = user_row("organizer@eventticket.local")
    organizer_token = mint_token(signing_key, organizer_id, organizer_name, "organizer@eventticket.local", "Organizer")

    admin_id, admin_name, _ = user_row("admin@eventticket.local")
    admin_token = mint_token(signing_key, admin_id, admin_name, "admin@eventticket.local", "Admin")

    # One participant per scenario - see the module docstring. Sharing one would spend its
    # Checkout budget (ADR-0312, ten a minute) on the first scenario and run the second straight
    # into a 429 that has nothing to do with idempotency.
    participant1_id, participant1_name, _ = user_row("participant1@eventticket.local")
    participant1_token = mint_token(signing_key, participant1_id, participant1_name, "participant1@eventticket.local", "Participant")

    participant2_id, participant2_name, _ = user_row("participant2@eventticket.local")
    participant2_token = mint_token(signing_key, participant2_id, participant2_name, "participant2@eventticket.local", "Participant")

    original_profile1 = ensure_profile_complete(participant1_id)
    original_profile2 = ensure_profile_complete(participant2_id)

    try:
        venue_id = sql("SELECT id::text FROM venues WHERE name='Main Auditorium';")
        category_id = sql("SELECT id::text FROM categories LIMIT 1;")

        with_key_clean = scenario_with_key(
            organizer_token, admin_token, participant1_token, participant1_id, venue_id, category_id)
        scenario_without_key(
            organizer_token, admin_token, participant2_token, participant2_id, venue_id, category_id)

        return 0 if with_key_clean else 2
    finally:
        write_profile(participant1_id, *original_profile1)
        write_profile(participant2_id, *original_profile2)


if __name__ == "__main__":
    raise SystemExit(main())
