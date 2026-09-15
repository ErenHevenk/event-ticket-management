#!/bin/sh
# Fails when text carries tooling attribution that ADR-0015 says does not belong in this
# repository's history: a Co-Authored-By trailer naming a tool, or a generator footer.
#
# ADR-0015 keeps a real Co-Authored-By naming a colleague - pairing is a thing we do and the
# trailer is how it is recorded. So this cannot ban the trailer; it has to tell a person from a
# tool. Everything below is narrower than "mentions an AI" for that reason, and the self-test
# holds the line: the cases it would be easy to get wrong are fixtures, not comments.
#
# Usage:
#   check-attribution.sh <label>     scans stdin, names <label> in any failure
#   check-attribution.sh --self-test checks the patterns against known good and bad samples
#
# POSIX sh on purpose - the runner's /bin/sh is dash, and the fixtures below avoid printf hex
# escapes for the same reason a previous checker of ours had to learn it.

set -eu

# A Co-Authored-By line whose author is a tool: named as one, or at a vendor's address, or a
# bot account. Anchored to the start of the line so prose that merely says the words - an ADR
# quoting the rule, a commit message explaining it - is not a trailer and does not match.
TRAILER='^[[:space:]]*co-authored-by:.*([[:space:]<]|^)(claude|chatgpt|gpt-[0-9]|copilot|cursor|codex|devin|aider|windsurf|tabnine)|^[[:space:]]*co-authored-by:.*(@(anthropic|openai|codeium)\.com|\[bot\])'

# A generator footer, matched by its shape rather than by the English words. "Generated with
# [provinces.mjs](tools/provinces.mjs)" is a sentence somebody here could honestly write about
# tools/provinces.mjs, and a check that fails it is one people learn to work around - so the
# link has to name a vendor, in its text or its target. "Made with" is the same shape as
# "Generated with" - Cursor's PR footer is `Made with [Cursor](https://cursor.com)`, and a
# pattern that only looks for "generated" lets that through (the gap on #236 and #241).
FOOTER='(generated|made) with[[:space:]]*\[[^]]*(claude|copilot|chatgpt|cursor|codex)[^]]*\]|(generated|made) with[[:space:]]*\[[^]]*\][[:space:]]*\([^)]*(anthropic\.com|claude\.(ai|com)|openai\.com|chatgpt\.com|cursor\.(com|sh)|github\.com/features/copilot)'

# Fenced blocks are quoting, not attributing. Without this the check could not be discussed in
# a pull request body that shows what it catches - including the one that introduces it - and a
# rule that cannot be quoted is one that gets explained badly instead.
strip_fences() {
    awk '/^[[:space:]]*```/ { fence = !fence; next } !fence { print }'
}

scan() {
    label="$1"
    text=$(strip_fences)

    hits=$(printf '%s\n' "$text" | grep -inE "$TRAILER" || true)
    hits="$hits$(printf '%s\n' "$text" | grep -inE "$FOOTER" || true)"

    if [ -n "$(printf '%s' "$hits" | tr -d '[:space:]')" ]; then
        echo "Tooling attribution found in $label:"
        echo ""
        printf '%s\n' "$hits" | sed '/^$/d;s/^/    /'
        echo ""
        echo "ADR-0015: commits and pull requests here carry no tooling attribution."
        echo "A Co-Authored-By naming a colleague is fine and is not what this matched."
        echo "Fix the message or the body and push again; see docs/DECISIONS.md."
        return 1
    fi

    echo "No tooling attribution in $label."
    return 0
}

self_test() {
    failures=0

    check() {
        want="$1"
        name="$2"
        sample="$3"

        if printf '%s\n' "$sample" | strip_fences | grep -qiE "$TRAILER|$FOOTER"; then
            got=flag
        else
            got=pass
        fi

        if [ "$got" = "$want" ]; then
            echo "  ok    $name"
        else
            echo "  FAIL  $name (wanted $want, got $got)"
            failures=$((failures + 1))
        fi
    }

    echo "must be flagged:"
    check flag "a tool as co-author" \
        'Co-Authored-By: Claude <noreply@anthropic.com>'
    check flag "lower-case spelling of the trailer" \
        'Co-authored-by: Claude Opus 5 <noreply@anthropic.com>'
    check flag "a vendor address with an unfamiliar name" \
        'Co-Authored-By: Some Assistant <noreply@openai.com>'
    check flag "a bot account" \
        'Co-authored-by: github-actions[bot] <41898282+github-actions[bot]@users.noreply.github.com>'
    check flag "the generator footer" \
        'Generated with [Claude Code](https://claude.com/claude-code)'
    check flag "the footer with a robot in front of it" \
        'Robot: Generated with [Claude Code](https://claude.com/claude-code)'
    check flag "a footer whose link text is innocent but whose target is not" \
        'Generated with [this tool](https://claude.ai/code)'
    check flag "Cursor's Made with footer, the gap on #236 and #241" \
        'Made with [Cursor](https://cursor.com)'
    check flag "Made with, innocent link text, vendor target" \
        'Made with [this editor](https://cursor.com)'

    echo "must pass:"
    check pass "a colleague as co-author, which ADR-0015 keeps" \
        'Co-Authored-By: Emir Karaca <emir@example.com>'
    check pass "a colleague whose mail is at a normal host" \
        'Co-Authored-By: Burak <burak@users.noreply.github.com>'
    check pass "our own generator, named the way we would name it" \
        'Generated with [provinces.mjs](tools/provinces.mjs) from the ministry list.'
    check pass "the same thing said without a link" \
        'The C# province list is generated with tools/provinces.mjs.'
    check pass "made with, also without a vendor link" \
        'The C# province list is made with tools/provinces.mjs.'
    check pass "prose about the rule rather than a trailer" \
        'ADR-0015 forbids a Co-Authored-By naming a tool; this commit has none.'
    check pass "a fenced example, which is a quotation" \
        '```
Co-Authored-By: Claude <noreply@anthropic.com>
```'

    echo ""
    if [ "$failures" -eq 0 ]; then
        echo "Self-test passed."
        return 0
    fi

    echo "Self-test failed: $failures case(s)."
    return 1
}

if [ "${1:-}" = "--self-test" ]; then
    self_test
else
    scan "${1:?usage: check-attribution.sh <label>   (text on stdin), or --self-test}"
fi
