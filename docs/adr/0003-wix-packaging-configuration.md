# 0003 · WiX packaging configuration

The installer must be repeatable in CI, require no elevation, create normal per-user shortcuts, and produce an MSI.

The packaging configuration must have one human-edited source of truth in `yml` form. WiX authoring should consume generated values rather than duplicating the product name, version, publisher, install paths, URLs and build output paths across several XML files.

This ADR supersedes the broad packaging shape in [0002 · Per-user WiX packaging](0002-per-user-packaging.md) where this decision is more specific.

## YAML as the source of packaging data

Create 'packaging/packaging.yml'. It is the only hand-edited source for values such as:

- product and publisher names
- package and bundle identifiers
- version
- architecture
- install-folder name
- repository, issue-tracker and license URLs
- publish output directory
- application executable
- icon and branding asset paths
- release notes or display text

Since WiX does not natively parse YAML, the build must run a small deterministic generator before WiX compilation:

~~~
pwsh ./packaging/Generate-Variables.ps1 `
  -Configuration ./packaging/packaging.yml `
  -Output ./packaging/generated/Variables.wxi
~~~

The generator must:

1. parse and validate the YAML schema
2. reject missing values, unknown required fields and invalid paths
3. XML-escape generated values
4. write only to 'packaging/generated/'
5. produce stable output for identical YAML and inputs
6. fail before 'dotnet build' if validation fails

The generated 'Variables.wxi' is a build artifact, not a second source of truth. It must be ignored by Git unless the repository deliberately chooses checked-in generated sources later.

WiX's own preprocessor supports '.wxi' include files and user-defined variables through 'DefineConstants'; it does not provide YAML parsing. The generator is therefore the boundary between YAML configuration and WiX authoring.

## Pin latest WiX release exactly

Use WiX Toolset **7.0.1**, the current stable release at the time of this ADR. Pin the SDK and every WiX extension to the same exact version:

~~~
<Project Sdk="WixToolset.Sdk/7.0.1">
  <PropertyGroup>
    <AcceptEula>wix7</AcceptEula>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="WixToolset.Bal.wixext" Version="7.0.1" />
    <PackageReference Include="WixToolset.Netfx.wixext" Version="7.0.1" />
    <PackageReference Include="WixToolset.Util.wixext" Version="7.0.1" />
  </ItemGroup>
</Project>
~~~

WiX v7 requires explicit EULA acceptance even when the project is exempt from the maintenance fee. 'AcceptEula>wix7</AcceptEula>' is the reproducible CI setting. The local equivalent is 'wix eula accept wix7'.

### Fixed per-user MSI

The MSI's package declaration must use:

~~~
<Package
    Id="RuchirChawdhry.WinIcons"
    Name="Win Icons"
    Manufacturer="Ruchir Chawdhry"
    Version="$(var.ProductVersion)"
    Scope="perUser"
    InstallerVersion="500"
    Compressed="yes">
~~~

'Scope="perUser"' is the WiX v7 form that sets a limited installation and does not require elevation. Do not use 'perMachine', 'perMachineOrUser' or 'perUserOrMachine'.

Install application files below the user's local application data directory:

~~~
<StandardDirectory Id="LocalAppDataFolder">
  <Directory Id="APPLICATIONFOLDER" Name="Win Icons" />
</StandardDirectory>
~~~

Use 'ProgramMenuFolder' and 'DesktopFolder' for per-user shortcuts. Every shortcut component must also have a registry value or another valid key path, plus 'RemoveFolder' where appropriate, so non-advertised shortcuts are correctly registered and removed.

Do not give the user an installation-directory chooser. A selectable directory would undermine the per-user guarantee and makes upgrade and repair behavior less predictable.

### Use an optional Burn wrapper, not a second installer definition

The MSI is the authoritative package. 'Bundle.wxs' only embeds and launches that MSI:

~~~
<Bundle
    Id="RuchirChawdhry.WinIcons.Bundle"
    Name="Win Icons"
    Manufacturer="Ruchir Chawdhry"
    Version="$(var.ProductVersion)"
    IconSourceFile="$(var.BundleIcon)"
    Compressed="yes">

  <BootstrapperApplication>
    <bal:WixStandardBootstrapperApplication
        Theme="hyperlinkLicense"
        LicenseUrl="$(var.LicenseUrl)"
        LogoFile="$(var.BundleLogo)"
        LaunchTarget="$(var.ApplicationExe)" />
  </BootstrapperApplication>

  <Chain>
    <MsiPackage SourceFile="$(var.MsiPath)" />
  </Chain>
</Bundle>
~~~

The bundle must not add an operating-system gate or an elevation requirement. It must not install a runtime or other prerequisite unless the application later becomes self-contained or explicitly adds a prerequisite decision.

