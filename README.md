# Win Icons

A local icon and glyph browser for **Windows 11 x64** built with .NET 10, WinUI 3 and FluentX. Dark mode is the default. Use the gear beside Quick Actions to change theme, export size, glyph ink or source folders.

On first launch Win Icons builds a local SQLite library. Subsequent launches open the saved index. Press **F5** to pick up new fonts, changed files or folder edits.

## Find an icon

Press **Ctrl+K** and type a name, a tag, a character, a font or a module. Terms are combined. Select a source on the left to restrict the grid to a single face or file. Click the Win Icons logo to clear filters.

| Search | What to expect |
| --- | --- |
| `fluent wireless` | Segoe Fluent Icons results with related names or tags |
| `U+E701` | Every indexed face containing that code point |
| `Segoe U+1F600` | The grinning face code point in matching fonts |
| `shell32 #3` | Resource group 3 in matching files, where present |
| `imageres.dll.mun` | Icons in the Windows image resource pack |
| `> toggle theme` | A command you can run with Enter |

Browse by category, use the source filter for long lists, or right-click a tile to isolate its source. Double-click to show the inspector. The star saves a favorite by source and code. Font characters copied to another app can look different unless you choose the same font there.

## Collections and Jump List

**Curated** offers All curated, Essential UI and Classic. Essential UI selects 68 common Segoe Fluent glyphs. Classic selects specific icon IDs in shell32, pifmgr and moricons. **Nostalgia** shows complete older libraries, including Windows 95/98-era shortcut icons where available. The selection depends on local resources. You can add a folder with historical libraries and press F5.

Right-click the running app on the taskbar to open Favorites, Essential UI, Segoe, Curated, Classic or Search. Segoe opens Installed fonts with a Segoe query. Search focuses the command bar.

## What gets indexed

* DirectWrite supplies locally available font faces and their Unicode ranges. The browser keeps Unicode symbols, emoji and private-use glyphs, including supplementary planes. It skips ordinary letters, digits and punctuation. Shaped sequences, alternate forms without a code point and arbitrary font files in custom folders are outside this version.
* Windows symbols include the Segoe icon, symbol and emoji families, Webdings and Wingdings. Microsoft's 1,574 Segoe labels and associated tags are applied where the installed face supports the character. Other characters use Unicode 15 names when available.
* The scanner checks the Windows directory, System32, SysWOW64 and their recognized language directories. SystemResources, Resources, SystemApps and folders added with **Ctrl+O** are scanned recursively. The scanner skips reparse points. Removing an additional folder only removes it from indexing.
* Resource sources include DLL, EXE, MUN, OCX, MUI (including .dll.mui), CPL, SCR, PE-based ICL libraries and standalone ICO files. The reader uses named and numeric RT_GROUP_ICON entries. Older 16-bit NE libraries and loose bitmap resources are unsupported. A language file containing only strings has no icons to show.
* The catalog, preferences, favorite IDs, folder paths and scan diagnostics live in `%LOCALAPPDATA%\WinIcons\library.sqlite3`. Win Icons imports existing settings and favorites on first use. Preview and export read the original font or file, so moved or deleted resources may be unavailable until you rebuild.

## Export

| Format | Output |
| --- | --- |
| PNG | Selected item on transparency, 32–1024 px |
| JPG | Selected item on white, 32–1024 px |
| ICO | Original frames for resource groups or standalone files. Font glyphs use 16, 20, 24, 32, 48, 64, 128 and 256 px PNG frames. |
| JSON | All matches in the current result snapshot, across every page. Each row includes kind, source, face, code, name, character and tags. File paths can include personal folder names. |

For a complete JSON catalog, clear filters and wait for **Ready**. Use a narrower search for smaller exports. The image and JSON writers stage output alongside the destination before replacing it. The application ships search metadata and reads Windows icon binaries locally. Check the source's redistribution terms before sharing assets.

## Keyboard

| Keys | Action |
| --- | --- |
| Ctrl+K or Ctrl+F | Focus search. Type `>` to browse commands. |
| Ctrl+P | Quick Actions |
| Ctrl+B / Ctrl+I | Toggle sources / inspector |
| Ctrl+, | Settings |
| Ctrl+D | Toggle favorite |
| Ctrl+C / Ctrl+Shift+C | Copy character or resource reference / copy full reference |
| Ctrl+S / Ctrl+Shift+S | Export PNG / export filtered JSON |
| Ctrl+O / F5 | Add folder / rebuild index |
| Ctrl+Left / Ctrl+Right | Previous / next page outside text fields |
| Esc | Dismiss an overlay or clear the search |

## Windows development

Use an interactive Windows 11 x64 workstation with PowerShell 7, Git, Go Task, WinApp CLI, the x64 .NET SDK 10.0.405, .NET and Windows Desktop runtimes 10.0.x (latest installed patch recommended), and the x64 Windows App Runtime matching Windows App SDK 2.7.2. NuGet supplies Windows SDK BuildTools 10.0.28000.3231. No MSIX registration is needed. End users do not need the SDK or its exact runtime patch; Win Icons accepts installed .NET 10.0 servicing releases.

The external Windows runner uses the following sequence in the repository root.

```powershell
task doctor
task restore
task build
task test
task smoke
task run
```

### Publishing a release

1. Run `task version -- patch` (or `minor`, `major`, or an explicit version). Alternatively edit only `<Version>` in `Directory.Build.props`. Skip this step if the version is already correct.
2. Commit and push the intended changes to main. Any commit message works.
3. Run `task tag` on that commit. It pushes `vX.Y.Z` to origin and starts the release workflow.

Alternatively, push the current main commit to the `release` branch with `git push origin main:release`. This also works through a branch-only connector. After the build, tests and installed MSI launch check pass, the workflow verifies the main SHA, creates the version tag if absent and publishes in the same run. It never moves an existing tag.

The tag must match the version in the tagged commit. After validation, GitHub publishes the MSI, EXE, source ZIP and SHA-256 checksums with generated release notes. Manual runs validate only. Retry transient failures from Actions without moving the tag.

Keep the three generated NuGet lockfiles after a successful initial restore. Subsequent restores use locked mode. The runner uses fixed slots in `.artifacts`. The smoke scenario opens Settings through UI Automation. See the [Windows validation checklist](docs/checkpoints/0001-win-icons.md) and [design decisions and source credits](docs/adr/0001-catalog.md).

[MIT license](LICENSE) · [Third-party notices](licenses)


### Pre-commit checks

Install Lefthook and actionlint once per workstation. In a Windows checkout with PowerShell 7 and Scoop, run

```powershell
scoop install lefthook actionlint
lefthook install
```

Run `lefthook install` once per clone. The hook checks the Git index, including partially staged files. Use `task validate` to check tracked working files. Neither command builds the app or runs tests. GitHub Actions repeats validation on checkout and uses actionlint v1.7.9 via Go if the binary is absent.

For PRI277 or WINICO001, check the reported resource path and any linked destinations. Use `Content Update` for SDK-discovered images. After editing packaging defaults, run `pwsh -File packaging/Generate-Variables.ps1` and stage both files.
