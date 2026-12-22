# Initial Win Icons implementation

The desktop app, core library and MSTest project use the pinned desktop template. Source provenance is recorded in [ADR 0001](../adr/0001-catalog.md). The WinUI project targets Windows 11 x64 with the installed Windows App Runtime. All application code is in this repository.

## Reviewed in the Linux workspace

* Parsed the C# sources with the WinUI conditional branch selected and inspected project XML, XAML and named handlers.
* Compared native XAML members with Windows App SDK 2.7.2 metadata, theme keys with the SDK dictionaries and local resources, and graphics APIs with Win2D 1.4.0 metadata.
* Checked the 1,574 distinct Gallery codes, inspected source licenses and retained upstream notices.
* No Windows build, unit test run, UI automation, image round trip or performance measurement has been performed here.

## Windows runner checklist

- [ ] Run doctor and initial restore. Commit the three generated lockfiles. Build once and retain the first diagnostic on failure.
- [ ] Run the core tests covering term combinations, exact codes, non-BMP input, scope intersection, favorites, paging and ICO offsets. Run the Settings UI Automation smoke scenario.
- [ ] Start in dark mode and inspect at 100%, 150% and 200% scaling. Check snapping, caption buttons, narrow overlays, Ctrl+K, command suggestions, the lightning button, dark/light persistence and keyboard focus.
- [ ] With a result selected, right-click a different tile, copy its code and verify the inspector follows it. Exercise keyboard context menus, paging, fast scrolling and favorite persistence.
- [ ] Compare a cold scan, warm startup and F5. Record time to first usable results, final file and source counts, cache hits, peak memory and typing-to-result latency. Interrupt scans with rapid searches and folder changes.
- [ ] Inspect a .mun group, a named group, a .dll.mui containing icons, an ICO and a supplementary-plane font character. Include a damaged file and an inaccessible folder.
- [ ] Open all four exports independently. Check alpha, foreground contrast, white JPG background, ICO frame dimensions, and JSON count against a filtered result set larger than 240. Cancel a save and verify the existing destination stays intact.