The MSI remains 'Scope="perUser"'; the Burn wrapper does not turn it into a per-machine installation. WiX v7's configurable-scope feature is not needed because Win Icons has a single intended scope.

### Explicit/generated components for the per-user payload

Do not use the WiX 'Files' element as the final payload authoring for this fixed per-user MSI. FireGiant documents that 'Files' harvesting in per-user packages generates components that fail ICE validation.

Instead:

- publish the application to a deterministic '.artifacts/publish/win-x64/' directory
- run a Windows-only harvest/generation step
- emit 'generated/ApplicationFiles.wxs' with stable component IDs and stable GUIDs
- exclude symbols, XML documentation, maps, test files, temporary files, backups and build metadata
- retain all files required by the unpackaged WinUI 3 application, including Windows App SDK runtime files and required JSON/configuration files
- review the generated manifest in CI so an accidental payload change is visible

The generated component fragment is an implementation artifact. Its input is the published application directory. Its configuration comes from 'packaging.yml'.

### Packaging tree

~~~
packaging/
├── packaging.yml                 # Human-edited source of truth
├── WinIcons.wixproj              # WiX v7 SDK project and extension references
├── WinIcons.wxs                  # MSI Package, metadata and major-upgrade policy
├── Directories.wxs               # LocalAppData, Start Menu and Desktop directories
├── Application.wxs               # Application entry point and payload fragment reference
├── Shortcuts.wxs                 # Start Menu and optional Desktop shortcuts
├── Bundle.wxs                    # Optional Burn EXE wrapper
├── Prerequisites.wxs             # Only real prerequisites; currently no OS gate
├── Generate-Variables.ps1        # YAML validation and Variables.wxi generation
├── Generate-ApplicationFiles.ps1 # Windows publish-output component generation
├── generated/
│   ├── Variables.wxi             # Generated; never hand-edit
│   └── ApplicationFiles.wxs      # Generated; never hand-edit
├── assets/
│   ├── WinIcons.ico              # Multi-size MSI/shortcut/bundle icon
│   ├── WinIcons-logo.png         # WixStdBA logo graphic
│   ├── WinIcons-side-logo.png    # Optional large-theme side graphic
│   └── license.rtf               # Only if an RTF WixStdBA theme is selected
├── en-us.wxl                     # Installer-localized strings
├── Components.wxs                # Hand-authored non-payload components, if needed
└── README.md                     # Local build and release instructions
~~~

Do not put published binaries, '.msi', '.exe', '.wixobj', '.wixpdb', 'bin/', 'obj/' or generated intermediate files under source-controlled 'packaging/assets/'.

### Asset policy

'packaging/assets/' contains only stable installer-facing design assets:

- 'WinIcons.ico': the application icon. It should be a genuine multi-resolution Windows ICO containing at least 16, 20, 24, 32, 48, 64, 128 and 256 px frames. Use it for the MSI 'Icon' table, Start Menu shortcut and desktop shortcut. Keep the ICO's identifier short and extension-matched, for example 'WinIcons.ico'.
- 'WinIcons-logo.png': the WixStdBA theme logo. Use a transparent PNG sized for the selected theme. Do not reuse the ICO as a stretched banner.
- 'WinIcons-side-logo.png': sidebar artwork for a large WixStdBA theme.
- 'license.rtf': only when using an RTF-license WixStdBA theme. Otherwise use 'LicenseUrl' and keep the repository's plain-text MIT 'LICENSE' included in the installed application or release source archive.

### WiX's supported customization points

| Concern | WiX customization point | Decision |
| --- | --- | --- |
| Setup executable and Add/Remove Programs icon | 'Bundle/@IconSourceFile' | Use 'assets/WinIcons.ico'. |
| WixStdBA branding | 'bal:WixStandardBootstrapperApplication/@LogoFile' | Use 'assets/WinIcons-logo.png'. |
| Large-theme sidebar branding | 'LogoSideFile' | Use only if a large WixStdBA theme needs it. |
| Standard setup flow | 'Theme', 'ShowVersion', 'LicenseUrl' or 'LicenseFile', 'LocalizationFile', 'LaunchTarget' | Use the standard WixStdBA attributes; launch the installed app through 'LaunchTarget'. |
| Start Menu and desktop shortcuts | 'Icon/@SourceFile' plus 'Shortcut/@Icon' | Use the multi-resolution 'WinIcons.ico'. |
| Installer strings | 'en-us.wxl' | Keep display text localized here. |
| Custom bootstrapper code | Custom theme XML or custom BA | Do not add this for the first release. |
| Windows chrome or launch custom actions | Custom caption controls or custom action | Do not use these; WixStdBA already supports the required launch behavior. |

Prefer WixStdBA theme attributes and localization over replacing the bootstrapper with custom code.

### Select the WiX v7 EULA option in the build

