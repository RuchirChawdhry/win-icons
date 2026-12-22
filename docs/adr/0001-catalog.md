# 0001 · Windows 11 catalog and rendering

Use the WinUI 3 branch of [copier-dotnet-desktop](https://github.com/RuchirChawdhry/copier-dotnet-desktop/tree/c99e8f10f9f0220791521200d0c121555c0f2bee) and unpackaged x64 Windows App SDK. Keep native caption controls. The title bar package was unavailable on NuGet at integration time, so compile the MIT [FluentX WinUI title bar and shared files](https://github.com/RuchirChawdhry/FluentX/tree/395e74eb9b10883c9c1c21824338a2ce364d2a56/src/TitleBar) directly in the desktop assembly with FLUENTX_WINUI. Retain original namespaces and licenses.

WinApp CLI was unavailable on Linux. Checked [official WinUI Gallery samples](https://github.com/microsoft/WinUI-Gallery/tree/4b8855ba14c7c971feefae91abd5d2c86dfd9b5e/WinUIGallery/Samples) for AutoSuggestBox, CommandBar, MenuBar, MenuFlyout, GridView, InfoBar and SplitView. Use native commands, flyouts, keyboard accelerators and a virtualizing ItemsWrapGrid. The app owns selection, filtering and cancellation. No custom window chrome or custom scrolling engine.

* [Win2D](https://github.com/microsoft/Win2D) supplies DirectWrite font faces, Unicode ranges, text layout, color glyph drawing and bitmap encoding. Use the WinUI package version also used by the Gallery. Follow the package license for binary use.
* [UnicodeInformation](https://github.com/GoldenCrystal/NetUnicodeInfo) supplies Unicode 15 names. The MIT [Gallery data](https://github.com/microsoft/WinUI-Gallery/blob/4b8855ba14c7c971feefae91abd5d2c86dfd9b5e/WinUIGallery/Samples/Iconography/IconsData.json) provides names and tags for private-use Segoe icons. Only show characters covered by a local font.
* [IconExtractor](https://github.com/TsudaKageyu/IconExtractor/tree/7d66ce0cc0a4b59cdbf5366e917663f9ce7eeda4/IconExtractor) assembles ICO frames from RT_GROUP_ICON and RT_ICON. Adapt the BSD implementation to enumerate names separately and assemble just the requested group. Open modules as data, distinguish named and numeric entries and preserve native frames when saving ICO. Copy licenses alongside the app.

## Interaction and performance

The Win Icons integration adds a Settings button to the FluentX right header next to Quick Actions. The WinUI TitleBar still owns drag regions and caption controls. The native AutoSuggestBox switches to command suggestions with a leading greater-than sign. The Windows App SDK [picker sample](https://github.com/microsoft/WinUI-Gallery/tree/4b8855ba14c7c971feefae91abd5d2c86dfd9b5e/WinUIGallery/Samples/StoragePickers) provides window-owned file and folder dialogs.

Store one set of character metadata per scalar for ordinary fonts, with separate semantic labels for Segoe icons. Sort font ranges before indexing. Exact Unicode queries use binary search. Text filtering runs on a worker with cancellation and a 130 ms typing delay. A page materializes at most 240 hits. GridView virtualizes those tiles. Only three resource decodes run at once, and the UI retains at most 128 cached bitmaps. These limits still require measurement on a Windows workstation.

The resource cache holds file stamps and group names, including empty results. It is a local optimization. A rebuild ignores old stamps. A changed file with the same size and timestamp requires a manual rebuild. Errors in individual files or faces are isolated so the rest of the catalog stays available.
