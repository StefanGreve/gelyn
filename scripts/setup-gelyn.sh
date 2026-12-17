#!/usr/bin/env bash
#
# Installs the Gelyn release binary for the runner's platform and adds it to the PATH. action.yml runs it as the
# setup action, and it reads only the variables a runner sets, so it also runs outside an action.
#
# The version comes from the version input, or else from the action ref: a release tag names it directly, and any
# other ref, such as a commit SHA, has to name a commit that carries exactly one release tag. Release tags are
# annotated, so git ls-remote lists the tagged commit on the tag's ^{} line. Nothing here calls the REST API, so
# the script needs no token.

set -euo pipefail

readonly SEMVER='[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?'

VERSION=""

die() { printf '::error::%s\n' "$1"; exit 1; }

resolve_version() {
    if [[ -n "${INPUT_VERSION:-}" ]]; then
        VERSION="${INPUT_VERSION#v}"
        [[ "$VERSION" =~ ^${SEMVER}$ ]] || die "The version input '${INPUT_VERSION}' is not a Gelyn version, such as 0.1.0."
        return
    fi

    [[ -n "${ACTION_REF:-}" ]] || die "The action ref names no release, as with uses: ./. Set the version input."

    if [[ "$ACTION_REF" =~ ^v(${SEMVER})$ ]]; then
        VERSION="${BASH_REMATCH[1]}"
        return
    fi

    local remote="https://github.com/${ACTION_REPOSITORY}.git"
    local refs commit tags
    refs="$(git ls-remote "$remote")" || die "git ls-remote failed for ${remote}."

    if [[ "$ACTION_REF" =~ ^[0-9a-f]{40}$ ]]; then
        commit="$ACTION_REF"
    else
        # A tag's ^{} line names the commit of an annotated tag, which the tag's own line does not.
        commit="$(awk -v ref="$ACTION_REF" '
            $2 == "refs/tags/" ref "^{}" { peeled = $1 }
            $2 == "refs/tags/" ref { tag = $1 }
            $2 == "refs/heads/" ref { head = $1 }
            END { print peeled ? peeled : tag ? tag : head }' <<< "$refs")"
        [[ -n "$commit" ]] || die "The action ref '${ACTION_REF}' names no branch or tag of ${ACTION_REPOSITORY}."
    fi

    tags="$(awk -v commit="$commit" '$1 == commit && $2 ~ /^refs\/tags\/v.*\^\{\}$/ {
        sub(/^refs\/tags\/v/, "", $2); sub(/\^\{\}$/, "", $2); print $2 }' <<< "$refs" |
        grep -E "^${SEMVER}$" || true)"

    case "$(grep -c . <<< "$tags" || true)" in
        0) die "The action ref '${ACTION_REF}' names a commit without a release tag. Use a release tag, such as v0.1.0, or set the version input." ;;
        1) VERSION="$tags" ;;
        *) die "The action ref '${ACTION_REF}' names a commit with several release tags: ${tags//$'\n'/, }. Set the version input." ;;
    esac
}

resolve_rid() {
    case "${RUNNER_OS}/${RUNNER_ARCH}" in
        Linux/X64) RID="linux-x64" ;;
        Linux/ARM64) RID="linux-arm64" ;;
        macOS/X64) RID="osx-x64" ;;
        macOS/ARM64) RID="osx-arm64" ;;
        Windows/X64) RID="win-x64" ;;
        Windows/ARM64) RID="win-arm64" ;;
        *) die "Gelyn has no release binary for ${RUNNER_OS} on ${RUNNER_ARCH}. It supports Linux, macOS and Windows, each on X64 and ARM64." ;;
    esac
}

sha256() {
    if command -v sha256sum > /dev/null; then
        sha256sum "$1" | cut -d ' ' -f 1
    else
        shasum -a 256 "$1" | cut -d ' ' -f 1
    fi
}

resolve_version
resolve_rid

TEMP_DIR="$RUNNER_TEMP"
BINARY="gelyn"
ARCHIVE="gelyn-${VERSION}-${RID}.tar.gz"

if [[ "$RUNNER_OS" == "Windows" ]]; then
    TEMP_DIR="$(cygpath -u "$RUNNER_TEMP")"
    BINARY="gelyn.exe"
    ARCHIVE="gelyn-${VERSION}-${RID}.zip"
fi

readonly RELEASE_URL="https://github.com/${ACTION_REPOSITORY}/releases/download/v${VERSION}"
readonly INSTALL_DIR="${TEMP_DIR}/gelyn-${VERSION}"
readonly DOWNLOAD_DIR="${TEMP_DIR}/gelyn-${VERSION}-download"

mkdir -p "$INSTALL_DIR" "$DOWNLOAD_DIR"

echo "Downloading ${ARCHIVE} from ${RELEASE_URL}."

for FILE in "$ARCHIVE" SHA256SUMS; do
    curl -fsSL --retry 3 -o "${DOWNLOAD_DIR}/${FILE}" "${RELEASE_URL}/${FILE}" \
        || die "Failed to download ${FILE} of Gelyn ${VERSION}. Check that the release v${VERSION} exists."
done

EXPECTED="$(awk -v name="$ARCHIVE" '{ sub(/\r$/, "") } $2 == name { print $1 }' "${DOWNLOAD_DIR}/SHA256SUMS")"
ACTUAL="$(sha256 "${DOWNLOAD_DIR}/${ARCHIVE}")"

[[ -n "$EXPECTED" ]] || die "SHA256SUMS of Gelyn ${VERSION} lists no ${ARCHIVE}."
[[ "$ACTUAL" == "$EXPECTED" ]] || die "${ARCHIVE} has the SHA-256 hash ${ACTUAL}, SHA256SUMS lists ${EXPECTED}."

# Git Bash's tar is GNU tar, which reads no zip, while the bsdtar Windows ships does.
if [[ "$RUNNER_OS" == "Windows" ]]; then
    "$(cygpath -u "$SYSTEMROOT")/System32/tar.exe" -xf "${DOWNLOAD_DIR}/${ARCHIVE}" -C "$INSTALL_DIR"
else
    tar -xzf "${DOWNLOAD_DIR}/${ARCHIVE}" -C "$INSTALL_DIR"
fi

INSTALLED="$("${INSTALL_DIR}/${BINARY}" --version)" || die "${BINARY} of Gelyn ${VERSION} failed to start on ${RID}."
INSTALLED="${INSTALLED%$'\r'}"
[[ "$INSTALLED" == "$VERSION" ]] || die "${ARCHIVE} holds Gelyn ${INSTALLED}, not ${VERSION}."

if [[ "$RUNNER_OS" == "Windows" ]]; then
    cygpath -w "$INSTALL_DIR" >> "$GITHUB_PATH"
else
    echo "$INSTALL_DIR" >> "$GITHUB_PATH"
fi

echo "version=${VERSION}" >> "$GITHUB_OUTPUT"
echo "Installed Gelyn ${VERSION} for ${RID}."
