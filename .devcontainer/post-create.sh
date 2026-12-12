#!/usr/bin/env bash
set -euo pipefail

echo "[EOTR] Preparing free Unity Personal build environment..."
sudo apt-get update
sudo apt-get install -y --no-install-recommends ca-certificates curl gnupg unzip zip jq python3

sudo install -d -m 0755 /etc/apt/keyrings
curl -fsSL https://hub.unity3d.com/linux/keys/public \
  | sudo gpg --dearmor --yes -o /etc/apt/keyrings/unityhub.gpg
sudo chmod 0644 /etc/apt/keyrings/unityhub.gpg

# Unity Hub uses the system browser for account sign-in and Personal activation.
curl -fsSL https://dl.google.com/linux/linux_signing_key.pub \
  | sudo gpg --dearmor --yes -o /etc/apt/keyrings/google-chrome.gpg
sudo chmod 0644 /etc/apt/keyrings/google-chrome.gpg
echo "deb [arch=amd64 signed-by=/etc/apt/keyrings/google-chrome.gpg] https://dl.google.com/linux/chrome/deb/ stable main" \
  | sudo tee /etc/apt/sources.list.d/google-chrome.list >/dev/null

sudo tee /etc/apt/sources.list.d/unityhub.sources >/dev/null <<'EOF'
Types: deb
URIs: https://hub.unity3d.com/linux/repos/deb
Suites: stable
Components: main
Signed-By: /etc/apt/keyrings/unityhub.gpg
EOF

sudo apt-get update
sudo apt-get install -y --no-install-recommends unityhub google-chrome-stable

mkdir -p "$HOME/Unity/Hub/Editor" Logs/FreeAndroidBuild TestResults Builds/Android
cat <<'EOF'

Unity Hub is installed. The Unity Editor and Android module are NOT downloaded
automatically, so no large download or license activation happens in setup.

Next:
  1. Open the forwarded private port 6080 (desktop-lite).
  2. In the terminal run: bash scripts/codespaces/start-unity-hub.sh
  3. Activate Unity Personal in Unity Hub, then install Unity 6000.3.30f1
     with Android Build Support, Android SDK & NDK Tools, and OpenJDK.
  4. Run: bash scripts/codespaces/build-android-apk.sh

No paid service, payment method, upgrade, or automatic cloud build is enabled.
EOF
