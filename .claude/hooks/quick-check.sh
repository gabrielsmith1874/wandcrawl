#!/usr/bin/env bash
# PostToolUse on file edits: build the project that owns an edited C# or MSBuild file.
# Exit 2 shows the errors to the agent; the full build and tests run on Stop. Release, as Stop
# builds, so its build is incremental.
set -u
. "$(dirname "$0")/lib.sh"

IFS= read -r -d '' input || true
file=$(json_string file_path "$input")
[ -n "$file" ] || exit 0
rel=$(repo_relative "$file")
[ -n "$rel" ] || exit 0

case "$rel" in
  *.cs|*.csproj) ;;
  *) exit 0 ;;
esac

root=$(repo_root)
dir=$(dirname "$rel")
project=""
while [ "$dir" != "." ] && [ "$dir" != "/" ]; do
  project=$(find "$root/$dir" -maxdepth 1 -name '*.csproj' 2>/dev/null | head -n 1)
  [ -n "$project" ] && break
  dir=$(dirname "$dir")
done
[ -n "$project" ] || exit 0

if ! output=$(dotnet build "$project" --configuration Release --nologo -v q -clp:ErrorsOnly 2>&1); then
  echo "Build of $(basename "$project") failed after editing $rel:" >&2
  printf '%s\n' "$output" | grep -E 'error|Error' | sort -u | head -n 30 >&2
  exit 2
fi

exit 0
