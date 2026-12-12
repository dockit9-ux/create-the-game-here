# Free Unity Personal to Android APK route

This is an optional, owner-controlled build path for the phone-only workflow. It uses Unity Personal inside a GitHub Codespace, not Unity Build Automation and not a paid cloud build service.

## Hard zero-payment rules

- Use only the personal GitHub account's included Codespaces quota.
- GitHub's published Free personal-account allowance is 120 compute core-hours and 15 GB-month storage. On a four-core machine, 120 core-hours equals at most 30 active hours before the included compute allowance is consumed.
- The free allowance applies to personal GitHub accounts, not organization-owned Codespaces.
- GitHub documents that when no valid payment method is on the account, Codespaces use is blocked after the included quota is exhausted. Do not add a card, turn on paid usage, set up pay-as-you-go, or raise a spending limit.
- Stop the Codespace when not actively installing, importing, testing, building or downloading. The default idle timeout is 30 minutes, but stop it manually when finished.
- Storage accrues while the Codespace exists. Delete the Codespace after downloading and backing up the APK if it is no longer needed; deletion reduces further storage accrual but does not refund storage already consumed during the month.
- If GitHub says included usage is exhausted, machine creation is unavailable, or any paid option is required, STOP. Do not choose another machine size that costs money.

The configuration requests a minimum four-core / 16-GB RAM / 32-GB disk machine because Unity import and IL2CPP Android builds are resource intensive. The available machine list is determined by GitHub, account, and location; create the Codespace only if GitHub offers this minimum within the included quota. Do not pick a paid or larger machine.

## 1. Create the free Codespace

1. Open this repository on GitHub and select branch feature/free-personal-android-build.
2. Tap Code → Codespaces → Create codespace on feature/free-personal-android-build. Direct entry point:

   https://codespaces.new/dockit9-ux/create-the-game-here?ref=feature/free-personal-android-build

3. In the machine picker, confirm the requested four-core, 16-GB, 32-GB minimum is available and that the account page shows included free usage. If it is unavailable or GitHub asks for payment, stop without creating a paid Codespace.
4. Wait until the dev container finishes. Its setup installs Unity Hub and a lightweight Linux desktop. It does not automatically download Unity Editor or start any paid build.

## 2. Open Unity Hub through the browser desktop

1. The Codespace starts Unity Hub automatically after setup. If it is not visible,
   run the following command in the terminal:

   bash scripts/codespaces/start-unity-hub.sh

2. Open the Ports tab and open private port 6080. This is the browser desktop (noVNC). If prompted for the desktop password, use the documented desktop-lite default: vscode.
3. Unity Hub opens the installed system browser for account sign-in. Sign in to your Unity account inside that private desktop session, then activate a Unity Personal license. Do not paste credentials into this chat, and do not use a Pro/Enterprise license or any paid trial.
4. In Unity Hub → Installs → Install Editor, install the exact project Editor 6000.3.30f1 for Linux x86_64. Use Unity's Download Archive if the version is not in the first list.
5. In the module selection, check:
   - Android Build Support
   - Android SDK & NDK Tools
   - OpenJDK
6. In Unity Hub → Projects → Add, select:

   /workspaces/create-the-game-here

   Open it with Unity 6000.3.30f1. Allow the first package resolution and asset import to finish.

Unity Personal is free for eligible individuals/small organizations and can publish mobile builds. The Unity Editor and license activation still require the account holder to sign in through Unity Hub. Never share Unity credentials or license files in chat or commit them to Git.

## 3. Build and run real Unity tests

From the Codespace terminal:

   bash scripts/codespaces/build-android-apk.sh

The script deliberately:
1. Checks the exact Editor version and available disk.
2. Runs the existing Unity pre-export preparation for Android, URP and the eight startup/validation/region scenes.
3. Runs Unity EditMode tests and requires a passing XML result.
4. Runs Unity PlayMode tests and requires a passing XML result.
5. Calls the repository's UnityAndroidBuild.BuildDevelopmentApk() method.
6. Checks the APK archive, Android manifest and ARM64 IL2CPP native library, and prints the APK SHA-256.

If compilation, package resolution or either Unity test suite fails, the script stops before APK export. Inspect the first actionable compiler/test error in Logs/FreeAndroidBuild/. Fix the source on this feature branch, let GitHub source validation pass, then rerun. Do not delete tests or bypass a failing gate to force an APK.

The output is a development/test APK, not a signed store release. No release signing key is required or stored in the repository.

## 4. Download to the Android phone

After the script prints BUILD SUCCESS, run:

   bash scripts/codespaces/serve-apk.sh

Open the Codespace Ports tab and open private port 8080. The file listing contains EchoesOfTheRift-Development.apk; tap it to download it to the phone. Android may ask to allow installation from the browser/files app. Only install the APK you built from this repository branch.

Stop the HTTP server with Ctrl+C after the download. Stop the Codespace from the GitHub Codespaces page when finished so compute usage stops.

## Toolchain and safety

- Unity Editor: 6000.3.30f1 (Linux x86_64).
- Render pipeline: URP 17.3.0.
- Input System: 1.20.2.
- Android: ARM64, IL2CPP, minimum Android API 30; the existing build entry point exports APK, not AAB.
- Unity Personal activation occurs through Unity Hub. The command-line build runs only after the owner has activated the personal license.
- This configuration does not start Unity Build Automation, does not invoke a hosted Unity build target, does not add a payment method, and does not enable any paid service.

## Important limits

GitHub Codespaces is not unlimited free compute. Personal GitHub accounts have a monthly included quota, and storage accumulates while a Codespace exists. No one can guarantee that the account still has its full quota; check GitHub's included-use display before creating it. If the free allowance is gone, stop until it renews. No payment is required or authorized.

A successful source CI run is not a Unity compile. Only retained Unity import/compile, Unity Test Framework XML results, a verified APK archive and an installation/device test count as acceptance.
