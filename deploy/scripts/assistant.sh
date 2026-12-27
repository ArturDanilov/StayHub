#!/bin/bash
# Usage:
#   scripts/assistant.sh benchmark <model>...   Download models and measure their speed
#   scripts/assistant.sh enable <model>         Turn the assistant on with this model
#   scripts/assistant.sh disable                Turn it off and stop Ollama
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."
[[ -f .env ]] || { echo "Run scripts/init-env.sh first." >&2; exit 1; }

set_env() {
  { grep -v "^$1=" .env || true; echo "$1=$2"; } > .env.new
  mv .env.new .env
}

ollama() {
  docker compose --profile assistant exec -T stayhub-ollama ollama "$@"
}

# Creates stayhub-assistant from a downloaded model. More threads than CPUs would make it
# many times slower, and the answer limit stops models that keep generating.
prepare_model() {
  [[ $1 =~ ^[A-Za-z0-9._:/-]+$ ]] || { echo "Invalid model: $1" >&2; exit 1; }
  echo "Downloading $1 (skipped if it is up to date)..."
  ollama pull "$1" >/dev/null 2>&1 || { echo "Cannot download $1" >&2; exit 1; }
  printf 'FROM %s\nPARAMETER num_thread 2\nPARAMETER num_predict 300\nPARAMETER num_ctx 8192\n' "$1" |
    ollama create stayhub-assistant -f /dev/stdin >/dev/null 2>&1 ||
    { echo "Cannot prepare $1" >&2; exit 1; }
}

start_ollama() {
  docker compose --profile assistant up -d --wait stayhub-ollama
}

benchmark_prompt() {
  echo "You are an assistant for a small hotel. Answer briefly in Russian, using only this list."
  local day
  for day in 10 11 12 13 14 15; do
    echo "- 2026-07-$day..2026-07-2$((day % 10)); property=StayHub Munich Central; guest=Anna Müller $day; status=Confirmed; source=Booking.com; externalId=BOOKING-10$day"
  done
  echo "Question: Сколько всего бронирований и кто приезжает первым?"
}

case ${1:-} in
  benchmark)
    shift
    (($#)) || { echo "Name at least one model." >&2; exit 1; }
    start_ollama
    for model in "$@"; do
      prepare_model "$model"
      echo "=== $model"
      benchmark_prompt |
        docker compose --profile assistant exec -T stayhub-ollama \
          timeout 180 ollama run stayhub-assistant --think=false --verbose 2>&1 |
        LC_ALL=C.UTF-8 sed -E $'s/\033\\[[?0-9;]*[a-zA-Z]//g; s/[⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏] *//g' ||
        echo "No complete answer within three minutes."
      ollama stop stayhub-assistant >/dev/null 2>&1
    done
    ;;
  enable)
    model=${2:?Usage: scripts/assistant.sh enable <model>}
    start_ollama
    prepare_model "$model"
    set_env ASSISTANT_ENABLED true
    set_env COMPOSE_PROFILES assistant
    docker compose up -d --wait
    echo "Assistant enabled with $model."
    ;;
  disable)
    set_env ASSISTANT_ENABLED false
    set_env COMPOSE_PROFILES ""
    docker compose up -d --wait
    docker compose --profile assistant stop stayhub-ollama
    echo "Assistant disabled."
    ;;
  *)
    sed -n '2,5s/^# \{0,1\}//p' "$0" >&2
    exit 1
    ;;
esac
