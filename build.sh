#!/usr/bin/env bash
# Builds the net35 plugin and runs the tests on macOS/Linux (no installer, no signing).
#   ./build.sh            Debug build + tests
#   ./build.sh 1.0.1      Release build with that version + tests
set -euo pipefail
cd "$(dirname "$0")"

version="${1:-}"
configuration=Debug
args=()
if [[ -n "$version" ]]; then
  configuration=Release
  args+=("-p:Version=$version")
fi

dotnet test tests/Sors.Apskaita5.Tests/Sors.Apskaita5.Tests.csproj -c "$configuration"
dotnet build src/A5Plugin/A5Plugin.csproj -c "$configuration" ${args[@]+"${args[@]}"}

mkdir -p artifacts
cp "src/A5Plugin/bin/$configuration/net35/A5Plugin.dll" artifacts/A5Plugin.dll
echo "Plugin: artifacts/A5Plugin.dll"
