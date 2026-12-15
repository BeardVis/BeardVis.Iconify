using System.Globalization;
using Microsoft.CodeAnalysis;
using static BeardVis.Iconify.Generator.Tests.GeneratorHarness;

namespace BeardVis.Iconify.Generator.Tests;

public sealed class IconifyGeneratorTests
{
    private static readonly SetInput Fluent = new("fluent.json", SampleSet);

    // Stands in for Avalonia, so these tests need no Avalonia reference: the generator looks the type up by name.
    private const string AvaloniaXmlnsAttribute = """
        namespace Avalonia.Metadata
        {
            [System.AttributeUsage(System.AttributeTargets.Assembly, AllowMultiple = true)]
            public sealed class XmlnsDefinitionAttribute : System.Attribute
            {
                public XmlnsDefinitionAttribute(string xmlNamespace, string clrNamespace) { }
            }
        }
        """;

    private static Dictionary<string, string> Props(string icons, string? exclude = null)
    {
        var props = new Dictionary<string, string> { ["RootNamespace"] = "TestApp", ["IconifyIconsList"] = icons };
        if (exclude is not null)
        {
            props["IconifyExcludeIconsList"] = exclude;
        }

        return props;
    }

    [Fact]
    public void FullMode_IconsCanBeLookedUpAtRuntime()
    {
        var run = Run(Props("fluent:*-20-regular"), [Fluent]);

        Assert.Empty(run.CompileErrors);
        var source = run.LoadIconSource("TestApp.Icons");

        Assert.True(source.TryGetIcon("fluent:add-20-regular", out var add));
        Assert.Equal("fluent:add-20-regular", add.Key);
        Assert.Single(add.Paths);
        Assert.StartsWith("M10 2.5a.5.5 0 0 1 .5.5", add.Paths[0], StringComparison.Ordinal);
        Assert.Equal((0d, 0d, 20d, 20d), (add.Left, add.Top, add.Width, add.Height));
        Assert.Equal(IconifyFillRule.NonZero, add.FillRule);

        Assert.True(source.TryGetIcon("fluent:archive-clock-20-regular", out var archiveClock));
        Assert.Equal(3, archiveClock.Paths.Count);

        Assert.False(source.TryGetIcon("fluent:add-20-filled", out _));
        Assert.False(source.TryGetIcon("fluent:unknown-20-regular", out _));
    }

    [Fact]
    public void Alias_DrawsItsTargetUnderItsOwnKey()
    {
        var run = Run(Props("fluent:app-span-20-regular"), [Fluent]);
        var source = run.LoadIconSource("TestApp.Icons");

        Assert.True(source.TryGetIcon("fluent:app-span-20-regular", out var alias));
        Assert.Equal("fluent:app-span-20-regular", alias.Key);
        Assert.Contains("phone-span-out", run.Source("Fluent.g.cs"), StringComparison.Ordinal);
        Assert.Equal(["fluent:app-span-20-regular"], source.Keys);
    }

    [Fact]
    public void Constants_AreNamedFromTheIconNames()
    {
        var run = Run(Props("fluent:add-20-regular;fluent:battery-full-20-regular"), [Fluent]);
        var constants = run.Source("Fluent.g.cs")!;

        Assert.Contains("internal static partial class Fluent", constants, StringComparison.Ordinal);
        Assert.Contains("public const string Add20Regular = \"fluent:add-20-regular\";", constants, StringComparison.Ordinal);
        // Hidden icons were removed from the set; they stay usable but out of completion lists.
        Assert.Matches(@"EditorBrowsableState\.Never\)\]\s+public const string BatteryFull20Regular", constants);
        Assert.Contains("\"fluent:add-20-regular\"", run.Source("IconifyKeys.g.cs"), StringComparison.Ordinal);
    }

