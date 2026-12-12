#!/usr/bin/env bash
set -Eeuo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
UNITY_VERSION="6000.3.30f1"
UNITY_EDITOR="${UNITY_EDITOR_PATH:-$HOME/Unity/Hub/Editor/$UNITY_VERSION/Editor/Unity}"
LOG_DIR="$ROOT/Logs/FreeAndroidBuild"
TEST_DIR="$ROOT/TestResults"
APK_DIR="$ROOT/Builds/Android"
APK="$APK_DIR/EchoesOfTheRift-Development.apk"

mkdir -p "$LOG_DIR" "$TEST_DIR" "$APK_DIR"

fail() {
  echo
  echo "[EOTR BUILD STOPPED] $*" >&2
  echo "No successful-build claim is made." >&2
  exit 1
}

if [[ ! -x "$UNITY_EDITOR" ]]; then
  fail "Unity $UNITY_VERSION was not found at: $UNITY_EDITOR
Install that exact Editor version in Unity Hub, with Android Build Support,
Android SDK & NDK Tools, and OpenJDK. Do not install another Editor version."
fi

FREE_KB="$(df -Pk "$ROOT" | awk 'NR==2 {print $4}')"
if [[ -z "$FREE_KB" ]] || (( FREE_KB < 8 * 1024 * 1024 )); then
  fail "Less than 8 GiB of free disk remains. Free space before Unity import/build."
fi

echo "[EOTR] Project: $ROOT"
echo "[EOTR] Editor: $UNITY_EDITOR"
echo "[EOTR] Free disk before build: $(df -h "$ROOT" | awk 'NR==2 {print $4}')"
echo "[EOTR] Uses the installed Unity Personal Editor only."
echo "[EOTR] Does not contact Unity Build Automation or any paid build service."

run_editor_method() {
  local method="$1"
  local log="$2"
  "$UNITY_EDITOR" \
    -batchmode -nographics -accept-apiupdate -quit \
    -projectPath "$ROOT" -buildTarget Android \
    -executeMethod "$method" -logFile "$log"
}

PREEXPORT_METHOD="EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport"
PREEXPORT_LOG="$LOG_DIR/01-preexport.log"

echo
echo "[EOTR] Step 1/4: import, configure URP, generate required scenes and validate Android settings."
if ! run_editor_method "$PREEXPORT_METHOD" "$PREEXPORT_LOG"; then
  if grep -Fq "Allow Unity to finish its script reload" "$PREEXPORT_LOG"; then
    echo "[EOTR] Input System settings were normalized. Retrying once after Unity's script reload."
    run_editor_method "$PREEXPORT_METHOD" "$LOG_DIR/01-preexport-retry.log" \
      || fail "Unity pre-export preparation failed on retry. Read Logs/FreeAndroidBuild/."
  else
    tail -n 100 "$PREEXPORT_LOG" || true
    fail "Unity pre-export/import preparation failed. Fix the first C# or package error in the log before continuing."
  fi
fi

run_unity_tests() {
  local platform="$1"
  local xml="$TEST_DIR/${platform}.xml"
  local log="$LOG_DIR/02-tests-${platform}.log"
  local rc=0

  echo
  echo "[EOTR] Running Unity $platform tests."
  set +e
  "$UNITY_EDITOR" \
    -batchmode -nographics -accept-apiupdate \
    -projectPath "$ROOT" -buildTarget Android \
    -runTests -testPlatform "$platform" \
    -testResults "$xml" -logFile "$log"
  rc=$?
  set -e

  if [[ ! -s "$xml" ]]; then
    tail -n 100 "$log" || true
    fail "Unity $platform tests did not produce a result XML (exit $rc)."
  fi

  if ! python3 - "$xml" "$platform" "$rc" <<'PY'
import sys
import xml.etree.ElementTree as ET

path, platform, exit_code = sys.argv[1], sys.argv[2], int(sys.argv[3])
root = ET.parse(path).getroot()
failed = int(root.attrib.get("failed", "0"))
passed = int(root.attrib.get("passed", "0"))
skipped = int(root.attrib.get("skipped", "0"))
result = root.attrib.get("result", "")
print(f"[EOTR] {platform}: result={result}, passed={passed}, failed={failed}, skipped={skipped}, editor_exit={exit_code}")
if failed or result.lower() not in ("passed", "success") or exit_code != 0:
    raise SystemExit(1)
PY
  then
    tail -n 100 "$log" || true
    fail "Unity $platform suite contains failures. APK export is deliberately blocked."
  fi
}

run_unity_tests "EditMode"
run_unity_tests "PlayMode"

echo
echo "[EOTR] Step 3/4: building Android ARM64 IL2CPP development APK."
BUILD_LOG="$LOG_DIR/03-android-apk-build.log"
rm -f "$APK"
if ! EOTR_APK_OUTPUT="$APK" run_editor_method \
  "EchoesOfTheRift.Editor.UnityAndroidBuild.BuildDevelopmentApk" "$BUILD_LOG"; then
  tail -n 120 "$BUILD_LOG" || true
  fail "Unity Android export failed. Review the compiler/build errors in the log."
fi

echo
echo "[EOTR] Step 4/4: verifying the APK archive and ARM64 IL2CPP native libraries."
python3 - "$APK" <<'PY'
import hashlib
import os
import sys
import zipfile

apk = sys.argv[1]
if not os.path.isfile(apk) or os.path.getsize(apk) < 5 * 1024 * 1024:
    raise SystemExit("APK missing or unexpectedly small.")
with zipfile.ZipFile(apk) as archive:
    bad = archive.testzip()
    if bad:
        raise SystemExit(f"Corrupt APK ZIP entry: {bad}")
    names = set(archive.namelist())
    if "AndroidManifest.xml" not in names:
        raise SystemExit("AndroidManifest.xml is missing.")
    native = [name for name in names if name.startswith("lib/arm64-v8a/") and name.endswith(".so")]
    if not native:
        raise SystemExit("No ARM64 native library was found in the APK.")
    if "lib/arm64-v8a/libil2cpp.so" not in names:
        raise SystemExit("IL2CPP ARM64 library is missing.")
with open(apk, "rb") as stream:
    digest = hashlib.sha256(stream.read()).hexdigest()
print(f"APK_VERIFIED={apk}")
print(f"APK_SIZE_BYTES={os.path.getsize(apk)}")
print(f"APK_SHA256={digest}")
PY

echo
echo "[EOTR] BUILD SUCCESS: the development APK passed archive and ARM64/IL2CPP checks."
echo "File: $APK"
echo "Unity logs: $LOG_DIR"
echo "Unity test reports: $TEST_DIR"
echo
echo "To download it on your phone:"
echo "  bash scripts/codespaces/serve-apk.sh"
echo "Then open private forwarded port 8080 and tap EchoesOfTheRift-Development.apk."
