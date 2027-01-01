#!/usr/bin/env bash
#
# Prepares a newly created dev container. devcontainer.json runs it once, as its postCreateCommand.

set -euo pipefail

workspace="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$workspace"

# The bin and obj folders are volumes, which Docker creates owned by root.
sudo chown vscode:vscode src/*/bin src/*/obj
git config --global --add safe.directory "$workspace"
make setup
