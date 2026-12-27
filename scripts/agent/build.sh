#!/usr/bin/env bash
# Build the test project and everything it references (API, Core, Model, Import, Web API).
# Prints only warnings-summary and errors to keep agent context small.
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
dotnet build "$TEST_PROJECT" "${DOTNET_ARGS[@]}" -v quiet -clp:"ErrorsOnly;Summary" "$@"
