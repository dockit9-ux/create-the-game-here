# Unity Build Automation — free Android test APK route

This is the supported cloud build route for the Android test APK. It uses the Unity Build Automation target that was already connected to this GitHub repository. Do not use the failed Codespaces route for this project.

## Saved target configuration

The existing `Default Android` target was previously saved and verified with:

- GitHub repository: `dockit9-ux/create-the-game-here`
- Build branch: `feature/unity-foundation` (the game-source branch; the separate Codespaces branch is not required)
- Unity Editor: `6000.3.30f1`
- Builder OS: `Windows 11 24H2`
- Machine: `Windows Micro`
- Android SDK: `37`
- Pre-Export Method: `EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport`
- Android application ID: `com.dockit9.echoesofthe.rift`
- Output: APK, not AAB (`Build app bundles (.aab)` = No)
- Player configuration established by the pre-export method: IL2CPP, ARM64 only, min API 30, automatic highest target SDK, landscape, fullscreen.

Do not replace the saved GitHub source-control authorization or ask the owner to paste tokens into chat.

## Why this worker is a different route

Unity's current Build Automation reference lists the Windows Micro worker as 8 vCPU, 16 GB RAM and a 512 GB worker disk. The current supported-platform table lists Android on Windows 11 24H2. Unity's current public free DevOps allowance includes 200 Windows Micro build minutes monthly, shared with the organization's other DevOps usage. These limits are not unlimited.

The project is pinned to Unity 6000.3.30f1. Unity's Android SDK compatibility table supports SDK 37 from Unity 6000.3.26 onward, so SDK 37 is appropriate for this project version.

## Run or inspect the existing build

1. Open [Unity Dashboard](https://cloud.unity.com/) and select this project.
2. Go to **Development → Build Automation → Builds** (or open the **Default Android** target under Configurations).
3. First inspect the latest attempt, especially Build #5, which was last recorded as **Queued** on 2026-12-11. Its final result has not been verified in this repository.
4. If that attempt succeeded, open its build results and download the APK artifact. Unity documents that successful build artifacts can be downloaded from the build results view.
5. If it failed or remains unavailable, inspect its full worker log. Preserve the first compiler/import/build error and share the log or a screenshot of the error section so the source can be corrected before another attempt.

If the target needs to be saved again, keep the exact settings above. In **Advanced Settings**, confirm that the Pre-Export Method is exactly:
```
EchoesOfTheRift.CloudBuild.CloudBuildPreExport.PreExport
```
Do not select a paid machine or change the Windows Micro worker.

## Strict no-payment guard

- Use only the free included Windows Micro allowance and remaining shared storage/egress allowance shown in **Manage organization → Usage allowance**.
- Do not add a payment card, subscribe, enable pay-as-you-go, upgrade the worker, increase a budget, or authorize overages.
- Unity documents that exceeding a free DevOps limit locks the organization out of DevOps services until the plan is upgraded. If the Dashboard says the free allowance is exhausted or asks for a payment method, stop. No payment is authorized.
- Unity Personal eligibility is separate from the Unity DevOps allowance. A free Editor license does not mean unlimited hosted build minutes.

## Honest acceptance state

The old Codespaces attempt is abandoned. The source branch and Unity pre-export hook are present, and repository source-validation is separate from Unity compilation. Build #5 was queued at the last recorded check, but no terminal Unity worker result, passing Unity test result, verified APK, or phone installation is established here. Do not describe the APK as built until the artifact is successfully downloaded and checked.

Official references:
- https://docs.unity.com/en-us/build-automation/pricing-and-usage
- https://unity.com/products
- https://docs.unity.com/en-us/build-automation/optimize-build-speed/choose-machine-specification
- https://docs.unity.com/en-us/build-automation/reference/supported-platforms-on-each-builder-os
- https://docs.unity.com/en-us/build-automation/reference/available-android-sdk-versions
- https://docs.unity.com/en-us/devops/pricing/free-plan
- https://docs.unity.com/en-us/build-automation/check-build-results
