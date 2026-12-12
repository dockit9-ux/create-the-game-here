# Unity licensing and zero-cost build route

Last verified: 2026-12-11.

## What is free, and what is not

Unity Editor itself is free under Unity Personal for eligible users. This does not provide an unlimited hosted build machine. Unity Build Automation (UBA) is a separate DevOps service with included monthly usage limits. The owner forbids any payment, card, pay-as-you-go setting, upgrade, paid asset or overage.

## Why the GitHub-hosted Unity CLI attempt is not a solution

The experiment in `.github/workflows/unity-editor-ci.yml` successfully installed Unity CLI 1.3.0 and Unity 6000.3.30f1 with Android modules on a standard GitHub Actions runner. The job then remained at `Sign in to the owner's Unity Personal account`; it never reached project import, C# compilation, Unity tests or APK export.

This is an architectural licensing block, not a project C# error:

- Every GitHub-hosted runner is a fresh machine. A previous login to Unity Dashboard or UBA does not authenticate a new runner's Unity CLI.
- The Unity CLI's unattended service-account authentication does not activate Unity Editor licenses. Unity's licensing backend rejects service-account tokens for license activation, including Personal.
- Unity 6.3's official manual `.alf/.ulf` activation flow explicitly does not support Unity Personal; it is limited to specified Enterprise/Industry assigned seats and legacy serial-based Pro licenses.
- The supported Personal activation path requires an interactive Unity Hub / personal-account sign-in on the machine running the Editor. The CLI OAuth attempt in an ephemeral GitHub runner therefore requires a new, machine-local sign-in and cannot be made unattended by switching to a service-account secret.

Official Unity references:
- CLI account and license commands: https://docs.unity.com/en-us/unity-cli/reference/accounts-licenses-cloud-commands
- Unity Technologies CLI authentication/licensing reference (service accounts cannot activate licenses): https://github.com/Unity-Technologies/skills/blob/main/skills/unity-cli/references/auth-license-cloud.md
- Unity 6.3 manual activation explicitly excludes Personal: https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/licenses-and-activation/manual-license-activation/manual-activation-cmd-mac

The GitHub-hosted CLI workflow has therefore been removed. Do not restore an interactive login step, request another OAuth click, or claim a Unity build from source-only CI.

## Supported options while preserving the chosen Unity engine

1. **Use the already-connected Unity Build Automation target** (`Default Android`) on Windows Micro only while the Unity organization dashboard confirms remaining included free minutes/storage/egress. This avoids a fresh per-run GitHub CLI login because the UBA project/source configuration is already saved. Unity DevOps limits still apply; it is not unlimited.
2. If the included UBA allowance is exhausted, stop. Do not add a card or enable pay-as-you-go. Wait for the next included allowance only if Unity's live dashboard confirms it has reset.
3. A persistent machine with a valid Unity Personal activation would avoid repeated machine-local logins, but this project owner has no desktop computer and no verified free, persistent x86-64 cloud machine is available. Do not invent or select a paid VM.
4. An engine with no proprietary editor license requirement could remove the Unity licensing constraint, but switching away from Unity (for example, to Godot) contradicts the owner's master prompt and would require explicit approval and a project migration. It is not silently selected.

## Current project acceptance state

- Unity Editor 6000.3.30f1 remains pinned.
- Existing UBA target configuration remains documented and must not be changed to a paid plan.
- Source-only GitHub Python checks are not Unity compilation.
- No Unity EditMode/PlayMode test pass is established.
- No verified Android APK exists in the current evidence.
- PR #1 remains draft and unmerged.

## Unity Pipeline Automation beta was checked too

Unity Pipeline Automation currently lists compute resources and fast disks as free during beta, but its jobs still consume the organization's shared DevOps free allowance and stop when that allowance is reached. Unity's architecture documentation lists Pipeline Automation as an orchestrator and Build Automation as the separate service that builds/deploys Unity projects. Its public documentation does not establish an unattended Unity Personal Editor-license bypass for a GitHub-hosted runner. Therefore it is not recorded as a replacement for the saved UBA target or a way to obtain unlimited free Unity builds.

References:
- https://docs.unity.com/en-us/cloud/automation/pricing-and-usage
- https://docs.unity.com/en-us/unity-production-pipeline/overview
- https://docs.unity.com/en-us/build-automation/pricing-and-usage
