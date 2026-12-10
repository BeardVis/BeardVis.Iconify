namespace BeardVis.Iconify;

/// <summary>How the inside of an icon's paths is decided where they cross themselves.</summary>
public enum IconifyFillRule
{
    /// <summary>The SVG <c>nonzero</c> rule, the default.</summary>
    NonZero,

    /// <summary>The SVG <c>evenodd</c> rule.</summary>
    EvenOdd,
}

/// <summary>One single-colour icon: its paths and the box they are drawn in.</summary>
/// <remarks>
/// Each path is filled separately with the foreground colour, so overlapping paths add up, as they do in the SVG.
/// Path data uses the SVG path syntax.
/// </remarks>
public sealed class IconifyIconData
{
    /// <summary>Creates the data of one icon.</summary>
    /// <param name="key">The key the icon was found by, such as <c>mdi:home</c>.</param>
    /// <param name="paths">SVG path data, one entry per path; at least one.</param>
    /// <param name="left">Left edge of the icon's box.</param>
    /// <param name="top">Top edge of the icon's box.</param>
    /// <param name="width">Width of the icon's box; greater than zero.</param>
    /// <param name="height">Height of the icon's box; greater than zero.</param>
    /// <param name="fillRule">Fill rule shared by every path.</param>
    public IconifyIconData(
        string key,
        IReadOnlyList<string> paths,
        double left,
        double top,
        double width,
        double height,
        IconifyFillRule fillRule)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(paths);
        if (paths.Count == 0)
        {
            throw new ArgumentException("An icon needs at least one path.", nameof(paths));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Key = key;
        Paths = paths;
        Left = left;
        Top = top;
        Width = width;
        Height = height;
        FillRule = fillRule;
    }

    /// <summary>The key the icon was found by. For an alias this is the alias, not its target.</summary>
    public string Key { get; }

    /// <summary>SVG path data, one entry per path.</summary>
    public IReadOnlyList<string> Paths { get; }

    /// <summary>Left edge of the icon's box (the SVG <c>viewBox</c>).</summary>
    public double Left { get; }

    /// <summary>Top edge of the icon's box.</summary>
    public double Top { get; }

    /// <summary>Width of the icon's box; also the size the icon is designed to be shown at.</summary>
    public double Width { get; }

    /// <summary>Height of the icon's box.</summary>
    public double Height { get; }

    /// <summary>Fill rule shared by every path.</summary>
    public IconifyFillRule FillRule { get; }
}
