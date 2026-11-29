#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

# Mirrors .github/workflows/build.yml (minus the coverage ratchet, which needs pwsh).
# Tests/Printman.Tests references Windows-only types (IGdiDocumentRenderer), so it
# only builds and runs on Windows. On macOS/Linux we build the shipping projects
# and run the cross-platform desktop UI tests.
export EnableWindowsTargeting=true
IS_WINDOWS=false
case "$(uname -s)" in MINGW*|MSYS*|CYGWIN*) IS_WINDOWS=true ;; esac

if [ "$IS_WINDOWS" = true ]; then
  echo "[verify] dotnet restore + build (solution)"
  dotnet restore Printman.slnx
  dotnet build Printman.slnx --no-restore --configuration Release
  echo "[verify] unit tests"
  dotnet test --project tests/Printman.Tests/Printman.Tests.csproj --no-build --configuration Release
else
  echo "[verify] non-Windows host: building shipping projects, skipping Printman.Tests (Windows-only)"
  dotnet build src/Printman/Printman.csproj --configuration Release
  dotnet build src/Printman/Printman.csproj --configuration Release -r linux-x64 --no-self-contained
  dotnet build tests/Printman.Desktop.Tests/Printman.Desktop.Tests.csproj --configuration Release
fi
echo "[verify] desktop UI tests"
dotnet test --project tests/Printman.Desktop.Tests/Printman.Desktop.Tests.csproj --configuration Release
echo "[verify] All checks passed."
