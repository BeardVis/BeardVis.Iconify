using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace BeardVis.Iconify.Generator;

[Generator(LanguageNames.CSharp)]
public sealed class IconifyGenerator : IIncrementalGenerator
{
    private const string CoreSourceType = "BeardVis.Iconify.IconifyPackedIconSource";
    private const string XmlnsDefinitionType = "Avalonia.Metadata.XmlnsDefinitionAttribute";

    // NC as a word of its own, so NCSA is not taken for it, or written out; GPL also as LGPL, AGPL and GPLv3.
    private static readonly Regex RestrictiveLicense = new(
        @"(?<![a-z])NC(?![a-z])|non[\s-]?commercial|GPL",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var setFiles = context.AdditionalTextsProvider
            .Combine(context.AnalyzerConfigOptionsProvider)
            .Select(static (pair, _) =>
            {
                var options = pair.Right.GetOptions(pair.Left);
                var isSet = options.TryGetValue("build_metadata.AdditionalFiles.IconifySet", out var flag)
                    && string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);
                options.TryGetValue("build_metadata.AdditionalFiles.IconifyLicense", out var license);
                return new SetFile(pair.Left, isSet, string.IsNullOrWhiteSpace(license) ? null : license!.Trim());
            })
            .Where(static file => file.IsSet)
            .Select(static (file, cancellationToken) => ReadSet(file, cancellationToken));

        var settings = context.AnalyzerConfigOptionsProvider.Select(static (provider, _) => Settings.Read(provider.GlobalOptions));

        var target = context.CompilationProvider.Select(static (compilation, _) =>
            new Target(
                compilation.AssemblyName ?? "Generated",
                compilation.GetTypeByMetadataName(CoreSourceType) is not null,
                compilation.GetTypeByMetadataName(XmlnsDefinitionType) is not null));

