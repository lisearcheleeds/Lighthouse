#!/usr/bin/env bash
# Runs the tests of Client in batch mode and lists the ones that failed. See README.md in this folder.
#
# usage: run-tests.sh [EditMode|PlayMode]...     (default: both, one after the other)
#   UNITY    Unity executable (default: the Unity Hub installation of the version that Client uses)
#   OUT_DIR  folder for the results and logs (default: a new temporary folder)
#   FILTER   only tests whose full name contains this regular expression
set -u

TOOL_DIR="$(cd "$(dirname "$0")" && pwd)"
CLIENT_DIR="$(cd "$TOOL_DIR/../../Client" && pwd)"

if [ $# -eq 0 ]; then set -- EditMode PlayMode; fi
for platform in "$@"; do
  case "$platform" in EditMode|PlayMode) ;; *) echo "Unknown platform: $platform (known: EditMode PlayMode)"; exit 2 ;; esac
done

UNITY="${UNITY:-$("$TOOL_DIR/../find-unity.sh")}"
if [ -z "$UNITY" ]; then echo "Unity was not found. Set UNITY to the path of the executable."; exit 2; fi

OUT_DIR="${OUT_DIR:-$(mktemp -d)}"
mkdir -p "$OUT_DIR"

attribute() {
  sed -n "s/.*<test-run [^>]* $2=\"\([^\"]*\)\".*/\1/p" "$1" | head -1
}

run_platform() {
  local platform="$1" result="$OUT_DIR/$1.xml" log="$OUT_DIR/$1.log" filter=()
  if [ -n "${FILTER:-}" ]; then filter=(-testFilter "$FILTER"); fi
  rm -f "$result"

  # Not with -nographics: some tests look at what a camera has rendered, or open an editor window.
  "$UNITY" -batchmode -projectPath "$CLIENT_DIR" -runTests -testPlatform "$platform" ${filter[@]+"${filter[@]}"} -testResults "$result" -logFile "$log"
  local code=$?

  if [ ! -f "$result" ]; then
    echo "FAILED $platform: no results, exit code $code, log: $log"
    grep -hE 'error CS[0-9]+|Aborting batchmode|another Unity instance' "$log" 2> /dev/null | sort -u | head -20
    return 1
  fi

  local passed total
  passed="$(attribute "$result" passed)"
  total="$(attribute "$result" total)"
  if [ $code -eq 0 ] && [ "$total" = 0 ] && [ -n "${FILTER:-}" ]; then
    echo "NONE   $platform: no test matches FILTER"
    return
  fi

  is_tested=1
  if [ $code -eq 0 ] && [ "$total" != 0 ]; then
    echo "PASSED $platform: $passed of $total"
    return
  fi

  echo "FAILED $platform: $passed of $total passed, exit code $code, results: $result, log: $log"
  grep -o '<test-case [^>]*result="Failed"[^>]*>' "$result" | sed -e 's/.* fullname="\([^"]*\)".*/  \1/' -e 's/&quot;/"/g' -e "s/&apos;/'/g" -e 's/&lt;/</g' -e 's/&gt;/>/g' -e 's/&amp;/\&/g'
  return 1
}

failures=0
is_tested=0
for platform in "$@"; do
  run_platform "$platform" || failures=1
done
if [ $failures -eq 0 ] && [ $is_tested -eq 0 ]; then echo "FAILED: no test matches FILTER"; exit 1; fi
exit $failures
