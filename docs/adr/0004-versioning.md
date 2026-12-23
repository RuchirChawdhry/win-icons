# 0004 · Repository versioning

Keep one version number for the whole repository. `Directory.Build.props` owns the `<Version>` property, and MSBuild imports it into every project under the root, so the assembly, file and informational versions of `WinIcons.Core`, `WinIcons.exe` and the test assembly follow the repository version without per-project edits.

`scripts/version.ps1` is the only supported way to change it. Without arguments it prints the current version. With a `major.minor.patch` argument (an optional fourth number is allowed) it validates the value, rewrites `<Version>`, updates `ProductVersion` in `packaging/variables.yml`, and regenerates `packaging/Variables.wxi` through the existing `Generate-Variables.ps1`. The Taskfile exposes the script as `task version -- <version>`.

Packaging follows the same number. `WinIcons.wixproj` defaults `ProductVersion` to `$(Version)` when no property is supplied, so local installer builds match the assemblies, while the release workflow keeps overriding it from the `v*` tag. The workflow verifies that the tag matches the repository version before building, so a stale bump fails the release instead of shipping an installer and binaries that disagree.

Bump the version, commit with a conventional message, then push the tag. `v0.9.3` resolves to MSI `ProductVersion` `0.9.3` and to assemblies stamped `0.9.3`.

## SDK and application runtime versions

Pin the developer SDK at `10.0.405` in `global.json` for deterministic builds. Do not pin the end-user runtime to the SDK’s servicing patch. Framework-dependent builds declare `MinimumDotNetRuntimeVersion` as `10.0.0`, set `RollForward` to `LatestPatch`, and keep `TargetLatestRuntimePatch` disabled. Any installed x64 .NET 10.0 servicing release satisfies the runtime configuration, without crossing minor or major versions. Use the latest security patch where available. Keep the Windows App SDK runtime requirements unchanged. CI and release validate `WinIcons.runtimeconfig.json` so an exact-patch requirement cannot silently return.

Reference: [MSBuild runtime version and roll-forward properties](https://learn.microsoft.com/en-us/dotnet/core/tools/csproj).
