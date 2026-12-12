#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
APK="$ROOT/Builds/Android/EchoesOfTheRift-Development.apk"

if [[ ! -s "$APK" ]]; then
  echo "No verified APK exists yet. Run scripts/codespaces/build-android-apk.sh first."
  exit 1
fi

echo "Serving the verified APK on private forwarded port 8080."
echo "Open the Codespace Ports tab, then open port 8080 and download:"
echo "  EchoesOfTheRift-Development.apk"
echo "Keep the Codespaces port visibility set to Private."
exec python3 -m http.server 8080 --bind 0.0.0.0 --directory "$ROOT/Builds/Android"