WiX v7 requires an explicit EULA acceptance before it will build. This must be selected in the WiX project itself so local builds and CI use the same setting:

~~~
<Project Sdk="WixToolset.Sdk/7.0.1">
  <PropertyGroup>
    <AcceptEula>wix7</AcceptEula>
  </PropertyGroup>
</Project>
~~~

The complete 'packaging/WinIcons.wixproj' must contain '<AcceptEula>wix7</AcceptEula>'. Do not rely on an interactive prompt, a developer-local acceptance, or an undocumented CI environment setting.

If CI invokes WiX directly instead of through MSBuild, pass the equivalent option:

~~~
wix build -acceptEula wix7 ...
~~~


### WiX 7 source and localization syntax (release validation)

- Every generated `.wxi` must have a single `<Include xmlns="http://wixtoolset.org/schemas/v4/wxs">` root; put preprocessor processing instructions inside it. An include containing only processing instructions causes `WIX0104`, even when the calling `.wxs` has a valid `<Wix>` root.
- Localization strings use `<String Id="ProductName" Value="Win Icons" />`, never inner text (`WIX0400`). Reference them as `!(loc.ProductName)`.
- Burn conditions use `<bal:Condition Condition="..." Message="..." />`, never inner text.
- Run the YAML generator before `CoreCompile`, not before the outer `Build` target. Keep the generated include and checked-in mirror identical.
- Generate the application payload fragment in the WiX intermediate output before compiling MSI (not the Burn bundle). Every file component has an explicit stable GUID derived from its relative path and an HKCU registry key path, and every installed directory has a RemoveFolder entry. Keep ICE validation enabled.
- The release runner must stop immediately on a nonzero build exit code. A release is verified only after the MSI and Burn EXE have both been produced; never infer success from a successful app publish.

References: [WiX preprocessor](https://docs.firegiant.com/wix/tools/preprocessor/), [localization String schema](https://docs.firegiant.com/wix/schema/wxl/string/), [Burn Condition schema](https://docs.firegiant.com/wix/schema/bal/condition/), [Component schema](https://docs.firegiant.com/wix/schema/wxs/component/).

### Published-resource integrity and installed-app smoke test

Unpackaged WinUI builds can omit the app's PRI when publishing ([WindowsAppSDK issue #6720](https://github.com/microsoft/WindowsAppSDK/issues/6720)). A successful app build or MSI build does not prove the installed app launches. Win Icons v0.9.3 reproduced this: its MSI file table omitted PRI/XBF files, and the installed application crashed in Microsoft.UI.Xaml.dll with 0xc000027b.

- Preserve the build-generated PRI, XBF and runtime XAML resources in the publish directory at their original relative paths. The Desktop project enforces this after Publish.
- Fail packaging if the application's own WinIcons.pri or resources.pri is missing.
- On the Windows release runner, install the exact generated MSI silently, validate the installed resource index and runtimeconfig, launch its installed executable, wait for a real Win Icons window and confirm the process remains alive; uninstall afterward.
- Only create the release after the installed-app smoke test passes. Do not use a screenshot of the development build as evidence that a released MSI works.

## Consequences

- Product metadata and release paths cannot silently drift between MSI, bundle and CI because YAML owns them
- CI requires PowerShell and a Windows validation runner for publish-output harvesting and ICE validation
- A fixed per-user MSI avoids UAC and writes only to user-owned locations
- Generated component authoring is more deliberate than a wildcard 'Files' element but it is the supported route for a fixed per-user package
- WiXStdBA gives a conventional customizable setup experience without maintaining custom bootstrapper code

## References

- [WiX MSBuild](https://docs.firegiant.com/wix/tools/msbuild/)
- [WiX v7 release notes](https://docs.firegiant.com/wix/whatsnew/releasenotes/)
- [Open Source Maintenance Fee](https://docs.firegiant.com/wix/osmf/)
- [Open Source Maintenance Fee FAQ](https://docs.firegiant.com/wix/osmf/faq/)
- [Package element](https://docs.firegiant.com/wix/schema/wxs/package/)
- [Package scope values](https://docs.firegiant.com/wix/schema/wxs/packagescopetype/)
- [Files element and per-user warning](https://docs.firegiant.com/wix/schema/wxs/files/)
- [Preprocessor and include files](https://docs.firegiant.com/wix/tools/preprocessor/)
- [WixStandardBootstrapperApplication](https://docs.firegiant.com/wix/tools/burn/wixstdba/)
- [WixStandardBootstrapperApplication element](https://docs.firegiant.com/wix/schema/bal/wixstandardbootstrapperapplication/)
- [Bundle element](https://docs.firegiant.com/wix/schema/wxs/bundle/)
- [Icon element](https://docs.firegiant.com/wix/schema/wxs/icon/)
- [Shortcut element](https://docs.firegiant.com/wix/schema/wxs/shortcut/)