    [Fact]
    public void WithAvalonia_TheGeneratedNamespaceIsMappedIntoThePackageXmlns()
    {
        var run = Run(Props("fluent:add-20-regular"), [Fluent], extraSource: AvaloniaXmlnsAttribute);

        Assert.Empty(run.CompileErrors);
        Assert.Contains(
            "[assembly: global::Avalonia.Metadata.XmlnsDefinition(\"https://github.com/BeardVis/BeardVis.Iconify\", \"TestApp.Icons\")]",
            run.Source("IconifyXmlns.g.cs"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void XmlnsSetting_ChoosesTheXmlNamespace()
    {
        var props = Props("fluent:add-20-regular");
        props["IconifyXmlns"] = "https://github.com/avaloniaui";

        var run = Run(props, [Fluent], extraSource: AvaloniaXmlnsAttribute);

        Assert.Contains("XmlnsDefinition(\"https://github.com/avaloniaui\", \"TestApp.Icons\")", run.Source("IconifyXmlns.g.cs"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "false")]
    [InlineData(false, null)]
    public void XmlnsMapping_IsLeftOutWhenTurnedOffOrWithoutAvalonia(bool avalonia, string? setting)
    {
        var props = Props("fluent:add-20-regular");
        if (setting is not null)
        {
            props["IconifyXmlnsDefinition"] = setting;
        }

        var run = Run(props, [Fluent], extraSource: avalonia ? AvaloniaXmlnsAttribute : null);

        Assert.Empty(run.CompileErrors);
        Assert.NotNull(run.Source("Fluent.g.cs"));
        Assert.Null(run.Source("IconifyXmlns.g.cs"));
    }

    [Fact]
    public void NamespaceAndAccessibility_FollowTheSettings()
    {
        var props = Props("fluent:add-20-regular");
        props["IconifyNamespace"] = "Shared.Glyphs";
        props["IconifyAccessibility"] = "public";

        var run = Run(props, [Fluent]);

        var constants = run.Source("Fluent.g.cs")!;
        Assert.Contains("namespace Shared.Glyphs", constants, StringComparison.Ordinal);
        Assert.Contains("public static partial class Fluent", constants, StringComparison.Ordinal);
        Assert.Empty(run.CompileErrors);
    }

    [Fact]
    public void ExcludePatterns_LeaveIconsOut()
    {
        var run = Run(Props("fluent:add-*", exclude: "fluent:*-filled"), [Fluent]);
        var constants = run.Source("Fluent.g.cs")!;

        Assert.Contains("Add20Regular", constants, StringComparison.Ordinal);
        Assert.DoesNotContain("Add20Filled", constants, StringComparison.Ordinal);
    }

    [Fact]
    public void WithoutCore_OnlyConstantsAreGenerated()
    {
        var run = Run(Props("fluent:add-20-regular"), [Fluent], referenceCore: false);

        Assert.NotNull(run.Source("Fluent.g.cs"));
        Assert.NotNull(run.Source("IconifyKeys.g.cs"));
        Assert.Null(run.Source("IconifyIconSource.g.cs"));
        Assert.Empty(run.CompileErrors);
        Assert.Empty(run.Diagnostics);
    }

    [Fact]
    public void FullModeWithoutCore_IsAnError()
    {
        var props = Props("fluent:add-20-regular");
        props["IconifyMode"] = "Full";

        var run = Run(props, [Fluent], referenceCore: false);

        Assert.Contains(run.Diagnostics, d => d.Id == "ICONIFY007" && d.Severity == DiagnosticSeverity.Error);
        Assert.Null(run.Source("IconifyIconSource.g.cs"));
    }

    [Fact]
    public void IconAskedForByName_ThatCannotBeDrawn_IsAWarning()
    {
        var run = Run(Props("fluent:flag-pride-20-filled"), [Fluent]);

        var warning = Assert.Single(run.Diagnostics, d => d.Id == "ICONIFY004");
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Contains("own colours", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void IconsMatchedByAWildcard_ThatCannotBeDrawn_AreSummarisedAsInfo()
    {
        var run = Run(Props("fluent:*"), [Fluent]);

        Assert.DoesNotContain(run.Diagnostics, d => d.Id == "ICONIFY004");
        var info = Assert.Single(run.Diagnostics, d => d.Id == "ICONIFY005");
        Assert.Equal(DiagnosticSeverity.Info, info.Severity);
        Assert.Contains("fluent:flag-pride-20-filled", info.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        Assert.Empty(run.CompileErrors);
    }

    [Fact]
    public void PatternThatMatchesNothing_IsAWarning()
    {
        var run = Run(Props("fluent:add-20-regular;fluent:no-such-icon"), [Fluent]);

        var warning = Assert.Single(run.Diagnostics, d => d.Id == "ICONIFY003");
        Assert.Contains("fluent:no-such-icon", warning.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void SetsWithoutIconifyIcons_AreAWarning()
    {
        var run = Run(new Dictionary<string, string> { ["RootNamespace"] = "TestApp" }, [Fluent]);

        Assert.Contains(run.Diagnostics, d => d.Id == "ICONIFY002");
        Assert.Empty(run.Result.GeneratedTrees);
    }

    [Theory]
    [InlineData("CC-BY-NC-4.0", true)]
    [InlineData("GPL-3.0", true)]
    [InlineData("MIT", false)]
    [InlineData("Apache-2.0", false)]
    public void RestrictiveLicences_AreAWarning(string license, bool warned)
    {
        var run = Run(Props("fluent:add-20-regular"), [Fluent with { License = license }]);

        Assert.Equal(warned, run.Diagnostics.Any(d => d.Id == "ICONIFY006"));
    }

    [Fact]
    public void UnreadableSet_IsAnError()
    {
        var run = Run(Props("fluent:*"), [new SetInput("broken.json", "{ \"icons\": ")]);

        var error = Assert.Single(run.Diagnostics, d => d.Id == "ICONIFY001");
        Assert.Contains("broken.json", error.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void ShapesAreConvertedToPaths()
    {
        const string set = """
            {
              "prefix": "shapes",
              "width": 24,
              "height": 24,
              "icons": {
                "dot": { "body": "<circle cx=\"12\" cy=\"12\" r=\"4\" fill=\"currentColor\"/>" },
                "card": { "body": "<rect x=\"2\" y=\"4\" width=\"20\" height=\"16\" rx=\"2\"/>" },
                "hole": { "body": "<path fill-rule=\"evenodd\" d=\"M0 0h24v24H0zM6 6h12v12H6z\"/>" },
                "outline": { "body": "<path fill=\"none\" stroke=\"currentColor\" d=\"M0 0h24\"/>" }
              }
            }
            """;

        var run = Run(Props("shapes:*"), [new SetInput("shapes.json", set)]);
        var source = run.LoadIconSource("TestApp.Icons");

        Assert.True(source.TryGetIcon("shapes:dot", out var dot));
        Assert.Equal("M8 12a4 4 0 1 0 8 0a4 4 0 1 0 -8 0z", Assert.Single(dot.Paths));
        Assert.Equal(24, dot.Width);
        Assert.True(source.TryGetIcon("shapes:card", out var card));
        Assert.StartsWith("M4 4h16a2 2 0 0 1 2 2v12", Assert.Single(card.Paths), StringComparison.Ordinal);
        Assert.True(source.TryGetIcon("shapes:hole", out var hole));
        Assert.Equal(IconifyFillRule.EvenOdd, hole.FillRule);
        Assert.False(source.TryGetIcon("shapes:outline", out _));
        Assert.Contains("strokes", Assert.Single(run.Diagnostics, d => d.Id == "ICONIFY005").GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("add-20-regular", "Add20Regular")]
    [InlineData("3d-printer", "_3dPrinter")]
    [InlineData("material-symbols", "MaterialSymbols")]
    [InlineData("arrow_left", "ArrowLeft")]
    public void Identifier_IsPascalCase(string name, string expected) =>
        Assert.Equal(expected, Emitter.Identifier(name));
}
