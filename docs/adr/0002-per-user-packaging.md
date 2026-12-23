# 0002 · Per-user WiX packaging

Package Win Icons as a per-user x64 MSI rooted at `%LOCALAPPDATA%\Win Icons`. The installer creates Start menu and desktop shortcuts, includes the repository MIT license as `LICENSE.txt`, and exposes repository/support URLs in Add/Remove Programs. A WiX Burn bundle embeds the MSI for a single setup executable.

Use WiX Toolset 7.0.1 through the SDK-style `packaging/WinIcons.wixproj`. Reference the Netfx extension for a `.NET 10` Desktop Runtime search, the UI extension for the MSI completion dialog, the Util extension for the optional launch action, and the Bootstrapper Applications extension for WixStdBA.

The bundle blocks installation unless the process is running on 64-bit Windows 11 build 22000 or later and the .NET 10 Desktop Runtime is present. It does not install prerequisites or elevate: the application is framework-dependent and the MSI remains per-user by design.

Use WiX wildcard harvesting for the published application, excluding symbols, XML documentation, maps, debugger files, temporary files and backups. Keep runtime JSON and Windows App SDK files because the unpackaged WinUI application needs them at runtime.
