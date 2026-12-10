using System.Diagnostics.CodeAnalysis;

namespace BeardVis.Iconify;

/// <summary>
/// The icons an application can draw. Generated code registers its icons here when its assembly loads, so lookups need
/// no setup.
/// </summary>
/// <remarks>Safe to use from any thread. A key found in several sources comes from the one registered first.</remarks>
public static class IconifyRegistry
{
    private static readonly object Gate = new();
    private static IIconifyIconSource[] _sources = [];

    /// <summary>Raised when a lookup finds no icon for its key, for logging. Raised on the thread that looked it up.</summary>
    public static event EventHandler<IconifyIconMissingEventArgs>? IconMissing;

    /// <summary>The registered sources, in the order they were registered.</summary>
    public static IReadOnlyList<IIconifyIconSource> Sources => Volatile.Read(ref _sources);

    /// <summary>Adds a source of icons. Adding the same source again does nothing.</summary>
    /// <param name="source">The source to add.</param>
    public static void Register(IIconifyIconSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (Gate)
        {
            if (Array.IndexOf(_sources, source) >= 0)
            {
                return;
            }

            Volatile.Write(ref _sources, [.. _sources, source]);
        }
    }

    /// <summary>Tells whether any registered source has an icon for the key, without raising <see cref="IconMissing"/>.</summary>
    /// <param name="key">The icon's key, such as <c>mdi:home</c>.</param>
    /// <returns><see langword="true"/> when the icon can be drawn.</returns>
    public static bool Contains(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        foreach (var source in Volatile.Read(ref _sources))
        {
            if (source.TryGetIcon(key, out _))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Finds an icon by its key. Raises <see cref="IconMissing"/> when no source has it.</summary>
    /// <param name="key">The icon's key, such as <c>mdi:home</c>.</param>
    /// <param name="icon">The icon, when found.</param>
    /// <returns><see langword="true"/> when a registered source has the icon.</returns>
    public static bool TryGetIcon(string? key, [NotNullWhen(true)] out IconifyIconData? icon)
    {
        if (!string.IsNullOrEmpty(key))
        {
            foreach (var source in Volatile.Read(ref _sources))
            {
                if (source.TryGetIcon(key, out icon))
                {
                    return true;
                }
            }

            IconMissing?.Invoke(null, new IconifyIconMissingEventArgs(key));
        }

        icon = null;
        return false;
    }
}

/// <summary>Names the key a lookup found no icon for.</summary>
public sealed class IconifyIconMissingEventArgs : EventArgs
{
    /// <summary>Creates the arguments for a missing icon.</summary>
    /// <param name="key">The key that was looked up.</param>
    public IconifyIconMissingEventArgs(string key)
    {
        Key = key;
    }

    /// <summary>The key that was looked up.</summary>
    public string Key { get; }
}
