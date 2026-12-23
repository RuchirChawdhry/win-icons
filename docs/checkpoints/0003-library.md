# Win Icons 0.9.5

The SQLite snapshot, manual rebuild, symbol filtering, Curated, Nostalgia and six taskbar destinations share the existing search and export behavior. The version script now accepts patch, minor and major.

WinUI 3 lookup — winapp find-ui ListView was unavailable. Inspected [Gallery ListView, ComboBox, ToolTip and AccessibilityKeyboard](https://github.com/microsoft/WinUI-Gallery/tree/4b8855ba14c7c971feefae91abd5d2c86dfd9b5e/WinUIGallery/Samples), [MainWindow](https://github.com/microsoft/WinUI-Gallery/blob/4b8855ba14c7c971feefae91abd5d2c86dfd9b5e/WinUIGallery/MainWindow.xaml.cs) and the desktop Jump List sample linked in ADR 0005. Keep native selection, use KeyboardAcceleratorPlacementMode.Hidden on the root and a local search tooltip, pass the shell resource to AppWindow.SetIcon and use ICustomDestinationList for unpackaged tasks.

## Windows validation

- Check the first scan with old favorites and settings. Relaunch with changed files and verify that Settings reports a SQLite load. Add and remove a folder, then press F5 and verify the new catalog. Close during a rebuild and confirm the last committed snapshot remains readable.
- Verify the three curated choices, the full vintage library, exact code search, copying and original-frame ICO export. Check symbols and private-use glyphs across faces.
- Confirm the taskbar uses shell32.dll resource 303, all six tasks launch the matching views and Ctrl+K appears only over Search. Check the compact and expanded title bar.
- The Windows build, tests, installer and shell behavior require the external runner or an interactive Windows session.
