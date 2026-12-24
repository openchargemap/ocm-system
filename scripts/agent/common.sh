# Shared by build.sh and test.sh: runs setup.sh, then sets ROOT, DOTNET_ARGS and TEST_PROJECT.
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
"$ROOT/scripts/agent/setup.sh"
DOTNET_ARGS=(-nologo)
if [ -d "$ROOT/.agent/packs" ]; then
  DOTNET_ARGS+=("-p:NetCoreTargetingPackRoot=$ROOT/.agent/packs")
fi
TEST_PROJECT="$ROOT/Tests/OCM.API.Tests/OCM.API.Tests.csproj"
