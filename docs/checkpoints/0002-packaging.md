# Per-user installer packaging

Added a WiX Toolset 7.0.1 MSI and Burn bundle under `packaging/`. The MSI installs per user under LocalAppData, registers Start menu and desktop shortcuts, includes the MIT license, publishes repository/support links, excludes development-only publish artifacts, and offers to launch Win Icons after interactive installation. The bundle embeds the MSI, checks for Windows 11 x64 and the .NET 10 Desktop Runtime, and supports quiet install/uninstall command lines.

## Not verified in this workspace

* The selected environment has no .NET SDK, WiX toolset, Windows Installer, or Windows App SDK runtime.
* No Windows build, MSI validation, bundle execution, silent install, silent uninstall, or launch smoke test was performed here.

## Windows runner checklist

- [ ] Restore `packaging/WinIcons.wixproj` and build the MSI and bundle from the release workflow.
- [ ] Run WiX validation and preserve the first diagnostic if per-user ICE validation reports a component issue.
- [ ] Install the MSI and setup EXE interactively; verify LocalAppData placement, Start menu shortcut, desktop shortcut, license file, repository links and launch action.
- [ ] Run quiet install and uninstall for both the MSI and bundle; confirm no elevation prompt appears.
- [ ] Test a tag upgrade from the prior MSI and bundle versions while Win Icons is closed and while it is running.
