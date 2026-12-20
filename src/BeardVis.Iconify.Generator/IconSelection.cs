using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace BeardVis.Iconify.Generator;

/// <summary>One drawing in the generated data; several keys may share it.</summary>
internal sealed class SelectedEntry
{
    public SelectedEntry(RawIcon icon, ConvertedIcon converted)
    {
        Icon = icon;
        Converted = converted;
    }

    public RawIcon Icon { get; }

    public ConvertedIcon Converted { get; }

    /// <summary>Position in <see cref="IconSelection.Entries"/>; -1 until a key uses the entry.</summary>
    public int Index { get; set; } = -1;
}

internal sealed class SelectedKey
{
    public SelectedKey(string key, string name, SelectedEntry entry, bool hidden, string? aliasOf)
    {
        Key = key;
        Name = name;
        Entry = entry;
        Hidden = hidden;
        AliasOf = aliasOf;
    }

    public string Key { get; }

    public string Name { get; }

    public SelectedEntry Entry { get; }

    public bool Hidden { get; }

    /// <summary>The name an alias points at; null for an icon.</summary>
    public string? AliasOf { get; }
}

internal sealed class SelectedSet
{
    public SelectedSet(IconSet set)
    {
        Set = set;
    }

    public IconSet Set { get; }

    public List<SelectedKey> Keys { get; } = new();
}

internal sealed class LeftOutIcon
{
    public LeftOutIcon(string prefix, string key, string problem, bool askedByName)
    {
        Prefix = prefix;
        Key = key;
        Problem = problem;
        AskedByName = askedByName;
    }

    public string Prefix { get; }

    public string Key { get; }

    public string Problem { get; }

    /// <summary>The icon was named by an exact pattern, not only matched by a wildcard.</summary>
    public bool AskedByName { get; }
}

internal sealed class IconSelection
{
    public List<SelectedSet> Sets { get; } = new();

    public List<SelectedEntry> Entries { get; } = new();

    public List<LeftOutIcon> LeftOut { get; } = new();

    public List<string> UnmatchedPatterns { get; } = new();

    public IEnumerable<SelectedKey> AllKeys => Sets.SelectMany(s => s.Keys);

    public static IconSelection Select(
        IReadOnlyList<IconSet> sets,
        IReadOnlyList<IconPattern> includes,
        IReadOnlyList<IconPattern> excludes,
        CancellationToken cancellationToken)
    {
        var selection = new IconSelection();
        var matched = new HashSet<IconPattern>();

        foreach (var set in sets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var selected = new SelectedSet(set);
            var entries = new Dictionary<string, SelectedEntry>(StringComparer.Ordinal);
            var names = set.Icons.Keys.Concat(set.Aliases.Keys).Distinct(StringComparer.Ordinal).OrderBy(n => n, StringComparer.Ordinal);

            foreach (var name in names)
            {
                var key = set.Prefix + ":" + name;
                IconPattern? includedBy = null;
                var askedByName = false;
                foreach (var pattern in includes)
                {
                    if (pattern.IsMatch(key))
                    {
                        matched.Add(pattern);
                        includedBy ??= pattern;
                        askedByName |= pattern.IsExact;
                    }
                }

                if (includedBy is null || excludes.Any(p => p.IsMatch(key)))
                {
                    continue;
                }

                var icon = set.Resolve(name, out var drawnName);
                if (icon is null || drawnName is null)
                {
                    selection.LeftOut.Add(new LeftOutIcon(set.Prefix, key, "it is an alias that changes the drawing", askedByName));
                    continue;
                }

                if (!entries.TryGetValue(drawnName, out var entry))
                {
                    entry = new SelectedEntry(icon, Convert(icon));
                    entries.Add(drawnName, entry);
                }

                if (entry.Converted.Problem is not null)
                {
                    selection.LeftOut.Add(new LeftOutIcon(set.Prefix, key, entry.Converted.Problem, askedByName));
                    continue;
                }

                if (entry.Index < 0)
                {
                    entry.Index = selection.Entries.Count;
                    selection.Entries.Add(entry);
                }

                var aliasOf = set.Icons.ContainsKey(name) ? null : drawnName;
                selected.Keys.Add(new SelectedKey(key, name, entry, aliasOf is null ? icon.Hidden : set.HiddenAliases.Contains(name), aliasOf));
            }

            if (selected.Keys.Count > 0)
            {
                selection.Sets.Add(selected);
            }
        }

        selection.UnmatchedPatterns.AddRange(includes.Where(p => !matched.Contains(p)).Select(p => p.Text));
        return selection;
    }

    private static ConvertedIcon Convert(RawIcon icon)
    {
        if (icon.Transformed)
        {
            return ConvertedIcon.Unsupported("it is rotated or flipped by the set");
        }

        return icon.HasUsableBox
            ? SvgBody.Convert(icon.Body)
            : ConvertedIcon.Unsupported("its box has no usable position or size");
    }
}
