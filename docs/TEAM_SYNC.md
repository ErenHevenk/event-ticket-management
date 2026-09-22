# Team process

Five people, one repository, one product. This file is the agreement about how we avoid
standing on each other.

## Ownership

Each person owns their feature from the Angular screen down to the PostgreSQL table.

| # | Owner | Owns | Extra technical focus |
| --- | --- | --- | --- |
| 1 | Intern 1 | Authentication, users, authorization | JWT, refresh tokens, guards |
| 2 | Intern 2 | Events, venues, categories | CQRS, validation, date conflicts |
| 3 | Intern 3 | Tickets and capacity | QR generation, transactions, concurrency |
| 4 | Intern 4 | Check-in and the live dashboard | SignalR, QR validation, live metrics |
| 5 | Intern 5 | Feedback, rating and the assist integration | Provider client, HttpClient, timeouts and error handling |

**Do not rebuild somebody else's module.** When your feature has to touch their code, make
the smallest change that works and say so in the pull request.

### What is shared, and already in place

The founding commit sets up the ground everyone builds on. It is shared, not owned - the
person who owns a feature is free to change the parts of it that belong to their feature:

- The solution, the four projects and the dependency direction.
- The domain entities and enums for every module, and the EF Core configuration, indexes and
  constraints behind them. The data model is a joint responsibility.
- `Domain/Rules` - `EventRules` and `TicketRules` are starting points for their owners.
- The MediatR pipeline, the validation behavior, the global exception handler.
- Token **validation** and `ICurrentUser`. Issuing tokens is Intern 1.
- The SignalR hub and notifier plumbing. The dashboard feature on top is Intern 4.
- Docker Compose, the setup scripts, the seeder, Swagger.

## Branches

Cut every branch from an up-to-date `develop`:

```bash
git switch develop
git pull
git switch -c feature/i5-feedback-form
```

| Prefix | For |
| --- | --- |
| `feature/i<n>-<slug>` | a feature |
| `fix/i<n>-<slug>` | a bug fix |
| `chore/i<n>-<slug>` | tooling, docs, dependencies |

`<n>` is your intern number. It makes the branch list readable at a glance and it makes it
obvious who to ask about a stale branch.

Never commit to `main` or `develop` directly. One logical change per branch. No unrelated
reformatting inside a feature branch - it turns a reviewable diff into a wall of noise.

## Pull requests

Every change reaches `develop` through a pull request with at least one review.

### Who reviews whom

**As of 2026-09-22, only Intern 3 and Intern 4 are still active on the project.** The table
below is the standing agreement for all five; while it's just the two of us, we review each
other regardless of what the table below says, per ADR-0018.

| PR author | Reviewer |
| --- | --- |
| Intern 1 | Intern 2 |
| Intern 2 | Intern 4 |
| Intern 4 | Intern 1 |
| Intern 3 | Intern 5 |
| Intern 5 | Intern 3 |

Interns 1, 2 and 4 form a ring; interns 3 and 5 review each other.

If your reviewer is blocked or away, say so in the pull request and ask anyone else - a
waiting branch goes stale and starts conflicting.

### Merging

**The reviewer merges, not the author.** Approving and merging are the same act: the person
who checked the work is the person who lands it.

Three rules, and they are not preferences. The project lead has made them explicit after four
breaches in one day, one of which cost the whole team an afternoon:

1. **You do not merge your own pull request.** Not a docs change, not a one-line fix, not
   because it is urgent. The only exception is the lead asking you to, in writing.
2. **You do not merge over a standing `CHANGES_REQUESTED`.** The reviewer withdraws it by
   reviewing again. Nobody else clears it, including the author.
3. **You review the person the table above assigns you.** If they are away, say so *in the
   pull request* and ask somebody else there, so the handover is on the record rather than in
   somebody's memory.

**There is no safety net behind these.** This repository is private on a free plan, so branch
protection is unavailable - the API answers `403: Upgrade to GitHub Pro or make this
repository public`. GitHub will not require a review, will not block a self-merge, and will
not stop a merge while changes are requested. On a repository with protection these rules are
belt and braces. Here they are the only mechanism there is, which is exactly why breaking one
is not a small thing.

**Before you ask for the merge, merge `develop` into your branch and let CI run again.** We
cannot turn on "require branches to be up to date", so this is by hand. It is not ceremony:
`develop` went red for everyone when two branches that were each green, and which conflicted
on no line at all, were both merged. One made a field required; the other added a use of that
field in a file the first had never seen. `git` reports nothing, both checks are green, and
the break appears only once they are on the same branch. If CI cannot run, see the next
section.

