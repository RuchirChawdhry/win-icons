# 0004 · Repository versioning

Keep one version number for the whole repository. `Directory.Build.props` owns the `<Version>` property, and MSBuild imports it into every project under the root, so the assembly, file and informational versions of `WinIcons.Core`, `WinIcons.exe` and the test assembly follow the repository version without per-project edits.

Edit the version directly or use `task version -- patch`, `minor`, `major` or an explicit three-part version. Both WiX targets receive `ProductVersion` from MSBuild's `$(Version)`. The packaging YAML and generated include carry no version.

Push the release commit, then run `task tag` to push a matching lightweight tag to origin. A matching version tag pushed with Git works equally well. Alternatively, push the current main commit to the `release` branch with `git push origin main:release`. This also works through a branch-only connector. After the build, tests and installed MSI launch check pass, the workflow verifies the main SHA, creates the version tag if absent and publishes in the same run. It never moves an existing tag. The workflow checks the version before building and requires tests and an installed MSI launch check before publishing. Manual runs validate without publishing.

## SDK and application runtime versions

Pin the developer SDK at `10.0.405` in `global.json` for deterministic builds. Do not pin the end-user runtime to the SDK’s servicing patch. Framework-dependent builds declare `MinimumDotNetRuntimeVersion` as `10.0.0`, set `RollForward` to `LatestPatch`, and keep `TargetLatestRuntimePatch` disabled. Any installed x64 .NET 10.0 servicing release satisfies the runtime configuration, without crossing minor or major versions. Use the latest security patch where available. Keep the Windows App SDK runtime requirements unchanged. CI and release validate `WinIcons.runtimeconfig.json` so an exact-patch requirement cannot silently return.

Reference: [MSBuild runtime version and roll-forward properties](https://learn.microsoft.com/en-us/dotnet/core/tools/csproj).
