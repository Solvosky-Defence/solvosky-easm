#!/bin/sh
# Starts the Worker (scans) in the background and the API in the foreground (Dockerfile.render).
# The container lives as long as the API; if the Worker stops, it is started again after a short pause.
# Each process gets its own memory ceiling, so a large scan fails on its own (and is retried later)
# instead of taking the whole container – and the website – down.
set -eu

API_HEAP="${API_HEAP_LIMIT:-0xA000000}"        # 160 MB managed heap for the API
WORKER_HEAP="${WORKER_HEAP_LIMIT:-0xC800000}"  # 200 MB managed heap for the Worker

(
  cd /app/worker
  while true; do
    DOTNET_GCHeapHardLimit="$WORKER_HEAP" dotnet SolvoSky.Easm.Worker.dll || true
    echo "render-start: Worker stopped – restarting in 15 seconds" >&2
    sleep 15
  done
) &

cd /app/api
DOTNET_GCHeapHardLimit="$API_HEAP" exec dotnet SolvoSky.Easm.Api.dll
