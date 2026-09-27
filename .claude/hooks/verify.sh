#!/usr/bin/env bash
# Stop: the full Release build and test run CI does. While red, the agent is not allowed to stop.
# A green run is remembered by a fingerprint of HEAD and the working tree, so an unchanged tree is not re-run.
set -u
. "$(dirname "$0")/lib.sh"
IFS= read -r -d '' _ || true

root=$(repo_root)
cd "$root" || exit 0
stamp="$root/artifacts/verify/green"

fingerprint() {
  {
    git rev-parse HEAD
    git diff HEAD
    git ls-files -o --exclude-standard -z | xargs -0 -r git hash-object --
  } | git hash-object --stdin
}

current=$(fingerprint)
if [ -f "$stamp" ] && [ "$(cat "$stamp")" = "$current" ]; then
  exit 0
fi

# Prints the Stop decision that sends the agent back with the reason, as one JSON object.
block() {
  local reason
  reason=$(printf '%s' "$1" | tr '\t\r' '  ' | sed -e 's/\\/\\\\/g' -e 's/"/\\"/g' | awk '{printf "%s\\n", $0}')
  printf '{"decision":"block","reason":"%s"}\n' "$reason"
  exit 0
}

if ! output=$(dotnet build --configuration Release --nologo -v q -clp:ErrorsOnly 2>&1); then
  block "dotnet build failed. Fix it before finishing:
$(printf '%s\n' "$output" | grep -E 'error' | sort -u | head -n 40)"
fi

if ! output=$(dotnet test --no-build --configuration Release 2>&1); then
  block "dotnet test failed. Fix the code (never weaken a test) before finishing:
$(printf '%s\n' "$output" | grep -E 'failed|error|Assert|Expected|Actual' | head -n 60)"
fi

mkdir -p "$(dirname "$stamp")"
printf '%s' "$current" > "$stamp"
exit 0
