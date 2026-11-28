#!/usr/bin/env bash
#
# Compares an uncommitted change with the commit it is based on, in one session of BenchmarkDotNet runs on this
# machine: the commit, the change, and the commit again. The two runs of the commit show how far a figure moves on
# its own, so a change counts only outside their spread. docs/dev.md describes the workflow.
#
# git stash sets the change aside for the runs of the commit, untracked files included, and the script restores it
# with its staged state afterwards, also when a run fails or the script is stopped. A restore that fails leaves the
# stash entry in place.

set -euo pipefail

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"

readonly REPORTS_DIR="${REPO_ROOT}/artifacts/benchmarks"
readonly RUNS=(base-1 change base-2)
readonly STASH_MESSAGE="compare-benchmarks: the change under comparison"

PATTERN=""
JOB=""
STASHED=""

usage() {
    cat <<EOF
Usage: $(basename "$0") <pattern> [job]

  <pattern>    Glob over the benchmark names, as make bench takes it, such as '*FrontMatter*'.
  [job]        BenchmarkDotNet job: dry, short, medium or long. Without one, the default job runs.
  -h, --help   Show this message.

Runs the matching benchmarks without the uncommitted change, with it, and without it again, and prints the minimum
time and the allocation per operation of every case. The reports go to artifacts/benchmarks/base-1, change and
base-2, replacing those of an earlier comparison.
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
    rm -rf "${REPORTS_DIR:?}/${run}"
    make bench "pattern=${PATTERN}" "job=${JOB}" "out=${run}"
    compgen -G "${REPORTS_DIR}/${run}/results/*-report-full.json" >/dev/null || die "the ${run} run wrote no report."
}

list_cases() {
    jq -r --arg run "$1" '
        .Benchmarks[]
        | [$run, "\(.Type).\(.Method)(\(.Parameters))", .Statistics.Min, .Memory.BytesAllocatedPerOperation]
        | @tsv
    ' "${REPORTS_DIR}/$1"/results/*-report-full.json
}

# jq on Windows ends its lines with CRLF, so every line loses its carriage return before awk splits it.
print_comparison() {
    local run
    for run in "${RUNS[@]}"; do
        list_cases "$run"
    done | awk '
        BEGIN { FS = "\t" }
        { sub(/\r$/, "") }
        !($2 in seen) {
            seen[$2] = 1
            cases[++count] = $2
            if (length($2) > width) width = length($2)
        }
        { minimum[$1, $2] = $3; allocated[$1, $2] = $4 }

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
            if (value == "") return "-"
            return unit == "time" ? format_time(value + 0) : format_bytes(value + 0)
        }

        function format_ratio(difference, reference, format) {
            if (reference == 0) return difference == 0 ? sprintf(format, 0) : "-"
            return sprintf(format, difference / reference * 100)
        }

        function print_table(title, values, unit,    format, i, name, first, change, second, low, high, mean, verdict) {
            format = "%-" width "s  %12s  %12s  %12s  %7s  %10s  %s\n"
            printf format, title, "base-1", "change", "base-2", "spread", "difference", "verdict"
            for (i = 1; i <= count; i++) {
                name = cases[i]
                first = values["base-1", name]
                change = values["change", name]
                second = values["base-2", name]
                if (first == "" || change == "" || second == "") {
                    printf format, name, format_value(first, unit), format_value(change, unit),
                        format_value(second, unit), "-", "-", "missing"
                    continue
                }
                first += 0
                change += 0
                second += 0
                low = first < second ? first : second
                high = first < second ? second : first
                mean = (first + second) / 2
                verdict = "within"
                if (change < low) verdict = "below"
                if (change > high) verdict = "above"
                printf format, name, format_value(first, unit), format_value(change, unit),
                    format_value(second, unit), format_ratio(high - low, low, "%.1f %%"),
                    format_ratio(change - mean, mean, "%+.1f %%"), verdict
            }
        }

        END {
            print_table("Minimum", minimum, "time")
            print ""
            print_table("Allocated", allocated, "bytes")
            print ""
            print "spread: how far the two runs without the change lie apart"
            print "difference: the change against the mean of those two runs"
            print "verdict: where the change lies against the spread; only below or above counts"
        }
    '
}

main() {
    case "${1:-}" in
        -h|--help) usage; exit 0 ;;
        "") usage >&2; die "a pattern is required." ;;
    esac
    [[ $# -le 2 ]] || { usage >&2; die "expected at most two arguments."; }

    PATTERN="$1"
    JOB="${2:-}"

    command -v jq >/dev/null || die "jq is not installed."
    cd "$REPO_ROOT"
    [[ -n "$(git status --porcelain)" ]] || die "there is no uncommitted change to compare."

    trap restore_change EXIT
    trap 'exit 130' INT
    trap 'exit 143' TERM

    stash_change
    run_benchmarks base-1
    restore_change
    run_benchmarks change
    stash_change
    run_benchmarks base-2
    restore_change

    info "The reports are in artifacts/benchmarks/base-1, change and base-2."
    print_comparison
}

# The body is one function, so bash has read all of it before git stash takes this file away while it is untracked.
main "$@"
