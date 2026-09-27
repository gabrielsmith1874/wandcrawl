#!/usr/bin/env bash
# PreToolUse on file edits: refuse writes to baked, built or approved output (ADR 0001).
# Exit 2 blocks the tool call and shows stderr to the agent.
set -u
. "$(dirname "$0")/lib.sh"

IFS= read -r -d '' input || true
file=$(json_string file_path "$input")
[ -n "$file" ] || file=$(json_string notebook_path "$input")
[ -n "$file" ] || exit 0

rel=$(repo_relative "$file")
[ -n "$rel" ] || exit 0

if [[ ${rel,,} =~ ^tests/snapshots/golden/ ]]; then
  echo "Blocked: $rel is a Golden Snapshot. Approve an intended change with WANDCRAWL_APPROVE=1 dotnet test, never by hand." >&2
  exit 2
fi

if [[ ${rel,,} =~ (^|/)(artifacts|bin|obj|testresults|out|baked)/ ]]; then
  echo "Blocked: $rel is baked or build output (gitignored, ADR 0001). Change the Art Script, Sound Script or source and rebuild or rebake." >&2
  exit 2
fi

exit 0
