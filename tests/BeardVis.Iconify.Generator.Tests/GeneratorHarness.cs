using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using BeardVis.Iconify;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace BeardVis.Iconify.Generator.Tests;

/// <summary>Runs the generator on an in-memory project, as the compiler does in a build.</summary>
internal static class GeneratorHarness
{
    private static readonly ImmutableArray<MetadataReference> PlatformReferences =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => !Path.GetFileName(path).StartsWith("BeardVis.", StringComparison.Ordinal))
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();

    public static string SampleSet => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "fluent-sample.json"));

    public static GeneratorRun Run(
        IReadOnlyDictionary<string, string> properties,
        IEnumerable<SetInput> sets,
        bool referenceCore = true,
        string? extraSource = null)
    {
        var references = referenceCore
            ? PlatformReferences.Add(MetadataReference.CreateFromFile(typeof(IconifyRegistry).Assembly.Location))
            : PlatformReferences;
        var parseOptions = new CSharpParseOptions(LanguageVersion.Latest);
        var sources = new List<SyntaxTree> { CSharpSyntaxTree.ParseText("namespace TestApp; internal static class Marker { }", parseOptions) };
        if (extraSource is not null)
        {
            sources.Add(CSharpSyntaxTree.ParseText(extraSource, parseOptions));
        }

        var compilation = CSharpCompilation.Create(
            "TestApp" + Guid.NewGuid().ToString("N"),
            sources,
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        var setList = sets.ToList();
        var texts = setList.Select(s => (AdditionalText)new InMemoryText(s.Path, s.Json)).ToImmutableArray();
        var options = new Options(properties, setList.ToDictionary(s => s.Path, s => s.License));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new IconifyGenerator().AsSourceGenerator()],
            texts,
            new CSharpParseOptions(LanguageVersion.Latest),
            options);

        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out _);
        return new GeneratorRun(driver.GetRunResult(), output);
    }

    internal sealed record SetInput(string Path, string Json, string? License = "MIT");

    internal sealed class GeneratorRun
    {
        public GeneratorRun(GeneratorDriverRunResult result, Compilation compilation)
        {
            Result = result;
            Compilation = compilation;
        }

        public GeneratorDriverRunResult Result { get; }

        public Compilation Compilation { get; }

        public IReadOnlyList<Diagnostic> Diagnostics => Result.Diagnostics;

        public string? Source(string hintName) =>
            Result.GeneratedTrees.FirstOrDefault(t => Path.GetFileName(t.FilePath) == hintName)?.ToString();

        public IReadOnlyList<Diagnostic> CompileErrors =>
            Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();

        /// <summary>Compiles the project and loads it, so its generated icon source can be asked for icons.</summary>
        public IIconifyIconSource LoadIconSource(string ns)
        {
            using var stream = new MemoryStream();
            var emit = Compilation.Emit(stream);
            Assert.True(emit.Success, string.Join(Environment.NewLine, emit.Diagnostics));
            stream.Position = 0;
            var assembly = new AssemblyLoadContext(null, isCollectible: true).LoadFromStream(stream);
            var type = assembly.GetType(ns + ".IconifyIconSource", throwOnError: true)!;
            var field = type.GetField("Instance", BindingFlags.Public | BindingFlags.Static)!;
            return (IIconifyIconSource)field.GetValue(null)!;
        }
    }

    private sealed class InMemoryText : AdditionalText
    {
        private readonly SourceText _text;

        public InMemoryText(string path, string text)
        {
            Path = path;
            _text = SourceText.From(text, Encoding.UTF8);
        }

        public override string Path { get; }

        public override SourceText GetText(CancellationToken cancellationToken = default) => _text;
    }

    private sealed class Options : AnalyzerConfigOptionsProvider
    {
        private readonly Dictionary<string, string?> _licenses;

        public Options(IReadOnlyDictionary<string, string> properties, Dictionary<string, string?> licenses)
        {
            GlobalOptions = new Values(properties.ToDictionary(p => "build_property." + p.Key, p => p.Value));
            _licenses = licenses;
        }

        public override AnalyzerConfigOptions GlobalOptions { get; }

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Values.Empty;

        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
        {
            var values = new Dictionary<string, string> { ["build_metadata.AdditionalFiles.IconifySet"] = "true" };
            if (_licenses.TryGetValue(textFile.Path, out var license) && license is not null)
            {
                values["build_metadata.AdditionalFiles.IconifyLicense"] = license;
            }

            return new Values(values);
        }
    }

    private sealed class Values : AnalyzerConfigOptions
    {
        public static readonly Values Empty = new(new Dictionary<string, string>());

        private readonly Dictionary<string, string> _values;

        public Values(Dictionary<string, string> values)
        {
            _values = values;
        }

        public override bool TryGetValue(string key, out string value) => _values.TryGetValue(key, out value!);
    }
}
