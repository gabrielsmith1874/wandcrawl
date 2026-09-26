# Shared by the hook scripts. Hooks get the tool call as JSON on stdin; jq is not assumed.

repo_root() {
  git -C "${CLAUDE_PROJECT_DIR:-.}" rev-parse --show-toplevel
}

# The first string value of a key, with JSON-escaped backslashes turned into '/'.
json_string() {
  grep -o "\"$1\"[[:space:]]*:[[:space:]]*\"[^\"]*\"" | head -n 1 \
    | sed -e "s/^\"$1\"[[:space:]]*:[[:space:]]*\"//" -e 's/"$//' -e 's#\\\\#/#g'
}

# A path with forward slashes and a drive letter as /x/, case kept otherwise.
normalize_path() {
  local path drive
  path=$(printf '%s' "$1" | sed 's#\\#/#g')
  case "$path" in
    [A-Za-z]:/*)
      drive=$(printf '%s' "${path:0:1}" | tr '[:upper:]' '[:lower:]')
      path="/$drive${path:2}"
      ;;
  esac
  printf '%s' "$path"
}

# The path relative to the repo root, or empty when it lies outside the repo. The prefix is
# compared ignoring case, as Windows paths may differ in case from what git reports.
repo_relative() {
  local path root lower_path lower_root
  path=$(normalize_path "$1")
  root=$(normalize_path "$(repo_root)")
  lower_path=$(printf '%s' "$path" | tr '[:upper:]' '[:lower:]')
  lower_root=$(printf '%s' "$root" | tr '[:upper:]' '[:lower:]')
  case "$lower_path" in
    "$lower_root"/*) printf '%s' "${path:$((${#root} + 1))}" ;;
    /*) ;;
    *) printf '%s' "${path#./}" ;;
  esac
}