        var input = setFiles.Collect().Combine(settings).Combine(target);
        context.RegisterSourceOutput(input, static (production, data) =>
            Generate(production, data.Left.Left, data.Left.Right, data.Right));
    }

    private static object ReadSet(SetFile file, CancellationToken cancellationToken)
    {
        var text = file.Text.GetText(cancellationToken);
        if (text is null)
        {
            return new IconSetError(file.Text.Path, "the file cannot be opened");
        }

        try
        {
            return IconSet.Parse(file.Text.Path, text.ToString(), file.License);
        }
        catch (FormatException exception)
        {
            return new IconSetError(file.Text.Path, exception.Message);
        }
    }

    private static void Generate(SourceProductionContext production, ImmutableArray<object> files, Settings settings, Target target)
    {
        foreach (var problem in settings.Problems)
        {
            production.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnknownSetting, Location.None, problem.Name, problem.Value, problem.Allowed));
        }

        var sets = new List<IconSet>();
        foreach (var file in files)
        {
            if (file is IconSetError error)
            {
                production.ReportDiagnostic(Diagnostic.Create(Diagnostics.UnreadableSet, Location.None, error.Path, error.Message));
                continue;
            }

            var set = (IconSet)file;
            var earlier = sets.FirstOrDefault(s => s.Prefix == set.Prefix);
            if (earlier is not null)
            {
                production.ReportDiagnostic(Diagnostic.Create(Diagnostics.DuplicatePrefix, Location.None, set.Prefix, earlier.Path, set.Path));
                continue;
            }

            sets.Add(set);
        }

        var full = settings.Mode switch
        {
            Settings.FullMode => true,
            Settings.ConstantsOnlyMode => false,
            _ => target.HasCore,
        };

        if (full && !target.HasCore)
        {
            production.ReportDiagnostic(Diagnostic.Create(Diagnostics.FullModeWithoutCore, Location.None));
            full = false;
        }

        if (sets.Count == 0)
        {
            return;
        }

        var includes = IconPattern.ParseList(settings.Include);
        if (includes.Count == 0)
        {
            production.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.NothingIncluded, Location.None, string.Join(", ", sets.Select(s => s.Prefix)), sets[0].Prefix));
            return;
        }

        var selection = IconSelection.Select(sets, includes, IconPattern.ParseList(settings.Exclude), production.CancellationToken);
        Report(production, selection, sets);

        var ns = settings.Namespace ?? (settings.RootNamespace ?? target.AssemblyName) + ".Icons";
        var emitter = new Emitter(ns, settings.Accessibility);
        foreach (var set in selection.Sets)
        {
            production.AddSource(emitter.SetClassName(set.Set) + ".g.cs", SourceText.From(emitter.SetClass(set), System.Text.Encoding.UTF8));
        }

        production.AddSource("IconifyKeys.g.cs", SourceText.From(emitter.Keys(selection), System.Text.Encoding.UTF8));
        if (full)
        {
            production.AddSource("IconifyIconSource.g.cs", SourceText.From(emitter.IconSource(selection), System.Text.Encoding.UTF8));
        }

        if (settings.XmlnsDefinition && target.HasAvaloniaXmlns)
        {
            production.AddSource("IconifyXmlns.g.cs", SourceText.From(Emitter.XmlnsDefinition(settings.Xmlns, ns), System.Text.Encoding.UTF8));
        }
    }

    private static void Report(SourceProductionContext production, IconSelection selection, IReadOnlyList<IconSet> sets)
    {
        var prefixes = string.Join(", ", sets.Select(s => s.Prefix));
        foreach (var pattern in selection.UnmatchedPatterns)
        {
            production.ReportDiagnostic(Diagnostic.Create(Diagnostics.PatternMatchesNothing, Location.None, pattern, prefixes));
        }

        foreach (var leftOut in selection.LeftOut.Where(l => l.AskedByName))
        {
            production.ReportDiagnostic(Diagnostic.Create(Diagnostics.IconLeftOut, Location.None, leftOut.Key, leftOut.Problem));
        }

        foreach (var group in selection.LeftOut.Where(l => !l.AskedByName).GroupBy(l => l.Prefix))
        {
            var examples = string.Join(", ", group.Take(5).Select(l => l.Key + " (" + l.Problem + ")"));
            production.ReportDiagnostic(Diagnostic.Create(Diagnostics.IconsLeftOut, Location.None, group.Count(), group.Key, examples));
        }

        foreach (var set in selection.Sets)
        {
            var license = set.Set.License;
            if (license is not null && RestrictiveLicense.IsMatch(license))
            {
                production.ReportDiagnostic(Diagnostic.Create(Diagnostics.RestrictiveLicense, Location.None, set.Set.Prefix, license));
            }
        }
    }

    private sealed class SetFile : IEquatable<SetFile>
    {
        public SetFile(AdditionalText text, bool isSet, string? license)
        {
            Text = text;
            IsSet = isSet;
            License = license;
        }

        public AdditionalText Text { get; }

        public bool IsSet { get; }

        public string? License { get; }

        public bool Equals(SetFile? other) =>
            other is not null && ReferenceEquals(Text, other.Text) && IsSet == other.IsSet && License == other.License;

        public override bool Equals(object? obj) => Equals(obj as SetFile);

        public override int GetHashCode() => Text.GetHashCode();
    }

    private sealed class Target : IEquatable<Target>
    {
        public Target(string assemblyName, bool hasCore, bool hasAvaloniaXmlns)
        {
            AssemblyName = assemblyName;
            HasCore = hasCore;
            HasAvaloniaXmlns = hasAvaloniaXmlns;
        }

        public string AssemblyName { get; }

        public bool HasCore { get; }

        /// <summary>Whether the project references Avalonia, whose XAML compiler reads <c>XmlnsDefinition</c>.</summary>
        public bool HasAvaloniaXmlns { get; }

        public bool Equals(Target? other) =>
            other is not null && AssemblyName == other.AssemblyName && HasCore == other.HasCore && HasAvaloniaXmlns == other.HasAvaloniaXmlns;

        public override bool Equals(object? obj) => Equals(obj as Target);

        public override int GetHashCode() => AssemblyName.GetHashCode() ^ (HasCore ? 1 : 0) ^ (HasAvaloniaXmlns ? 2 : 0);
    }
}

internal sealed class Settings : IEquatable<Settings>
{
    public const string FullMode = "Full";
    public const string ConstantsOnlyMode = "ConstantsOnly";
    public const string DefaultXmlns = "https://github.com/BeardVis/BeardVis.Iconify";

