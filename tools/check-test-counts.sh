#!/usr/bin/env sh
#
# Compares the test counts written in docs/TESTING.md against what the suites actually ran.
#
# Why this exists: that one line goes stale on almost every pull request and conflicts on
# nearly every merge (#73). Nobody is at fault - the number is a fact about the repository
# written down by hand, and two people adding tests the same afternoon both make it wrong.
#
# It **warns**, it does not fail. A stale number is worth a nudge; failing the build over it
# would create more friction than the number ever caused, and would block a pull request for
# something a reviewer can fix in one commit.
#
# Written in POSIX sh and awk rather than Node so it runs in the backend job too, which sets
# up only the .NET SDK. There is no Python on the maintainer's machine either (see the notes
# in docs/TESTING.md).
#
# Usage:
#   tools/check-test-counts.sh --backend backend.log
#   tools/check-test-counts.sh --frontend frontend.log
#   tools/check-test-counts.sh --backend b.log --frontend f.log --doc docs/TESTING.md
#   tools/check-test-counts.sh --self-test        # proves the parsing, touches nothing

set -eu

DOC="docs/TESTING.md"
BACKEND_LOG=""
FRONTEND_LOG=""
SELF_TEST=0

while [ $# -gt 0 ]; do
  case "$1" in
    --doc) DOC="$2"; shift 2 ;;
    --backend) BACKEND_LOG="$2"; shift 2 ;;
    --frontend) FRONTEND_LOG="$2"; shift 2 ;;
    --self-test) SELF_TEST=1; shift ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
done

# --- parsing ---------------------------------------------------------------------------
#
# Both parsers are deliberately loose about wording and strict about shape, because the
# wording is not ours: `dotnet test` prints in the machine's display language (the summary
# reads "Başarılı! - Başarısız: 0, Başarılı: 589, ..." on a Turkish machine and
# "Passed! - Failed: 0, Passed: 589, ..." on the runners), and vitest wraps its numbers in
# ANSI colour codes.

# The .NET summary line carries four counts in a fixed order - failed, passed, skipped,
# total - whatever they are called. Taking the fourth number is the one reading that
# survives the language changing under it.
backend_count() {
  awk '
    /-.*:[ \t]*[0-9]+,.*:[ \t]*[0-9]+,.*:[ \t]*[0-9]+,.*:[ \t]*[0-9]+/ {
      n = 0
      line = $0
      while (match(line, /[0-9]+/)) {
        n++
        value = substr(line, RSTART, RLENGTH)
        if (n == 4) { found = value }
        line = substr(line, RSTART + RLENGTH)
      }
      if (found != "") { answer = found; found = "" }
    }
    END { if (answer != "") print answer }
  ' "$1"
}

# vitest prints "Tests  412 passed (412)", coloured. Strip the escapes, then read it.
frontend_count() {
  sed 's/\x1b\[[0-9;]*m//g' "$1" | awk '
    /Tests[ \t]+[0-9]+ passed/ {
      line = $0
      sub(/^.*Tests[ \t]+/, "", line)
      match(line, /[0-9]+/)
      answer = substr(line, RSTART, RLENGTH)
    }
    END { if (answer != "") print answer }
  '
}

# "589 backend tests and 412 in the browser."
doc_counts() {
  awk '
    /[0-9]+ backend tests and [0-9]+ in the browser/ {
      line = $0
      match(line, /[0-9]+/); backend = substr(line, RSTART, RLENGTH)
      rest = substr(line, RSTART + RLENGTH)
      match(rest, /[0-9]+/); browser = substr(rest, RSTART, RLENGTH)
      print backend " " browser
      exit
    }
  ' "$1"
}

