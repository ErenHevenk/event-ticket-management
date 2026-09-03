# Event & Ticket Management

A platform where organizers publish events, participants register and receive a QR ticket,
staff check people in at the door, and organizers watch the numbers move live.

Built as a five-person internship project on Angular 22, .NET 10 and PostgreSQL 18.

---

## What is here

| Path | What it holds |
| --- | --- |
| `src/EventTicket.Domain` | Entities, enums and the business rules as pure functions. References nothing. |
| `src/EventTicket.Application` | Commands, queries, handlers, validators, and the interfaces Infrastructure implements. |
| `src/EventTicket.Infrastructure` | EF Core persistence, SignalR, the language model client, hashing and QR generation. |
| `src/EventTicket.API` | Controllers, authentication, Swagger, global error handling, the hub endpoint. |
| `tests/EventTicket.Tests` | Unit tests for the rules, the handlers and the assist failure paths. |
| `frontend` | The Angular 22 application. |
| `docs` | Architecture, API contracts, data model, decisions and team process. |

The dependency direction is inward only: `API -> Infrastructure -> Application -> Domain`.
`docs/ARCHITECTURE.md` explains why, and what belongs in each layer.

---

## Getting it running

You need [.NET 10 SDK](https://dotnet.microsoft.com/download), [Node.js 22 or
newer](https://nodejs.org), and [Docker Desktop](https://www.docker.com/products/docker-desktop/).

### 1. Database and local configuration

One script does all of it: it generates a database password, starts PostgreSQL in Docker,
and stores the connection string in `dotnet user-secrets`. Nothing it writes is committed.

```powershell
# Windows
powershell -ExecutionPolicy Bypass -File tools\setup.ps1
```

```bash
# macOS / Linux
chmod +x tools/setup.sh
./tools/setup.sh
```

To enable the assist features at the same time, pass your provider key:

```powershell
powershell -ExecutionPolicy Bypass -File tools\setup.ps1 -AiApiKey "<your key>"
```

```bash
./tools/setup.sh "<your key>"
```

Without a key the application still builds, runs and demonstrates completely; the two
assist buttons simply report that the feature is unavailable.

### 2. The API

```bash
dotnet run --project src/EventTicket.API
```

It applies any pending migrations and seeds the development data on startup, then serves
Swagger at <http://localhost:5080/swagger>.

<details>
<summary><b>Or run the API in a container too</b></summary>

The database and the API together, without a .NET SDK on the machine:

```bash
docker compose --profile full up -d --build
```

Same address, same Swagger, same seeded accounts. It builds the API image, waits for
PostgreSQL to be *healthy* rather than merely started, then migrates and seeds exactly as
`dotnet run` does.

Two things to know:

- It is **opt-in**. Plain `docker compose up -d` still starts PostgreSQL alone, so running
  the API from an IDE with a debugger attached is unchanged. See ADR-0503.
- Both ways use port 5080, so they cannot be up at once. Stop one, or set `API_PORT` in
  `.env` to move the container.

Inside a container the API reads its configuration from the environment rather than from
`dotnet user-secrets`, which lives in your own profile on the host. `.env` carries the two
optional values — `JWT_KEY` and `AI_API_KEY` — and the stack starts without either. Without
`JWT_KEY` the API mints a random signing key per start, so tokens stop working when it
restarts; without `AI_API_KEY` the assist buttons report themselves unavailable, which is the
designed behaviour rather than a fault.

```bash
docker compose --profile full logs -f api    # follow it
docker compose --profile full down           # stop it, keeping the data
```

</details>

### 3. The frontend

```bash
cd frontend
npm install
npm start
```

<http://localhost:4200>.

### 4. Signing in

Open `/sign-in` and use a seeded account with the development password below, or create your
own on `/sign-up`. The temporary token-pasting screen and `tools/dev-token.ps1` are both gone
now that the real login exists (ADR-0014, superseded by ADR-0100).

Screens that exist today:

| Route | Who | What |
| --- | --- | --- |
| `/events/{eventId}/feedback` | Participant | leave a rating and a comment |
| `/organizer/events/{eventId}/feedback` | Organizer | average, distribution, comments, and the summary assist |
| `/organizer/description-assistant` | Organizer | the description assist, on a stand-in for the event form |

---

## Seeded accounts

Created on first run, in development only. They all share the password `Passw0rd!`.

| Email | Role |
| --- | --- |
| `admin@eventticket.local` | Admin |
| `organizer@eventticket.local` | Organizer |
| `staff@eventticket.local` | Staff |
| `participant1@eventticket.local` | Participant |
| `participant2@eventticket.local` | Participant |

Also seeded: four categories and two venues. No events and no tickets - those are created
through the API, so a demo shows the real flow rather than rows somebody inserted.

---

## Everyday commands

```bash
dotnet build                                   # whole solution
dotnet test                                    # the test suite
dotnet run --project src/EventTicket.API       # the API

docker compose up -d                           # start PostgreSQL
docker compose down                            # stop it, keeping the data
docker compose down -v                         # stop it and delete the data

docker compose --profile full up -d --build    # PostgreSQL and the API together
docker compose --profile full logs -f api      # follow the API's log
```

Reaching the database directly, without a local `psql` install:

```bash
docker compose exec postgres psql -U eventticket -d eventticket -c "\dt"
```

Migrations:

```bash
dotnet ef migrations add <Name> \
  --project src/EventTicket.Infrastructure \
  --startup-project src/EventTicket.API \
  --output-dir Persistence/Migrations
```

The `dotnet-ef` tool is pinned in `.config/dotnet-tools.json`; run `dotnet tool restore`
once after cloning.

---

## Secrets

Nothing secret is tracked. The database password lives in `.env` (git-ignored, generated by
the setup script and read only by Docker Compose). The connection string and the provider
key live in `dotnet user-secrets`, outside the repository directory entirely.

`appsettings.json` carries only the harmless settings: the endpoint, the model name, the
timeouts. If you need to add a secret, add it to user-secrets and document the key here -
never in a tracked file.

---

## Where to read next

| Document | What it settles |
| --- | --- |
| `docs/ARCHITECTURE.md` | Layer responsibilities and the dependency rule |
| `docs/API_CONTRACTS.md` | Every endpoint, its shape and its status codes |
| `docs/DATA_MODEL.md` | Entities, relationships, indexes and constraints |
| `docs/SIGNALR_CONTRACTS.md` | Hub methods, event names and payloads |
| `docs/BUSINESS_RULES.md` | The rules, and where each one is enforced |
| `docs/DECISIONS.md` | Architecture decision records |
| `docs/TEAM_SYNC.md` | Branching, pull requests, ownership, conflict avoidance |
| `docs/TESTING.md` | What is tested where, and what is deliberately not |
| `docs/DEMO_REHEARSAL.md` | The failure scenarios the demo has to cover, and how to run them |
| `ROADMAP.md` | The four-week plan and the task board |