    private Settings(
        string? include,
        string? exclude,
        string? mode,
        string? ns,
        string? rootNamespace,
        bool isPublic,
        bool xmlnsDefinition,
        string xmlns,
        IReadOnlyList<SettingProblem> problems)
    {
        Include = include;
        Exclude = exclude;
        Mode = mode;
        Namespace = ns;
        RootNamespace = rootNamespace;
        Accessibility = isPublic ? "public" : "internal";
        XmlnsDefinition = xmlnsDefinition;
        Xmlns = xmlns;
        Problems = problems;
    }

    public string? Include { get; }

    public string? Exclude { get; }

    /// <summary><see cref="FullMode"/>, <see cref="ConstantsOnlyMode"/>, or null to decide by whether Core is referenced.</summary>
    public string? Mode { get; }

    public string? Namespace { get; }

    public string? RootNamespace { get; }

    public string Accessibility { get; }

    /// <summary>Whether to map the generated namespace into <see cref="Xmlns"/> for Avalonia XAML.</summary>
    public bool XmlnsDefinition { get; }

    public string Xmlns { get; }

    public IReadOnlyList<SettingProblem> Problems { get; }

    public static Settings Read(AnalyzerConfigOptions options)
    {
        string? Get(string name) =>
            options.TryGetValue("build_property." + name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

        var problems = new List<SettingProblem>();
        var mode = Get("IconifyMode");
        if (mode is not null)
        {
            if (string.Equals(mode, FullMode, StringComparison.OrdinalIgnoreCase))
            {
                mode = FullMode;
            }
            else if (string.Equals(mode, ConstantsOnlyMode, StringComparison.OrdinalIgnoreCase))
            {
                mode = ConstantsOnlyMode;
            }
            else
            {
                problems.Add(new SettingProblem("IconifyMode", mode, "Full, ConstantsOnly"));
                mode = null;
            }
        }

        var accessibility = Get("IconifyAccessibility");
        var isPublic = string.Equals(accessibility, "public", StringComparison.OrdinalIgnoreCase);
        if (accessibility is not null && !isPublic && !string.Equals(accessibility, "internal", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(new SettingProblem("IconifyAccessibility", accessibility, "public, internal"));
        }

        var xmlnsDefinition = Get("IconifyXmlnsDefinition");
        var mapsXmlns = xmlnsDefinition is null || string.Equals(xmlnsDefinition, "true", StringComparison.OrdinalIgnoreCase);
        if (xmlnsDefinition is not null && !mapsXmlns && !string.Equals(xmlnsDefinition, "false", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(new SettingProblem("IconifyXmlnsDefinition", xmlnsDefinition, "true, false"));
            mapsXmlns = true;
        }

        return new Settings(
            Get("IconifyIconsList"),
            Get("IconifyExcludeIconsList"),
            mode,
            Get("IconifyNamespace"),
            Get("RootNamespace"),
            isPublic,
            mapsXmlns,
            Get("IconifyXmlns") ?? DefaultXmlns,
            problems);
    }

    public bool Equals(Settings? other) =>
        other is not null
        && Include == other.Include
        && Exclude == other.Exclude
        && Mode == other.Mode
        && Namespace == other.Namespace
        && RootNamespace == other.RootNamespace
        && Accessibility == other.Accessibility
        && XmlnsDefinition == other.XmlnsDefinition
        && Xmlns == other.Xmlns
        && Problems.SequenceEqual(other.Problems);

    public override bool Equals(object? obj) => Equals(obj as Settings);

    public override int GetHashCode() => (Include ?? string.Empty).GetHashCode();
}

internal sealed class SettingProblem : IEquatable<SettingProblem>
{
    public SettingProblem(string name, string value, string allowed)
    {
        Name = name;
        Value = value;
        Allowed = allowed;
    }

    public string Name { get; }

    public string Value { get; }

    public string Allowed { get; }

    public bool Equals(SettingProblem? other) => other is not null && Name == other.Name && Value == other.Value;

    public override bool Equals(object? obj) => Equals(obj as SettingProblem);

    public override int GetHashCode() => Name.GetHashCode();
}
