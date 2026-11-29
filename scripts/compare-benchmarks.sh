#!/usr/bin/env bash
#
# Compares an uncommitted change with the commit it is based on, in one session of BenchmarkDotNet runs on this
# machine. The runs alternate between the commit and the change and start and end with the commit, so that every run
# of the change lies between two runs of the commit. Such a run of the change and its two neighbors form a round.
# docs/dev.md describes the workflow and the verdict.
#
# git stash sets the change aside for the runs of the commit, untracked files included, and the script restores it
# with its staged state afterwards, also when a run fails or the script is stopped. A restore that fails leaves the
# stash entry in place.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"

readonly SESSION_DIR="${REPO_ROOT}/artifacts/benchmarks/compare"
readonly VERDICT_ROUNDS=5
readonly STASH_MESSAGE="compare-benchmarks: the change under comparison"

PATTERN=""
JOB=""
ROUNDS=1
STASHED=""

usage() {
    cat <<EOF
Usage: $(basename "$0") <pattern> [job] [rounds]

  <pattern>    Glob over the benchmark names, as make bench takes it, such as '*FrontMatter*'.
  [job]        Job, as make bench takes it: dry, short, medium, long, verylong, default or tuned. Defaults to tuned.
  [rounds]     Runs of the change, each between two runs of the commit. Defaults to 1.
  -h, --help   Show this message.

Prints the minimum time and the allocation per operation of every case. A case gets a verdict when the change lies
below or above both runs of the commit around it in every round. An allocation that repeats exactly decides in one
round, a time from ${VERDICT_ROUNDS} rounds on, after a first run of the commit that is discarded. The reports go to
artifacts/benchmarks/compare, replacing those of an earlier comparison.
EOF
}

info() { printf '==> %s\n' "$1"; }
die() { printf 'error: %s\n' "$1" >&2; exit 1; }

stash_change() {
    local previous
    previous="$(git rev-parse --quiet --verify refs/stash || true)"
    git stash push --include-untracked --quiet --message "$STASH_MESSAGE"
    STASHED="$(git rev-parse --quiet --verify refs/stash || true)"
    if [[ -z "$STASHED" || "$STASHED" == "$previous" ]]; then
        STASHED=""
        die "git stash set nothing aside."
    fi
}

# Pops the entry only while it is still the latest one, so that no other entry is ever popped in its place.
restore_change() {
    [[ -n "$STASHED" ]] || return 0
    local stashed="$STASHED"
    STASHED=""
    if [[ "$(git rev-parse --quiet --verify refs/stash || true)" != "$stashed" ]] ||
        ! git stash pop --index --quiet >/dev/null; then
        die "the change is still in the stash as '${STASH_MESSAGE}'. Restore it with git stash pop --index <entry>."
    fi
}

run_benchmarks() {
    local run="$1"
    local state="with the change"
    [[ -z "$STASHED" ]] || state="without the change"

    info "${run}: $(git rev-parse --short HEAD) ${state}"
    make bench "pattern=${PATTERN}" "job=${JOB}" "out=compare/${run}"
    compgen -G "${SESSION_DIR}/${run}/results/*-report-full.json" >/dev/null || die "the ${run} run wrote no report."
}

list_cases() {
    local run="$1"
    jq -r --arg side "${run%-*}" --arg round "${run##*-}" '
        .Benchmarks[]
        | [$side, $round, "\(.Type).\(.Method)(\(.Parameters))", .Statistics.Min, .Memory.BytesAllocatedPerOperation]
        | @tsv
    ' "${SESSION_DIR}/${run}"/results/*-report-full.json
}

