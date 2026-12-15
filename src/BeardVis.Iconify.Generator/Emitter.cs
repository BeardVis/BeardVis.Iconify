using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace BeardVis.Iconify.Generator;

/// <summary>Writes the generated C#. Constants and keys compile on any C# version; the icon data needs C# 11 and .NET 8.</summary>
internal sealed class Emitter
{
    private static readonly string GeneratorVersion = typeof(Emitter).Assembly.GetName().Version?.ToString() ?? "1.0.0.0";

    private readonly string _namespace;
    private readonly string _accessibility;
    private readonly Dictionary<IconSet, string> _classNames = new();
    private readonly HashSet<string> _usedClassNames = new(StringComparer.Ordinal) { "IconifyKeys", "IconifyIconSource" };

    public Emitter(string ns, string accessibility)
    {
        _namespace = ns;
        _accessibility = accessibility;
    }

    public string SetClassName(IconSet set)
    {
        if (!_classNames.TryGetValue(set, out var name))
        {
            name = Unique(Identifier(set.Prefix), _usedClassNames);
            _classNames.Add(set, name);
        }

        return name;
    }

    public string SetClass(SelectedSet selected)
    {
        var className = SetClassName(selected.Set);
        var builder = Start();
        var title = selected.Set.Name is null
            ? "the <c>" + Xml(selected.Set.Prefix) + "</c> icon set"
            : Xml(selected.Set.Name) + " (<c>" + Xml(selected.Set.Prefix) + "</c>)";
        builder.Append("    /// <summary>Keys of the icons this project includes from ").Append(title).AppendLine(".</summary>");
        AppendGeneratedCode(builder);
        builder.Append("    ").Append(_accessibility).Append(" static partial class ").AppendLine(className);
        builder.AppendLine("    {");

        var used = new HashSet<string>(StringComparer.Ordinal) { className };
        foreach (var key in selected.Keys)
        {
            var member = Unique(Identifier(key.Name), used);
            builder.Append("        /// <summary><c>").Append(Xml(key.Key)).Append("</c>");
            if (key.AliasOf is not null)
            {
                builder.Append(", another name of <c>").Append(Xml(selected.Set.Prefix + ":" + key.AliasOf)).Append("</c>");
            }

            if (key.Hidden)
            {
                builder.Append("; no longer shown in the set, kept so existing uses still work");
            }

            builder.AppendLine(".</summary>");
            if (key.Hidden)
            {
                builder.AppendLine("        [global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
            }

            builder.Append("        public const string ").Append(member).Append(" = ").Append(Literal(key.Key)).AppendLine(";");
        }

        builder.AppendLine("    }");
        return End(builder);
    }

    public string Keys(IconSelection selection)
    {
        var builder = Start();
        builder.AppendLine("    /// <summary>Every icon key this project includes, aliases and hidden names too.</summary>");
        AppendGeneratedCode(builder);
        builder.Append("    ").Append(_accessibility).AppendLine(" static partial class IconifyKeys");
        builder.AppendLine("    {");
        builder.AppendLine("        internal static readonly string[] Names = new string[]");
        builder.AppendLine("        {");
        foreach (var key in selection.AllKeys)
        {
            builder.Append("            ").Append(Literal(key.Key)).AppendLine(",");
        }

        builder.AppendLine("        };");
        builder.AppendLine();
        builder.AppendLine("        private static global::System.Collections.Generic.HashSet<string> s_set;");
        builder.AppendLine();
        builder.AppendLine("        /// <summary>Every included key, in order.</summary>");
        builder.AppendLine("        public static global::System.Collections.Generic.IReadOnlyList<string> All { get; } = new global::System.Collections.ObjectModel.ReadOnlyCollection<string>(Names);");
        builder.AppendLine();
        builder.AppendLine("        /// <summary>Tells whether this project includes the icon with the key, compared exactly.</summary>");
        builder.AppendLine("        public static bool Contains(string key)");
        builder.AppendLine("        {");
        builder.AppendLine("            var set = s_set;");
        builder.AppendLine("            if (set == null)");
        builder.AppendLine("            {");
        builder.AppendLine("                set = new global::System.Collections.Generic.HashSet<string>(Names, global::System.StringComparer.Ordinal);");
        builder.AppendLine("                s_set = set;");
        builder.AppendLine("            }");
        builder.AppendLine();
        builder.AppendLine("            return key != null && set.Contains(key);");
        builder.AppendLine("        }");
        builder.AppendLine("    }");
        return End(builder);
    }

    public string IconSource(IconSelection selection)
    {
        var builder = Start();
        builder.AppendLine("    /// <summary>The icon data of this project, registered with <see cref=\"global::BeardVis.Iconify.IconifyRegistry\"/> when the assembly loads.</summary>");
        AppendGeneratedCode(builder);
        builder.AppendLine("    internal sealed class IconifyIconSource : global::BeardVis.Iconify.IconifyPackedIconSource");
        builder.AppendLine("    {");
        builder.AppendLine("        /// <summary>The single instance, already registered.</summary>");
        builder.AppendLine("        public static readonly IconifyIconSource Instance = new IconifyIconSource();");
        builder.AppendLine();
        builder.AppendLine("        private IconifyIconSource()");
        builder.AppendLine("        {");
        builder.AppendLine("        }");
        builder.AppendLine();
        builder.AppendLine("        [global::System.Runtime.CompilerServices.ModuleInitializer]");
        builder.AppendLine("        internal static void Register() => global::BeardVis.Iconify.IconifyRegistry.Register(Instance);");
        builder.AppendLine();
        builder.AppendLine("        protected override string[] KeyNames => IconifyKeys.Names;");
        builder.AppendLine();

        var data = new StringBuilder();
        var starts = new List<int>();
        var offset = 0;
        foreach (var entry in selection.Entries)
        {
            starts.Add(offset);
            var text = string.Join("|", entry.Converted.Paths);
            data.Append(text);
            offset += Encoding.UTF8.GetByteCount(text);
        }

        starts.Add(offset);
        builder.Append("        protected override global::System.ReadOnlySpan<byte> PathData => ").Append(Literal(data.ToString())).AppendLine("u8;");
        builder.AppendLine();
        AppendArray(builder, "int", "EntryStarts", starts.Select(s => s.ToString(CultureInfo.InvariantCulture)));
        AppendArray(
            builder,
            "float",
            "EntryBoxes",
            selection.Entries.SelectMany(e => new[] { e.Icon.Left, e.Icon.Top, e.Icon.Width, e.Icon.Height })
                .Select(v => ((float)v).ToString("R", CultureInfo.InvariantCulture) + "f"));
        AppendArray(
            builder,
            "byte",
            "EntryFlags",
            selection.Entries.Select(e => e.Converted.EvenOdd ? "1" : "0"));
        AppendArray(
            builder,
            "int",
            "KeyEntries",
            selection.AllKeys.Select(k => k.Entry.Index.ToString(CultureInfo.InvariantCulture)));
        builder.AppendLine("    }");
        return End(builder);
    }

    private static void AppendArray(StringBuilder builder, string type, string name, IEnumerable<string> values)
    {
        builder.Append("        protected override global::System.ReadOnlySpan<").Append(type).Append("> ").Append(name)
            .Append(" => new ").Append(type).AppendLine("[]");
        builder.AppendLine("        {");
        var line = 0;
        builder.Append("            ");
        foreach (var value in values)
        {
            if (line == 32)
            {
                builder.AppendLine();
                builder.Append("            ");
                line = 0;
            }

            builder.Append(value).Append(", ");
            line++;
        }

        builder.AppendLine();
        builder.AppendLine("        };");
        builder.AppendLine();
    }

    /// <summary>Maps the generated namespace into an XML namespace, so Avalonia XAML reaches it without a <c>using:</c> prefix.</summary>
    public static string XmlnsDefinition(string xmlns, string ns)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("// Generated by BeardVis.Iconify.Generator; turn it off with <IconifyXmlnsDefinition>false</IconifyXmlnsDefinition>.");
        builder.AppendLine("#pragma warning disable");
        builder.AppendLine();
        builder.Append("[assembly: global::Avalonia.Metadata.XmlnsDefinition(").Append(Literal(xmlns)).Append(", ").Append(Literal(ns)).AppendLine(")]");
        return builder.ToString();
    }

