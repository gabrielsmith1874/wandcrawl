# Shared by the hook scripts. Hooks get the tool call as JSON on stdin; jq is not assumed.
# Bash built-ins only where a hook runs on every edit: starting a process is slow on Windows.

# The repo root, forward slashes: the project dir Claude Code gives the hooks, else git's answer.
repo_root() {
  if [ -n "${CLAUDE_PROJECT_DIR:-}" ]; then
    printf '%s' "${CLAUDE_PROJECT_DIR//\\//}"
  else
    git rev-parse --show-toplevel
  fi
}

# The first string value of key $1 in the JSON $2, with JSON-escaped backslashes turned into '/'.
json_string() {
  local re="\"$1\"[[:space:]]*:[[:space:]]*\"([^\"]*)\""
  [[ $2 =~ $re ]] || return 0
  local value=${BASH_REMATCH[1]}
  printf '%s' "${value//'\\'//}"
}

# A path with forward slashes and a drive letter as /x/, case kept otherwise.
normalize_path() {
  local path=${1//\\//}
  if [[ $path =~ ^([A-Za-z]):/ ]]; then
    local drive=${BASH_REMATCH[1]}
    path="/${drive,,}${path:2}"
  fi
  printf '%s' "$path"
}

# The path relative to the repo root, or empty when it lies outside the repo. The prefix is
# compared ignoring case, as Windows paths may differ in case from what git reports.
repo_relative() {
  local path root
  path=$(normalize_path "$1")
  root=$(normalize_path "$(repo_root)")
  case "${path,,}" in
    "${root,,}"/*) printf '%s' "${path:$((${#root} + 1))}" ;;
    /*) ;;
    *) printf '%s' "${path#./}" ;;
  esac
}
