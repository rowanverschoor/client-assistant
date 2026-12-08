#!/usr/bin/env bash
# Starts the API and the front end together. Press Ctrl+C to stop both.
set -euo pipefail
cd "$(dirname "$0")"

[ -d frontend/node_modules ] || (cd frontend && npm ci)

# On exit, stop everything this script started.
trap 'trap - INT TERM EXIT; kill 0' INT TERM EXIT

(cd backend/ClientAssistant.Api && exec dotnet run) &
(cd frontend && exec npx ng serve) &

# If either one stops, stop the other too.
wait -n
