#!/usr/bin/env bash
set -euo pipefail

if ! command -v unityhub >/dev/null 2>&1; then
  echo "Unity Hub is not installed. Rebuild the Codespaces container or rerun .devcontainer/post-create.sh."
  exit 1
fi

export DISPLAY="${DISPLAY:-:1}"
export LIBGL_ALWAYS_SOFTWARE=1

if pgrep -af '[u]nityhub' >/dev/null 2>&1; then
  echo "Unity Hub is already running on the desktop."
else
  nohup unityhub --disable-gpu >"$HOME/unityhub-codespaces.log" 2>&1 </dev/null &
  sleep 3
fi

if pgrep -af '[u]nityhub' >/dev/null 2>&1; then
  echo "Unity Hub launched. Open the private forwarded desktop port 6080."
else
  echo "Unity Hub did not stay open. Recent log:"
  tail -n 80 "$HOME/unityhub-codespaces.log" 2>/dev/null || true
  exit 1
fi