# --- self test -------------------------------------------------------------------------
#
# Fixtures rather than a live run: the point is that the parsers survive the shapes they
# actually meet, including the Turkish one nobody on the runners will ever see.
if [ "$SELF_TEST" -eq 1 ]; then
  tmp=$(mktemp -d)
  trap 'rm -rf "$tmp"' EXIT
  failures=0

  expect() {
    if [ "$2" = "$3" ]; then
      echo "  ok    $1"
    else
      echo "  FAIL  $1: expected '$3', got '$2'"
      failures=$((failures + 1))
    fi
  }

  printf 'Passed!  - Failed:     0, Passed:   589, Skipped:     0, Total:   589, Duration: 1 s - EventTicket.Tests.dll (net10.0)\n' > "$tmp/en.log"
  expect "backend, English" "$(backend_count "$tmp/en.log")" "589"

  # Octal rather than \xNN. `sh` on the runners is dash, whose printf has no hex escapes and
  # writes them through as literal text - and that text contains digits, so the parser counted
  # them and read 1 instead of 589. It passed in Git Bash, where sh is bash, and failed on CI.
  printf 'Ba\305\237ar\304\261l\304\261!  - Ba\305\237ar\304\261s\304\261z:     0, Ba\305\237ar\304\261l\304\261:   589, Atlanan:     0, Toplam:   589, S\303\274re: 1 s - EventTicket.Tests.dll (net10.0)\n' > "$tmp/tr.log"
  expect "backend, Turkish" "$(backend_count "$tmp/tr.log")" "589"

  printf 'Failed!  - Failed:     2, Passed:   587, Skipped:     0, Total:   589, Duration: 1 s\n' > "$tmp/fail.log"
  expect "backend, some failing" "$(backend_count "$tmp/fail.log")" "589"

  printf 'nothing that looks like a summary\n' > "$tmp/none.log"
  expect "backend, no summary" "$(backend_count "$tmp/none.log")" ""

  printf ' Test Files  46 passed (46)\n      Tests  412 passed (412)\n' > "$tmp/vitest.log"
  expect "frontend, plain" "$(frontend_count "$tmp/vitest.log")" "412"

  printf ' \033[2m Test Files \033[22m \033[1m\033[32m46 passed\033[39m\033[22m\n \033[2m      Tests \033[22m \033[1m\033[32m412 passed\033[39m\033[22m\033[90m (412)\033[39m\n' > "$tmp/vitest-colour.log"
  expect "frontend, coloured" "$(frontend_count "$tmp/vitest-colour.log")" "412"

  printf '# Testing\n\n589 backend tests and 412 in the browser. xUnit and NSubstitute on one side\n' > "$tmp/doc.md"
  expect "the documented pair" "$(doc_counts "$tmp/doc.md")" "589 412"

  printf '# Testing\n\nno numbers here\n' > "$tmp/doc-none.md"
  expect "a document without the line" "$(doc_counts "$tmp/doc-none.md")" ""

  if [ "$failures" -eq 0 ]; then
    echo "self-test passed"
    exit 0
  fi

  echo "self-test failed: $failures"
  exit 1
fi

# --- the check itself --------------------------------------------------------------------

if [ ! -f "$DOC" ]; then
  echo "no $DOC to check against - skipping"
  exit 0
fi

documented=$(doc_counts "$DOC")

if [ -z "$documented" ]; then
  # Not an error: this is exactly what the second option in #73 looks like once taken.
  echo "$DOC no longer states a test count - nothing to check"
  exit 0
fi

documented_backend=${documented% *}
documented_browser=${documented#* }

note() {
  echo "::warning file=$DOC::$1"

  if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
    printf '%s\n' "$1" >> "$GITHUB_STEP_SUMMARY"
  fi
}

checked=0

if [ -n "$BACKEND_LOG" ] && [ -f "$BACKEND_LOG" ]; then
  actual=$(backend_count "$BACKEND_LOG")

  if [ -z "$actual" ]; then
    echo "could not read a backend count from $BACKEND_LOG - skipping"
  elif [ "$actual" != "$documented_backend" ]; then
    note "$DOC says **$documented_backend** backend tests; this run had **$actual**."
    checked=1
  else
    echo "backend: $actual, as documented"
    checked=1
  fi
fi

if [ -n "$FRONTEND_LOG" ] && [ -f "$FRONTEND_LOG" ]; then
  actual=$(frontend_count "$FRONTEND_LOG")

  if [ -z "$actual" ]; then
    echo "could not read a browser count from $FRONTEND_LOG - skipping"
  elif [ "$actual" != "$documented_browser" ]; then
    note "$DOC says **$documented_browser** browser tests; this run had **$actual**."
    checked=1
  else
    echo "browser: $actual, as documented"
    checked=1
  fi
fi

if [ "$checked" -eq 0 ]; then
  echo "nothing to compare - pass --backend and/or --frontend a log file"
fi

# Always. A number being out of date is worth saying out loud and is not worth blocking on.
exit 0
