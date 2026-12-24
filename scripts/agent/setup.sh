#!/usr/bin/env bash
# One-time environment setup for agents and Linux developers.
#  - ensures a .NET 10 SDK is on PATH (installs Ubuntu's dotnet-sdk-10.0 package if missing and we are root)
#  - on source-built SDKs (Ubuntu/Fedora packages) whose ASP.NET reference pack lacks IIS types, downloads
#    Microsoft's official Microsoft.AspNetCore.App.Ref from NuGet into .agent/packs (see AGENTS.md)
# Safe to run repeatedly; it exits quickly when everything is in place.
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
PACKS="$ROOT/.agent/packs"

if ! command -v dotnet >/dev/null 2>&1; then
  if [ "$(id -u)" = "0" ] && command -v apt-get >/dev/null 2>&1; then
    echo "[setup] installing dotnet-sdk-10.0 from the OS package feed" >&2
    apt-get update -qq >/dev/null 2>&1 || true
    DEBIAN_FRONTEND=noninteractive apt-get install -y -qq dotnet-sdk-10.0 >/dev/null
  else
    echo "[setup] .NET 10 SDK not found. Install it from https://dotnet.microsoft.com/download" >&2
    exit 1
  fi
fi

DOTNET_ROOT_DIR="$(dirname "$(readlink -f "$(command -v dotnet)")")"
ASP_REF_DIR="$(ls -d "$DOTNET_ROOT_DIR"/packs/Microsoft.AspNetCore.App.Ref/10.* 2>/dev/null | sort -V | tail -1 || true)"
if [ -z "$ASP_REF_DIR" ]; then
  echo "[setup] no ASP.NET Core 10 reference pack found under $DOTNET_ROOT_DIR/packs" >&2
  exit 1
fi
ASP_VERSION="$(basename "$ASP_REF_DIR")"

# Microsoft builds document IISServerOptions in the IIS ref assembly docs; source-built ones do not.
if grep -q IISServerOptions "$ASP_REF_DIR/ref/net10.0/Microsoft.AspNetCore.Server.IIS.xml" 2>/dev/null; then
  rm -rf "$PACKS"   # the SDK's own packs are complete; no override needed
  echo "[setup] .NET $(dotnet --version) ready" >&2
  exit 0
fi

if [ ! -f "$PACKS/Microsoft.AspNetCore.App.Ref/$ASP_VERSION/ref/net10.0/Microsoft.AspNetCore.Server.IIS.dll" ]; then
  echo "[setup] source-built SDK detected: fetching Microsoft.AspNetCore.App.Ref $ASP_VERSION from NuGet" >&2
  rm -rf "$PACKS" && mkdir -p "$PACKS/Microsoft.AspNetCore.App.Ref/$ASP_VERSION"
  TMP="$(mktemp -d)"
  curl -fsSL -o "$TMP/ref.nupkg" \
    "https://api.nuget.org/v3-flatcontainer/microsoft.aspnetcore.app.ref/$ASP_VERSION/microsoft.aspnetcore.app.ref.$ASP_VERSION.nupkg"
  (cd "$PACKS/Microsoft.AspNetCore.App.Ref/$ASP_VERSION" && unzip -q "$TMP/ref.nupkg")
  rm -rf "$TMP"
  # every other pack comes from the installed SDK
  for d in "$DOTNET_ROOT_DIR"/packs/*; do
    n="$(basename "$d")"
    [ -e "$PACKS/$n" ] || ln -s "$d" "$PACKS/$n"
  done
fi
echo "[setup] .NET $(dotnet --version) ready (using reference packs in .agent/packs)" >&2
