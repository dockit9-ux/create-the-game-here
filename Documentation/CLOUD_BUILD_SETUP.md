# Unity Build Automation setup

## Current state

The repository is prepared for a Unity Build Automation connection, but no Unity Dashboard account/project connection was available through the tools in this session. Do not assume UBA is already enabled.

## Required authorization in Unity Dashboard

1. Sign in to the Unity Dashboard with the account that will own the project.
2. Select or create the Unity organization that owns DevOps usage and billing.
3. Open Build Automation and authorize the GitHub connection for dockit9-ux/create-the-game-here.
4. Select the repository and feature/unity-foundation for the first validation build; use develop for integrated builds after acceptance.
5. Select Editor 6000.3.28f1 exactly. Do not substitute a Beta or an unverified version.
6. Configure Android and confirm the actual worker's SDK/NDK/JDK options against TOOLCHAIN.md.
7. Use ARM64 and IL2CPP for the development APK. Keep signing keys out of Git; use protected cloud signing secrets only for a release build.
8. Run the first build manually and retain the full import, compile, build logs, and artifact URL.
9. Enable automatic builds only after a manual validation build succeeds and the usage limits are understood.

## Billing safety

Build Automation is part of Unity DevOps. Its free allowance is shared across DevOps services; build minutes, concurrency, and artifact storage affect usage. Exceeding free-plan limits may lock access to the DevOps project. Do not enable paid usage or raise spending limits without the account owner's explicit choice.

## Build entry point

The repository includes EchoesOfTheRift.Editor.UnityAndroidBuild.BuildDevelopmentApk. It uses enabled EditorBuildSettings scenes, Android, IL2CPP, ARM64, and verifies that an APK exists and is non-empty. Generate and review the graybox scene in the pinned Editor first. This method has not been executed in this session.
