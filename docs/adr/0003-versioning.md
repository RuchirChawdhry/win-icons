# 0003 · Repository versioning

Keep one version number for the whole repository. `Directory.Build.props` owns the `<Version>` property, and MSBuild imports it into every project under the root, so the assembly, file and informational versions of `WinIcons.Core`, `WinIcons.exe` and the test assembly follow the repository version without per-project edits.

`scripts/version.ps1` is the only supported way to change it. Without arguments it prints the current version. With a `major.minor.patch` argument (an optional fourth number is allowed) it validates the value, rewrites `<Version>`, updates `ProductVersion` in `packaging/variables.yml`, and regenerates `packaging/Variables.wxi` through the existing `Generate-Variables.ps1`. The Taskfile exposes the script as `task version -- <version>`.

Packaging follows the same number. `WinIcons.wixproj` defaults `ProductVersion` to `$(Version)` when no property is supplied, so local installer builds match the assemblies, while the release workflow keeps overriding it from the `v*` tag. The workflow verifies that the tag matches the repository version before building, so a stale bump fails the release instead of shipping an installer and binaries that disagree.

Bump the version, commit with a conventional message, then push the tag. `v0.9.3` resolves to MSI `ProductVersion` `0.9.3` and to assemblies stamped `0.9.3`.