### When CI cannot run

This repository is private, so every Actions job is billed against the owner's monthly
allowance, and once it is spent GitHub refuses to start jobs at all. You will know: every job
fails in about three seconds, and the run's annotations (`gh run view <run-id>`) say *"The job
was not started because recent account payments have failed or your spending limit needs to be
increased."* That is not your code - but until the allowance resets, nothing checks a pull
request unless we do, and nothing stops a red one being merged (see above).

So the jobs in `.github/workflows/ci.yml` run on the machine of whoever is about to act:

- **The author**, before asking for the review, and again after merging `develop` in.
- **The reviewer**, on the tip they are about to approve. A worktree keeps it off your own
  branch: `git worktree add --detach ../review origin/<their-branch>`.
- **Whoever merges**, on `develop` straight after the merge. CI used to run on every push to
  `develop`; with it off nobody else will, and two green branches can still make a red
  `develop` - the paragraph above.

The same commands CI runs, from the repository root (the attribution lines need `sh` - Git
Bash on Windows):

```bash
# Backend
dotnet restore EventTicket.sln
dotnet build EventTicket.sln --no-restore --configuration Release
dotnet test EventTicket.sln --no-build --configuration Release

# Frontend - when the branch touches frontend/. Run `npm ci` first if package-lock.json
# changed since you last installed.
cd frontend && npx ng test --watch=false && npx ng build && cd ..

# Attribution - the commits this branch added, then the pull request body
sh tools/check-attribution.sh --self-test
git log --format=%B "$(git merge-base origin/develop HEAD)..HEAD" | sh tools/check-attribution.sh "this branch's commits"
gh pr view <number> --json body --jq .body | sh tools/check-attribution.sh "the pull request body"

# API image - when the branch touches the Dockerfile, a .csproj or Directory.*.props
docker build --file Dockerfile --tag eventticket-api:ci .
```

**Put what you ran in the review or the pull request, with the line it printed** - the summary
line of `dotnet test` and of `ng test`, `Application bundle generation complete`, the two
attribution lines. "Tests pass" is something nobody else can check; the line it printed is not.
If you skipped the frontend or the image because the branch does not touch them, say that too.

### Before you open one

- `dotnet build` is clean, warnings included.
- `dotnet test` is green.
- If your branch touches `frontend/`: `npm test` is green and `npm run build` is clean.
  The two are separate questions - a production build fails on things the test run never
  compiles, and the tests fail on things the build is perfectly happy with.
- You ran the thing. Not "the code looks right" - the actual endpoint against the actual
  database, or the actual screen in the browser. For a screen, that means opening it and
  looking at it: a route can resolve, mount its component and draw nothing at all, and
  neither the build nor the browser console will mention it.
- The contract document that describes your change is updated **in the same commit** as the
  change. `docs/API_CONTRACTS.md` for an endpoint, `docs/DATA_MODEL.md` for a table,
  `docs/SIGNALR_CONTRACTS.md` for an event.
- No secrets, no connection strings, no machine-specific paths.
- The database is back where you found it: **whatever `DatabaseSeeder` puts there**, and 0
  events, tickets and feedbacks. Clean up whatever you inserted while probing. This said
  "4 categories" until #116 shipped ten and nobody noticed the line - the seeder is the
  answer, not a number here, for the same reason ADR-0021 gives about the suite sizes.
  This used to say "5 users" as well. It cannot any more - now that `/sign-up` works, a
  colleague trying the app leaves an account behind, and that is not something to clean up.
  What the check is for is what *you* left behind.

## Avoiding conflicts

Files everyone eventually edits are the ones that hurt. Keep your edits to them small and
append at the end rather than reorganising:

| File | How to touch it |
| --- | --- |
| `frontend/src/app/app.routes.ts` | add your route on its own line, and point it at a component of your own - see below |
| `docs/DECISIONS.md` | use your own ADR number block, see below |
| `Directory.Packages.props` | add a package to the group it belongs to |
| `docs/API_CONTRACTS.md` | your endpoints live under your own heading |

### Claim a bonus before you build it

The worst conflict is not two edits to one file. It is two people building the same thing.

The bonus list in `ROADMAP.md` is deliberately unassigned, and that has exactly one failure
mode: two of us take the same one on the same morning and find out when the second pull
request appears. It has already happened once - two complete Compose implementations, seven
minutes apart, one of them closed unmerged.

