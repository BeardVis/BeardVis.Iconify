; Shipped analyzer releases
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 0.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
ICONIFY001 | BeardVis.Iconify | Error | Icon set cannot be read
ICONIFY002 | BeardVis.Iconify | Warning | No icons included
ICONIFY003 | BeardVis.Iconify | Warning | Icon pattern matches nothing
ICONIFY004 | BeardVis.Iconify | Warning | Icon asked for by name cannot be drawn
ICONIFY005 | BeardVis.Iconify | Info | Icons matched by a wildcard cannot be drawn
ICONIFY006 | BeardVis.Iconify | Warning | Icon set licence restricts use
ICONIFY007 | BeardVis.Iconify | Error | Full mode without BeardVis.Iconify.Core
ICONIFY008 | BeardVis.Iconify | Warning | Icon set referenced twice
ICONIFY009 | BeardVis.Iconify | Warning | Unknown setting value
