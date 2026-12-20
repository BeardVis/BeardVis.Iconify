using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BeardVis.Iconify.Generator;

internal sealed class RawIcon
{
    public RawIcon(string body, double left, double top, double width, double height, bool hidden, bool transformed)
    {
        Body = body;
        Left = left;
        Top = top;
        Width = width;
        Height = height;
        Hidden = hidden;
        Transformed = transformed;
    }

    /// <summary>SVG content without the <c>svg</c> element.</summary>
    public string Body { get; }

    public double Left { get; }

    public double Top { get; }

    public double Width { get; }

    public double Height { get; }

    /// <summary>Kept so old names still work, but no longer shown in the set.</summary>
    public bool Hidden { get; }

    /// <summary>Rotated or flipped by the set; the generator does not apply those.</summary>
    public bool Transformed { get; }

    /// <summary>Whether the box can be drawn in once written as the <see cref="float"/> values the generated data holds.</summary>
    public bool HasUsableBox =>
        IsFinite((float)Left) && IsFinite((float)Top)
        && IsFinite((float)Width) && (float)Width > 0
        && IsFinite((float)Height) && (float)Height > 0;

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}

/// <summary>An Iconify icon set read from its JSON file (https://iconify.design/docs/types/iconify-json.html).</summary>
internal sealed class IconSet
{
    private const double DefaultSize = 16;

    private IconSet(string path, string prefix, string? name, string? license)
    {
        Path = path;
        Prefix = prefix;
        Name = name;
        License = license;
    }

    public string Path { get; }

    public string Prefix { get; }

    public string? Name { get; }

    /// <summary>The licence the project gave the set, or the one its JSON names.</summary>
    public string? License { get; }

    public Dictionary<string, RawIcon> Icons { get; } = new(StringComparer.Ordinal);

    /// <summary>Alias name to the name it points at; null when the alias changes the drawing, which is not supported.</summary>
    public Dictionary<string, string?> Aliases { get; } = new(StringComparer.Ordinal);

    /// <summary>Aliases kept so old names still work, but no longer shown in the set.</summary>
    public HashSet<string> HiddenAliases { get; } = new(StringComparer.Ordinal);

    /// <exception cref="FormatException">The text is not an Iconify icon set.</exception>
    public static IconSet Parse(string path, string text, string? license)
    {
        if (Json.Parse(text) is not Dictionary<string, object?> root)
        {
            throw new FormatException("The file is not a JSON object.");
        }

        if (root.TryGetValue("prefix", out var prefixValue) is false || prefixValue is not string prefix || prefix.Length == 0)
        {
            throw new FormatException("The file has no \"prefix\".");
        }

        string? name = null;
        if (root.TryGetValue("info", out var infoValue) && infoValue is Dictionary<string, object?> info)
        {
            name = info.TryGetValue("name", out var n) ? n as string : null;
            if (license is null
                && info.TryGetValue("license", out var l)
                && l is Dictionary<string, object?> licenseInfo)
            {
                license = (licenseInfo.TryGetValue("spdx", out var spdx) ? spdx as string : null)
                    ?? (licenseInfo.TryGetValue("title", out var title) ? title as string : null);
            }
        }

        var set = new IconSet(path, prefix, name, license);
        var left = Number(root, "left", 0);
        var top = Number(root, "top", 0);
        var width = Number(root, "width", DefaultSize);
        var height = Number(root, "height", DefaultSize);

        if (root.TryGetValue("icons", out var iconsValue) && iconsValue is Dictionary<string, object?> icons)
        {
            foreach (var pair in icons)
            {
                if (pair.Value is not Dictionary<string, object?> icon || !(icon.TryGetValue("body", out var body) && body is string bodyText))
                {
                    continue;
                }

                set.Icons[pair.Key] = new RawIcon(
                    bodyText,
                    Number(icon, "left", left),
                    Number(icon, "top", top),
                    Number(icon, "width", width),
                    Number(icon, "height", height),
                    IsHidden(icon),
                    IsTransformed(icon));
            }
        }

        if (root.TryGetValue("aliases", out var aliasesValue) && aliasesValue is Dictionary<string, object?> aliases)
        {
            foreach (var pair in aliases)
            {
                if (pair.Value is not Dictionary<string, object?> alias || !(alias.TryGetValue("parent", out var parent) && parent is string parentName))
                {
                    continue;
                }

                set.Aliases[pair.Key] = alias.Keys.All(k => k is "parent" or "hidden") ? parentName : null;
                if (IsHidden(alias))
                {
                    set.HiddenAliases.Add(pair.Key);
                }
            }
        }

        return set;
    }

    /// <summary>Follows aliases to the icon they draw. Null when the name is unknown or an alias changes the drawing.</summary>
    public RawIcon? Resolve(string name, out string? drawnName)
    {
        drawnName = name;
        for (var depth = 0; depth < 16; depth++)
        {
            if (Icons.TryGetValue(drawnName, out var icon))
            {
                return icon;
            }

            if (!Aliases.TryGetValue(drawnName, out var parent) || parent is null)
            {
                break;
            }

            drawnName = parent;
        }

        drawnName = null;
        return null;
    }

    private static bool IsHidden(Dictionary<string, object?> json) =>
        json.TryGetValue("hidden", out var hidden) && hidden is true;

    private static bool IsTransformed(Dictionary<string, object?> icon) =>
        (icon.TryGetValue("rotate", out var rotate) && rotate is double r && r != 0)
        || (icon.TryGetValue("hFlip", out var h) && h is true)
        || (icon.TryGetValue("vFlip", out var v) && v is true);

    private static double Number(Dictionary<string, object?> json, string name, double fallback) =>
        json.TryGetValue(name, out var value) && value is double number ? number : fallback;
}

internal sealed class IconSetError
{
    public IconSetError(string path, string message)
    {
        Path = path;
        Message = message;
    }

    public string Path { get; }

    public string Message { get; }

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0}: {1}", Path, Message);
}