So before starting a bonus, claim it where the others will see it:

1. Say in the team channel which one you are taking.
2. Mark its row in the `ROADMAP.md` bonus table **in progress - `<your username>`** on a
   small branch of its own, and get that merged before you start building. It is one line,
   and it costs far less than a duplicated afternoon.

Unassigned still means anyone may take any of them, and claiming needs nobody's permission -
it is not a reservation queue. The point is only that the second person finds out before they
start rather than after they finish.

If a bonus is already marked in progress and you want it anyway, say so in the channel rather
than starting in parallel. Two people who have agreed to work on one thing together is fine;
two people who have not is the case this rule exists for.

### A route needs a component of its own

`provideRouter` runs with `withComponentInputBinding()`, which sets **every** input the route
has no matching parameter for to `undefined`. It does not leave the declared default in
place. Point a route straight at a component that has defaulted inputs and those defaults are
wiped: `input(true, { transform: booleanAttribute })` arrives as `false`, and a defaulted
string arrives empty.

Nothing reports this. The route resolves, the component mounts, the build is clean and the
console is silent - the screen is just wrong.

So give each route a component that declares only what the route actually supplies, and pass
anything else to the reusable component explicitly:

```ts
@Component({
  imports: [ParticipantFeedbackForm],
  template: `<app-participant-feedback-form [eventId]="eventId()" [canSubmit]="true" />`,
})
export class ParticipantFeedbackPage {
  readonly eventId = input.required<string>();   // the route really does supply this
}
```

A component that is only ever used as a child is unaffected - a parent template passes its
inputs, not the router. This bites the routed component only.

Then write a spec that navigates to the route and asserts on what it actually drew. Checking
that the component mounted is not the same claim and will not catch this.

### ADR numbers

A shared counter guarantees two people pick the same number on the same afternoon. So each
of us has a block:

| Range | Whose |
| --- | --- |
| 0001-0099 | shared and founding decisions |
| 0100-0199 | Intern 1 |
| 0200-0299 | Intern 2 |
| 0300-0399 | Intern 3 |
| 0400-0499 | Intern 4 |
| 0500-0599 | Intern 5 |

Before claiming a number, check `docs/DECISIONS.md` **and every open branch** - a number
taken on a branch that has not merged yet is still taken.

## Migrations

The one thing that genuinely breaks when two people do it at once.

- Say in the team channel that you are adding a migration before you add it.
- Cut from an up-to-date `develop`, add the migration, open the pull request, get it merged
  reasonably quickly. A migration branch that sits for three days will conflict.
- Never edit a migration that is already on `develop`. Add a new one.
- If two migrations collide, the later one is deleted, `develop` is pulled, and it is
  regenerated. Merging migration files by hand does not end well.

## Language

Everything inside the repository is English: code, identifiers, DTOs, routes, tables,
columns, comments, tests, file names, branch names, commit messages, pull request titles and
bodies, and these documents.

## Theme colours

Colours come from the tokens in `frontend/src/styles.scss` (`--colour-text`,
`--colour-surface`, `--colour-border`, and the rest), never from a hex literal in a component
stylesheet. A raw hex value keeps its light-theme colour when the page switches to dark, which
reads as a real bug (unreadable text, a badge that vanishes into its own background) rather
than a style nit. This is the same mistake fixed twice now - the star rating (#27) and the
header's role badge - so it is a rule, not just those two fixes: if the colour you need does
not have a token yet, add one to `styles.scss` for both themes rather than reaching for a hex
value locally.

## Commits

Conventional Commits, in the imperative:

```
feat: add feedback submission endpoint
fix: reject a review from a cancelled ticket
chore: pin the EF Core tool version
docs: describe the assist failure reasons
test: cover the provider timeout path
```

Small and focused. A commit that needs the word "and" in its subject is probably two.

### Attribution and trailers

A commit records **what changed and why**. It does not record what was used to write it.

- No `Co-Authored-By:` trailer unless a named colleague on this team genuinely co-wrote the
  change. That is what the trailer is for, and it stays available for exactly that.
- No generator, tool or editor footer anywhere: commit messages, pull request titles and
  bodies, code comments, and these documents.

Several of our setups offer to append a footer of their own. Turn it off, or strip it before
you commit — amending it out before the pull request is opened is much easier than after.
See ADR-0015 for the reasoning.
