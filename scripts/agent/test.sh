#!/usr/bin/env bash
# Run the offline test suites (no SQL Server/MongoDB needed).
#   scripts/agent/test.sh            -> importer tests
#   scripts/agent/test.sh India      -> tests whose fully qualified name contains "India"
#   scripts/agent/test.sh --all      -> every test (most need a database)
set -euo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/common.sh"
dotnet build "$TEST_PROJECT" "${DOTNET_ARGS[@]}" -v quiet -clp:ErrorsOnly >/dev/null || "$ROOT/scripts/agent/build.sh"

FILTER="FullyQualifiedName~ImportTests"
if [ "${1:-}" = "--all" ]; then
  FILTER=""
elif [ -n "${1:-}" ]; then
  FILTER="FullyQualifiedName~$1"
fi

ARGS=(test "$TEST_PROJECT" --no-build "${DOTNET_ARGS[@]}" --logger "console;verbosity=minimal")
[ -n "$FILTER" ] && ARGS+=(--filter "$FILTER")
dotnet "${ARGS[@]}"
