#!/usr/bin/env bash
#
# Removes the HTML comments from every HTML file below a directory, such as the output directory of a build. A
# comment that fills its line goes with the line. Markdig escapes the `<!--` of code, so only raw HTML is affected.

set -euo pipefail

usage() {
    cat <<EOF
Usage: $(basename "$0") <directory>

  <directory>  Directory whose HTML files to rewrite in place.
  -h, --help   Show this message.
EOF
}

case "${1:-}" in
    -h|--help) usage; exit 0 ;;
    "") usage >&2; exit 2 ;;
esac

[[ -d "$1" ]] || { printf "The directory '%s' does not exist.\n" "$1" >&2; exit 1; }

# The atomic group keeps a failed line match from extending a comment to a later `-->`. `<!-->` and `<!--->`
# close a comment early, as the HTML standard parses them.
find "$1" -type f -name '*.html' -exec perl -0777 -pi -e '
    my $comment = qr/<!--(?>-?>|(?:(?!-->).)*-->)/s;
    s/^[ \t]*$comment[ \t]*\r?\n//gm;
    s/$comment//g;
' {} +
