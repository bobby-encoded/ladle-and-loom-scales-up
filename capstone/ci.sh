#!/usr/bin/env bash
# The capstone's pipeline, as a script you can run on your own machine.
#
# A hosted pipeline (GitHub Actions, Azure Pipelines) is this same list of steps, run on someone
# else's computer every time you push. Keeping the steps in a script means the pipeline file stays
# three lines long, and "it passed in CI but not on my laptop" has nowhere to hide.
#
# The order is the lesson: fast checks first, slow ones last, and stop at the first failure.
#   1. unit tests          seconds, no services running
#   2. build the images    proves each service can be packaged by itself
#   3. start everything    the real database, the real broker, the real network
#   4. run the day         the same script a person runs, compared with the expected output
#
# Run it:  ./ci.sh        (needs Docker, uv, the .NET 11 SDK, and the Aspire CLI)
set -euo pipefail
cd "$(dirname "$0")"
export PATH="$PATH:$HOME/.dotnet/tools"
WORK=$(mktemp -d)

step() { printf '\n== %s\n' "$1"; }

same_as_expected() {
  # A failed diff prints the lines that changed, which is usually all you need to find the cause.
  diff "$1" "$2" && echo "   output matches $1"
}

cleanup() {
  # Always tear down, even when a step failed. A pipeline that leaves containers running makes the
  # next run fail for reasons that have nothing to do with the code.
  (cd 3-microservices/csharp && aspire stop --non-interactive --nologo >/dev/null 2>&1 || true)
  (cd 3-microservices/python && docker compose down -v >/dev/null 2>&1 || true)
}
trap cleanup EXIT

step "Start the database"
docker compose up -d --wait db

step "Build 1: simple (Python, then C#)"
(cd 1-simple && uv run -q shop.py > "$WORK/1.py" && dotnet run Shop.cs > "$WORK/1.cs")
same_as_expected expected/build-1.txt "$WORK/1.py"
same_as_expected expected/build-1.txt "$WORK/1.cs"

step "Build 2: modular monolith, Python: tests, then the day"
(cd 2-modular-monolith/python && uv run -q pytest -q && uv run -q python -m shop > "$WORK/2.py")
same_as_expected expected/build-2.txt "$WORK/2.py"

step "Build 2: modular monolith, C#: tests, then the day"
(cd 2-modular-monolith/csharp && dotnet test --nologo -v quiet && dotnet run --project Shop.Host > "$WORK/2.cs")
same_as_expected expected/build-2.txt "$WORK/2.cs"

step "Build 3, Python: each service's tests, alone"
# Each service is tested by itself, against its own database, with no other service running.
# If a service can't be tested alone, it isn't really a separate service.
for service in stock-service payments-service storefront; do
  (cd "3-microservices/python/$service" && uv run -q pytest -q)
done

step "Build 3, Python: build the images, start them, run the day"
(cd 3-microservices/python && docker compose build -q && docker compose up -d --wait)
python3 3-microservices/day.py > "$WORK/3.py"
same_as_expected expected/build-3.txt "$WORK/3.py"
(cd 3-microservices/python && docker compose stop storefront stock payments broker)

step "Build 3, C#: tests"
(cd 3-microservices/csharp && dotnet test --project Shop.Tests --nologo -v quiet)

step "Build 3, C#: start everything with Aspire, run the day"
(cd 3-microservices/csharp && aspire run --detach --non-interactive --nologo >/dev/null)
for attempt in $(seq 1 60); do
  # Wait for the services to say they're ready. Sleeping for a fixed time is the usual cause of a
  # pipeline that fails one run in ten.
  ready=0
  for port in 55450 55451 55452; do
    curl -fs -o /dev/null "http://localhost:$port/health" && ready=$((ready + 1)) || true
  done
  [ "$ready" = 3 ] && break
  sleep 2
done
[ "$ready" = 3 ] || { echo "services did not become ready"; exit 1; }
(cd 3-microservices/csharp && dotnet run --project Shop.Day > "$WORK/3.cs")
same_as_expected expected/build-3.txt "$WORK/3.cs"

step "All checks passed"
