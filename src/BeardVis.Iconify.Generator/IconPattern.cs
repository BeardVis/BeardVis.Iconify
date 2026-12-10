using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BeardVis.Iconify.Generator;

/// <summary>An include or exclude pattern such as <c>mdi:*-outline</c>, matched against whole keys.</summary>
internal sealed class IconPattern
{
    private readonly Regex _regex;

    private IconPattern(string text)
    {
        Text = text;
        IsExact = text.IndexOfAny(new[] { '*', '?' }) < 0;
        var builder = new StringBuilder("^");
        foreach (var c in text)
        {
            builder.Append(c switch
            {
                '*' => ".*",
                '?' => ".",
                _ => Regex.Escape(c.ToString()),
            });
        }

        builder.Append('$');
        _regex = new Regex(builder.ToString(), RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }

    public string Text { get; }

    /// <summary>Names one icon; such an icon was asked for by name, so problems with it are warnings.</summary>
    public bool IsExact { get; }

    public static IReadOnlyList<IconPattern> ParseList(string? text) =>
        (text ?? string.Empty)
            .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim())
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Select(p => new IconPattern(p))
            .ToList();

    public bool IsMatch(string key) => IsExact ? string.Equals(Text, key, StringComparison.Ordinal) : _regex.IsMatch(key);
}
