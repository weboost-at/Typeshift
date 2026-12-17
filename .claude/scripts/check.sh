#!/usr/bin/env bash
# The checks of AGENTS.md "Build and test", one line per step, the full output in artifacts/check/check.log.
#   check.sh quick   the build and the suite once, while a slice is in progress
#   check.sh full    what a slice passes before it hands back: the build, the suite three times and under da-DK, the
#                    pack and its consumer, the docs scenarios, the Native AOT and trimmed publishes, slopwatch,
#                    docs:check, the demos built and run offline, the performance tool built and its check
# Stops at the first failing step and exits non-zero. Run one at a time: it builds and tests the whole solution.
# artifacts/check/summary.txt keeps the commit, the mode and the step lines, so a claim of green can be checked.
set -uo pipefail

mode=${1:-full}
root=$(git rev-parse --show-toplevel)
cd "$root"
mkdir -p artifacts/check
log=artifacts/check/check.log
summary=artifacts/check/summary.txt
: > "$log"
echo "$(git rev-parse --short HEAD) $mode, $(git status --short | wc -l) uncommitted" > "$summary"

# Prints a line and keeps it in the summary
say() {
  echo "$1" | tee -a "$summary"
}

step() {
  local name=$1 start=$SECONDS
  shift
  echo "== $name" >> "$log"
  if timeout 30m "$@" >> "$log" 2>&1; then
    say "PASS $name ($((SECONDS - start))s)"
  else
    say "FAIL $name ($((SECONDS - start))s); search $log"
    grep -E 'error|Failed|failed:' "$log" | tail -15
    exit 1
  fi
}

# The test runner's summary of the last run
counts() {
  say "$(grep -E 'total:|failed:' "$log" | tail -2 | tr -s ' ' | tr '\n' ' ')"
}

step "tool restore" dotnet tool restore
step "build -warnaserror" dotnet build Typeshift.slnx -c Release -warnaserror

if [ "$mode" = quick ]; then
  step "tests" dotnet test --solution Typeshift.slnx -c Release --no-build
  counts
  dotnet build-server shutdown > /dev/null 2>&1
  say "QUICK GREEN"
  exit 0
fi

for run in 1 2 3; do
  step "tests, run $run" dotnet test --solution Typeshift.slnx -c Release --no-build
  counts
done

step "tests, da-DK" dotnet test --solution Typeshift.slnx -c Release --no-build -- -culture da-DK
counts

# CI packs only on main and pull requests, so the branch's pack is validated against the baseline here. A stale
# package in the local feed would win the consumer's version float.
rm -rf artifacts/packages artifacts/consumer-packages
step "pack, validated against the baseline" dotnet pack src/Typeshift -c Release --no-build -o artifacts/packages
step "package consumer" dotnet run --project samples/Typeshift.Samples.PackageConsumer -c Release
step "docs scenarios" dotnet run --project samples/Typeshift.Samples.Docs -c Release --no-build
step "AOT publish" dotnet publish samples/Typeshift.Samples.Console -c Release -r linux-x64 -o artifacts/sample \
  -warnaserror
step "AOT run" ./artifacts/sample/Typeshift.Samples.Console
step "trimmed publish" dotnet publish samples/Typeshift.Samples.Console -c Release -r linux-x64 \
  -p:TrimmedOnly=true -o artifacts/sample-trimmed -warnaserror
step "trimmed run" ./artifacts/sample-trimmed/Typeshift.Samples.Console
step "slopwatch" dotnet slopwatch analyze --fail-on warning
step "docs check" npm run docs:check
step "demos build" dotnet build demos/Typeshift.Demos.slnx -c Release -warnaserror
step "demo multi-provider" dotnet run --project demos/Typeshift.Demos.MultiProvider -c Release --no-build
step "demo coder" dotnet run --project demos/Typeshift.Demos.Coder -c Release --no-build -- --yes --trace
step "demo support" dotnet run --project demos/Typeshift.Demos.Support -c Release --no-build -- --trace
if [ -d tools/Typeshift.Tools.Performance ]; then
  step "performance tool build" dotnet build tools/Typeshift.Tools.Performance -c Release -warnaserror
  step "performance tool check" dotnet run --project tools/Typeshift.Tools.Performance -c Release --no-build -- check
  step "performance tool smoke --offline" dotnet run --project tools/Typeshift.Tools.Performance -c Release --no-build -- smoke --offline
  step "performance tool measure --quick" dotnet run --project tools/Typeshift.Tools.Performance -c Release --no-build -- measure --quick
fi
dotnet build-server shutdown > /dev/null 2>&1
say "FULL GREEN"
