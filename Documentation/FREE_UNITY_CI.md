# Free Unity Editor CI

Last updated: 2026-12-11.

## Purpose

This is the project's no-payment Unity validation route. It runs the real Unity Editor on a standard GitHub-hosted Linux runner for this public repository, rather than consuming Unity Build Automation (UBA) Windows Micro minutes.

The owner has prohibited cards, paid plans, pay-as-you-go, paid machines, paid assets and all other spending. This route must stop if any step asks for payment or an upgrade.

## Pinned software

- Unity Editor: 6000.3.30f1 (Unity 6.3 LTS), unchanged.
- Unity CLI: 1.3.0.
- Android Editor module plus child SDK/NDK modules installed with `unity install 6000.3.30f1 -m android --cm --accept-eula`.
- Android output: APK, ARM64, IL2CPP, min API 30, package ID `com.dockit9.echoesofthe.rift`.

The Unity CLI is the official standalone CLI. It can install Editors on headless Linux runners, run EditMode and PlayMode tests, and invoke Unity Editor methods in batch mode. The editor version stays pinned to the same version used by the Unity project and the former UBA target.

## Workflow

Workflow file: `.github/workflows/unity-editor-ci.yml`

It runs on changes to Assets, Packages, ProjectSettings or the workflow itself on `feature/unity-foundation`, and also supports manual `workflow_dispatch`.

The pipeline:
1. Installs Unity CLI 1.3.0.
2. Installs the pinned Unity Editor and Android build dependencies.
3. Signs in to the owner's eligible Unity Personal account and activates Personal using the Unity CLI.
4. Runs `CloudBuildPreExport.PreExport` to normalize Android settings and generate missing scenes.
5. Runs the complete EditMode test suite.
6. Runs the complete PlayMode test suite.
7. Runs `UnityAndroidBuild.BuildDevelopmentApk`.
8. Checks the APK ZIP structure and requires both `lib/arm64-v8a/libil2cpp.so` and `lib/arm64-v8a/libunity.so`.
9. Uploads the APK, Editor logs, and NUnit/JUnit test reports for 14 days.

The workflow does not store Unity passwords, Personal license files, or CLI sign-in state in the repository or cache. The CLI uses insecure credential storage only on the ephemeral hosted runner; the download cache contains Unity installer files only. Do not upload the runner's home directory or Unity credential store.

## Authentication

The runner is a fresh machine. Unity CLI uses a browser-based OAuth sign-in and prints a temporary sign-in URL for headless use. Complete it only on Unity's official identity website and use the Unity account that owns this project. Do not enter a Unity password, one-time code, or personal token into GitHub files, issue comments, commit messages, or chat.

This repository is public, so GitHub Actions logs are public. Treat the temporary OAuth URL as a one-time authorization link, not as a public reusable credential. Do not share it outside the owner. If the owner does not complete sign-in or the account is not eligible for Unity Personal, the job stops before Unity import/compile.

## Zero-cost rules

- Standard GitHub-hosted runners for public repositories are free under GitHub's current Actions policy.
- Unity Personal is free only for accounts that meet Unity's eligibility terms.
- This workflow does not use UBA build minutes and does not enable Unity DevOps pay-as-you-go.
- No paid GitHub runner, Unity subscription, service account, extra license, spending limit, or paid action may be enabled.
- Retain only Unity installer download cache data; never cache the Editor's credential directory.
- If a paid prompt appears, stop immediately. Do not approve it.

"Free runner" does not mean Unity Personal eligibility is automatic. A real successful authentication and license activation must be visible in the workflow log before the project can be considered compiled.

## Acceptance status

The workflow was added to the feature branch at commit `58c03425d1bef0c66fff881ad354c5d64e17a703`. Its first run exposed a missing Android module EULA flag; the install command was corrected to pass `--accept-eula`.

The corrected run is `48832069937` on commit `9200c6f55a584e1cb5cfe01547dc679dbb105c2a`. At the latest check, the Unity Editor plus Android module installation was still running. No Unity C# compile, Unity test result, or APK is claimed yet. The first failed setup run did not reach Unity authentication or compilation.

A run is accepted only when the actual Editor version, Personal license, C# compilation, both Unity test modes, Android export and APK integrity all pass. Python repository tests are not a substitute for these gates.