    private StringBuilder Start()
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated/>");
        builder.AppendLine("// Generated by BeardVis.Iconify.Generator from the project's IconifyIcons setting.");
        builder.AppendLine("#pragma warning disable");
        builder.AppendLine("#nullable disable");
        builder.AppendLine();
        builder.Append("namespace ").AppendLine(_namespace);
        builder.AppendLine("{");
        return builder;
    }

    private static string End(StringBuilder builder)
    {
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static void AppendGeneratedCode(StringBuilder builder) =>
        builder.Append("    [global::System.CodeDom.Compiler.GeneratedCode(\"BeardVis.Iconify.Generator\", \"")
            .Append(GeneratorVersion)
            .AppendLine("\")]");

    /// <summary>A C# identifier from an icon or set name: <c>add-20-regular</c> becomes <c>Add20Regular</c>.</summary>
    internal static string Identifier(string name)
    {
        var builder = new StringBuilder(name.Length);
        var upper = true;
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c) && c < 128)
            {
                builder.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }
            else
            {
                upper = true;
            }
        }

        if (builder.Length == 0 || char.IsDigit(builder[0]))
        {
            builder.Insert(0, '_');
        }

        return builder.ToString();
    }

    private static string Unique(string name, HashSet<string> used)
    {
        var candidate = name;
        for (var i = 2; !used.Add(candidate); i++)
        {
            candidate = name + "_" + i.ToString(CultureInfo.InvariantCulture);
        }

        return candidate;
    }

    private static string Literal(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        foreach (var c in value)
        {
            if (c == '"' || c == '\\')
            {
                builder.Append('\\').Append(c);
            }
            else if (c < 0x20 || c > 0x7E)
            {
                builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            }
            else
            {
                builder.Append(c);
            }
        }

        builder.Append('"');
        return builder.ToString();
    }

    private static string Xml(string value) =>
        value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
