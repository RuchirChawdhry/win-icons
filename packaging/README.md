# Win Icons packaging

The WiX package installs Win Icons per user under `%LOCALAPPDATA%\Win Icons`, so installation and removal do not require administrator privileges.

## Build

The MSI project is `WinIcons.wixproj`. The project also builds `Bundle.wxs` when `BuildBundle=true`; the bundle embeds the MSI and produces the user-facing setup executable.

The release workflow supplies `ProductVersion`, `SourceDir`, and `MsiPath` and builds both outputs with WiX Toolset 7.0.1.

## Silent commands

```powershell
msiexec.exe /i WinIcons.msi /qn /norestart
msiexec.exe /x WinIcons.msi /qn /norestart

WinIcons-setup.exe /quiet /norestart
WinIcons-setup.exe /uninstall /quiet /norestart
```

Interactive MSI installation offers to launch Win Icons when it finishes. The bundle exposes the same launch action on its success page.

## Assets

`assets/` is reserved for the application icon and branded WiX Standard Bootstrapper Application artwork. The current build uses the stock WiX UI artwork until product-specific branding assets are added.