# jq on Windows ends its lines with CRLF, so every line loses its carriage return before awk splits it.
print_comparison() {
    local round
    {
        for (( round = 1; round <= ROUNDS + 1; round++ )); do
            list_cases "base-${round}"
        done
        for (( round = 1; round <= ROUNDS; round++ )); do
            list_cases "change-${round}"
        done
    } | awk -v rounds="$ROUNDS" -v verdict_rounds="$VERDICT_ROUNDS" '
        BEGIN { FS = "\t"; rounds += 0; verdict_rounds += 0 }
        { sub(/\r$/, "") }
        !($3 in seen) {
            seen[$3] = 1
            cases[++count] = $3
            if (length($3) > width) width = length($3)
        }
        { minimum[$1, $2, $3] = $4; allocated[$1, $2, $3] = $5 }

        function median(list, n,    i, j, value, sorted) {
            for (i = 1; i <= n; i++) {
                value = list[i]
                for (j = i - 1; j >= 1 && sorted[j] > value; j--) sorted[j + 1] = sorted[j]
                sorted[j + 1] = value
            }
            return n % 2 ? sorted[(n + 1) / 2] : (sorted[n / 2] + sorted[n / 2 + 1]) / 2
        }

        function format_time(nanoseconds) {
            if (nanoseconds < 1e3) return sprintf("%.2f ns", nanoseconds)
            if (nanoseconds < 1e6) return sprintf("%.2f us", nanoseconds / 1e3)
            if (nanoseconds < 1e9) return sprintf("%.2f ms", nanoseconds / 1e6)
            return sprintf("%.2f s", nanoseconds / 1e9)
        }

        function format_bytes(bytes,    digits, grouped) {
            digits = sprintf("%.0f", bytes)
            grouped = ""
            while (length(digits) > 3) {
                grouped = "," substr(digits, length(digits) - 2) grouped
                digits = substr(digits, 1, length(digits) - 3)
            }
            return digits grouped " B"
        }

        function format_value(value, unit) {
            return unit == "time" ? format_time(value) : format_bytes(value)
        }

        function print_table(title, values, unit,    format, c, name, i, complete, bases, changes, differences,
                             undefined, low, high, mean, lowest, highest, below, above, spread, difference, verdict) {
            format = "%-" width "s  %12s  %12s  %7s  %10s  %5s  %5s  %s\n"
            printf format, title, "commit", "change", "spread", "difference", "below", "above", "verdict"
            for (c = 1; c <= count; c++) {
                name = cases[c]
                complete = 1
                for (i = 1; i <= rounds + 1; i++) {
                    if (values["base", i, name] == "") complete = 0
                    bases[i] = values["base", i, name] + 0
                }
                for (i = 1; i <= rounds; i++) {
                    if (values["change", i, name] == "") complete = 0
                    changes[i] = values["change", i, name] + 0
                }
                if (!complete) {
                    printf format, name, "-", "-", "-", "-", "-", "-", "missing"
                    continue
                }

                below = 0
                above = 0
                undefined = 0
                for (i = 1; i <= rounds; i++) {
                    low = bases[i] < bases[i + 1] ? bases[i] : bases[i + 1]
                    high = bases[i] < bases[i + 1] ? bases[i + 1] : bases[i]
                    mean = (bases[i] + bases[i + 1]) / 2
                    if (changes[i] < low) below++
                    if (changes[i] > high) above++
                    if (mean == 0 && changes[i] != 0) undefined = 1
                    differences[i] = mean == 0 ? 0 : (changes[i] - mean) / mean * 100
                }

                lowest = bases[1]
                highest = bases[1]
                for (i = 2; i <= rounds + 1; i++) {
                    if (bases[i] < lowest) lowest = bases[i]
                    if (bases[i] > highest) highest = bases[i]
                }
                spread = "-"
                if (lowest > 0) spread = sprintf("%.1f %%", (highest - lowest) / lowest * 100)
                if (highest == 0) spread = "0.0 %"
                difference = undefined ? "-" : sprintf("%+.1f %%", median(differences, rounds))

                verdict = "-"
                if (lowest == highest || rounds >= verdict_rounds) {
                    verdict = "none"
                    if (below == rounds) verdict = "lower"
                    if (above == rounds) verdict = "higher"
                }

                printf format, name, format_value(median(bases, rounds + 1), unit),
                    format_value(median(changes, rounds), unit), spread, difference, below, above, verdict
            }
        }

        END {
            print_table("Minimum", minimum, "time")
            print ""
            print_table("Allocated", allocated, "bytes")
            print ""
            print "commit, change: the median of the commit runs and of the change runs"
            print "spread: how far the commit runs lie apart"
            print "difference: the median of each change run against the mean of the two commit runs around it"
            print "below, above: the rounds in which the change run lies below or above both commit runs around it"
            print "verdict: lower or higher when every round agrees, otherwise none. It stays - while the commit runs"
            printf "  differ and the session has fewer than %d rounds\n", verdict_rounds
        }
    '
}

main() {
    case "${1:-}" in
        -h|--help) usage; exit 0 ;;
        "") usage >&2; die "a pattern is required." ;;
    esac
    [[ $# -le 3 ]] || { usage >&2; die "expected at most three arguments."; }

    PATTERN="$1"
    JOB="${2:-tuned}"
    ROUNDS="${3:-1}"
    [[ "$ROUNDS" =~ ^[1-9][0-9]*$ ]] || die "rounds must be a positive whole number."

    command -v jq >/dev/null || die "jq is not installed."
    cd "$REPO_ROOT"
    [[ -n "$(git status --porcelain)" ]] || die "there is no uncommitted change to compare."

    local runs=$(( 2 * ROUNDS + 1 ))
    if (( ROUNDS >= VERDICT_ROUNDS )); then
        runs=$(( runs + 1 ))
    fi
    info "${runs} runs of '${PATTERN}' in the ${JOB} job for ${ROUNDS} round(s)"

    trap restore_change EXIT
    trap 'exit 130' INT
    trap 'exit 143' TERM

    rm -rf "${SESSION_DIR:?}"
    stash_change

    # BenchmarkDotNet warms up each benchmark process, not the machine, whose first run of a session can be faster.
    if (( ROUNDS >= VERDICT_ROUNDS )); then
        run_benchmarks warm-up
    fi

    run_benchmarks base-1
    local round
    for (( round = 1; round <= ROUNDS; round++ )); do
        restore_change
        run_benchmarks "change-${round}"
        stash_change
        run_benchmarks "base-$(( round + 1 ))"
    done
    restore_change

    info "The reports are in artifacts/benchmarks/compare."
    print_comparison
}

# The body is one function, so bash has read all of it before git stash takes this file away while it is untracked.
main "$@"
