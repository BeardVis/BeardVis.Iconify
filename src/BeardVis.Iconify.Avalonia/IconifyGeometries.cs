using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Media;

namespace BeardVis.Iconify.Avalonia;

/// <summary>An icon ready to draw: one geometry per path, and the box they sit in.</summary>
public sealed class IconifyDrawing
{
    internal IconifyDrawing(IReadOnlyList<Geometry> paths, Rect box)
    {
        Paths = paths;
        Box = box;
    }

    /// <summary>One geometry per path. Filling each one separately draws the icon as its SVG does.</summary>
    public IReadOnlyList<Geometry> Paths { get; }

    /// <summary>All paths as one geometry, for places that take a single geometry such as <c>PathIcon.Data</c>.</summary>
    /// <remarks>With several paths, every read creates a new geometry; keep the value rather than reading it again.</remarks>
    // Not shared, because a control that stretches a combined geometry makes a copy that its parts then refer to. Parts
    // held by the cache would keep the copy of every control that ever showed the icon.
    public Geometry Combined => Paths.Count == 1 ? Paths[0] : Combine([.. Paths.Select(path => path.Clone())]);

    /// <summary>The icon's box. Paths are drawn in it; it is usually larger than their bounds.</summary>
    public Rect Box { get; }

    /// <summary>
    /// Unions the paths. A <see cref="GeometryGroup"/> would apply its fill rule across them, which can leave a hole
    /// where they overlap. Halves are combined rather than one path after another, because every union works through
    /// all the paths below it.
    /// </summary>
    private static Geometry Combine(ReadOnlySpan<Geometry> paths)
    {
        if (paths.Length == 1)
        {
            return paths[0];
        }

        var half = paths.Length / 2;
        return new CombinedGeometry(GeometryCombineMode.Union, Combine(paths[..half]), Combine(paths[half..]));
    }
}

/// <summary>
/// Turns registered icons into Avalonia geometry. Each icon is parsed once, on first use, and the result shared by
/// every control that shows it.
/// </summary>
public static class IconifyGeometries
{
    private static readonly ConcurrentDictionary<string, CacheEntry> Cache = new(StringComparer.Ordinal);

    /// <summary>Finds the drawing of an icon, or null when no registered source has the key.</summary>
    /// <param name="key">The icon's key, such as <c>mdi:home</c>.</param>
    /// <returns>The drawing, or null.</returns>
    public static IconifyDrawing? GetDrawing(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }

        // A miss is cached with the number of sources it was looked up in, so it is reported once, and looked up
        // again only after another source registers (an assembly with icons that loaded later).
        var sourceCount = IconifyRegistry.Sources.Count;
        if (Cache.TryGetValue(key, out var cached) && (cached.Drawing is not null || cached.SourceCount == sourceCount))
        {
            return cached.Drawing;
        }

        var drawing = IconifyRegistry.TryGetIcon(key, out var icon) ? Create(icon) : null;
        Cache[key] = new CacheEntry(drawing, sourceCount);
        return drawing;
    }

    /// <summary>
    /// All paths of an icon as one geometry, or null when no registered source has the key. An icon with several paths
    /// gets a new geometry on every call, see <see cref="IconifyDrawing.Combined"/>.
    /// </summary>
    /// <param name="key">The icon's key, such as <c>mdi:home</c>.</param>
    /// <returns>The geometry, or null.</returns>
    public static Geometry? GetGeometry(string? key) => GetDrawing(key)?.Combined;

    private static IconifyDrawing Create(IconifyIconData icon)
    {
        var prefix = icon.FillRule == IconifyFillRule.EvenOdd ? "F0 " : "F1 ";
        var paths = new Geometry[icon.Paths.Count];
        for (var i = 0; i < paths.Length; i++)
        {
            paths[i] = StreamGeometry.Parse(prefix + icon.Paths[i]);
        }

        return new IconifyDrawing(paths, new Rect(icon.Left, icon.Top, icon.Width, icon.Height));
    }

    private readonly record struct CacheEntry(IconifyDrawing? Drawing, int SourceCount);
}
