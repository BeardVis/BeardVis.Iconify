# BeardVis.Iconify

[![Build](https://img.shields.io/github/actions/workflow/status/BeardVis/BeardVis.Iconify/publish.yml?logo=github&label=Build)](https://github.com/BeardVis/BeardVis.Iconify/actions/workflows/publish.yml)
[![Release](https://img.shields.io/github/v/tag/BeardVis/BeardVis.Iconify?logo=github&label=release&sort=semver)](https://github.com/BeardVis/BeardVis.Iconify/tags)
[![License](https://img.shields.io/github/license/BeardVis/BeardVis.Iconify?label=license)](https://github.com/BeardVis/BeardVis.Iconify/blob/main/LICENSE)

[![NuGet](https://img.shields.io/nuget/vpre/BeardVis.Iconify.Avalonia?logo=nuget&label=nuget)](https://www.nuget.org/packages/BeardVis.Iconify.Avalonia)

Use any [Iconify](https://icon-sets.iconify.design/) icon set in an Avalonia app. Choose the icons in your project
file; a source generator compiles them into your assembly with a constant per icon, so you get autocomplete in C# and
XAML and the icons work offline, trimmed and on WebAssembly.

| Package | What it is |
| --- | --- |
| `BeardVis.Iconify.Avalonia` | `IconifyIcon` and `IconifyPathIcon` controls and the `IconifyGeometry` markup extension. Brings in Core; a set package brings the generator. |
| `BeardVis.Iconify.Core` | Registry and lookup of icons by key. No UI dependency. |
| `BeardVis.Iconify.Generator` | The source generator. Reference it alone for constants without icon data (`ConstantsOnly`). |
| `BeardVis.Iconify.Sets.Fluent` | [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons) (MIT, Microsoft), from [`@iconify-json/fluent`](https://www.npmjs.com/package/@iconify-json/fluent). |

This project is not affiliated with Iconify. Icon sets keep their own licences.

## Use it

```xml
<ItemGroup>
  <PackageReference Include="BeardVis.Iconify.Avalonia" Version="..." />
  <PackageReference Include="BeardVis.Iconify.Sets.Fluent" Version="..." />
</ItemGroup>

<PropertyGroup>
  <!-- Icons to include: set:name patterns separated by ';', with * and ? as wildcards. -->
  <IconifyIcons>fluent:*-20-regular;fluent:*-20-filled</IconifyIcons>
</PropertyGroup>
```

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:iconify="https://github.com/BeardVis/BeardVis.Iconify">
  <StackPanel>
    <!-- Keeps the icon's box; 20x20 for fluent:*-20-*, scaled to Width/Height when set. -->
    <iconify:IconifyIcon Icon="{x:Static iconify:Fluent.Add20Regular}" />
    <iconify:IconifyIcon Icon="fluent:delete-20-regular" Fallback="fluent:question-20-regular" />

    <!-- A PathIcon: stretches the icon's paths to its size, and PathIcon styles apply to it. -->
    <iconify:IconifyPathIcon Icon="{x:Static iconify:Fluent.Add20Regular}" Fallback="fluent:question-20-regular" />

    <!-- For other controls that take a geometry. -->
    <Path Data="{iconify:IconifyGeometry fluent:add-20-regular}" Fill="Black" />
  </StackPanel>
</Window>
```

The generated constants are in the `iconify` XML namespace too, so `{x:Static iconify:Fluent.Add20Regular}` needs no
`using:` prefix. Pick `IconifyIcon` when icons of a set should line up in their designed box, with its padding;
`IconifyPathIcon` when they should fill their size, as a `PathIcon` with hand-copied path data does.

```csharp
using MyApp.Icons;

var key = Fluent.Lightbulb20Regular;            // "fluent:lightbulb-20-regular"
var known = IconifyKeys.Contains(keyFromData);  // keys you included
IconifyRegistry.TryGetIcon(key, out var icon);  // paths and box, for drawing it yourself
```

Find an icon's key on [icon-sets.iconify.design](https://icon-sets.iconify.design/fluent/): the copied name is the key.

## Settings

| Property | Default | Meaning |
| --- | --- | --- |
| `IconifyIcons` | none | Icons to include, such as `fluent:*-20-regular;fluent:add-24-filled`. Spaces and line breaks are ignored, so a long list can take one line per pattern. |
| `IconifyExcludeIcons` | none | Icons to leave out, same syntax. |
| `IconifyMode` | `Full` when Core is referenced, else `ConstantsOnly` | `Full` compiles constants and icon data; `ConstantsOnly` only constants and the key list. |
| `IconifyNamespace` | `$(RootNamespace).Icons` | Namespace of the generated classes. |
| `IconifyAccessibility` | `internal` | `public` to expose the constants to other assemblies, such as an SDK package. |
| `IconifyXmlnsDefinition` | `true` | In a project that references Avalonia, maps the generated namespace into `IconifyXmlns` for XAML. `false` to leave it out. |
| `IconifyXmlns` | `https://github.com/BeardVis/BeardVis.Iconify` | The XML namespace it is mapped into. `https://github.com/avaloniaui` makes `{x:Static Fluent.Add20Regular}` work without a prefix, at the risk of a name clash with other types there. |

The generator writes one class per set (`Fluent`), `IconifyKeys` (every included key), the `XmlnsDefinition` for
Avalonia XAML and, in `Full` mode, the icon data, which registers itself with `IconifyRegistry` when the assembly loads.

### Your own icon file

Any file in [Iconify JSON format](https://iconify.design/docs/types/iconify-json.html) works as a set. Without a set
package the project has no generator yet, so reference it too:

```xml
<PackageReference Include="BeardVis.Iconify.Generator" Version="..." />
<AdditionalFiles Include="icons/my-icons.json" IconifySet="true" IconifyLicense="MIT" />
```

## What can be drawn

Single-colour icons made of filled shapes: paths, circles, ellipses, rectangles and polygons, in groups, with one fill
rule. Icons drawn with strokes or their own colours, or that use opacity, transforms, masks, `visibility` or relative
sizes such as `50%`, are left out: a diagnostic names them (a warning when you asked for the icon by name, a message
when a wildcard matched it).

## Diagnostics

| Id | Severity | Meaning |
| --- | --- | --- |
| ICONIFY001 | Error | An icon set file cannot be read. |
| ICONIFY002 | Warning | Sets are referenced but `IconifyIcons` is empty. |
| ICONIFY003 | Warning | A pattern matches no icon. |
| ICONIFY004 | Warning | An icon asked for by name cannot be drawn. |
| ICONIFY005 | Info | Icons matched by a wildcard cannot be drawn. |
| ICONIFY006 | Warning | A set's licence restricts commercial use or is copyleft (NC, GPL). |
| ICONIFY007 | Error | `IconifyMode` is `Full` but Core is not referenced. |
| ICONIFY008 | Warning | Two sets use the same prefix. |
| ICONIFY009 | Warning | A setting has an unknown value. |

## Build this repository

```powershell
cd sets; npm ci; cd ..
dotnet build BeardVis.Iconify.slnx
dotnet test --solution BeardVis.Iconify.slnx
dotnet pack BeardVis.Iconify.slnx    # packages in artifacts/packages
dotnet run --project samples/BeardVis.Iconify.Sample
```

Set packages take their version from the npm package they repackage (`1.2.63` → `1.2.63.0`); the fourth part counts
our own repackaging. Update a set by changing its version in `sets/package.json` and running `npm install` there.

## License

BeardVis.Iconify is licensed under the [MIT License](https://github.com/BeardVis/BeardVis.Iconify/blob/main/LICENSE).

Icon sets are distributed under their own licenses, which are not changed by this project. Each set package includes
its set's license and copies it to `ThirdPartyNotices/Iconify/<prefix>.LICENSE.txt` in your build output.

| Package | Icon set license |
| --- | --- |
| `BeardVis.Iconify.Sets.Fluent` | [MIT](https://github.com/BeardVis/BeardVis.Iconify/blob/main/sets/BeardVis.Iconify.Sets.Fluent/LICENSE.txt), Copyright (c) 2020 Microsoft Corporation |
