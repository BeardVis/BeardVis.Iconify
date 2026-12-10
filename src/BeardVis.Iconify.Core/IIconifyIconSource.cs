using System.Diagnostics.CodeAnalysis;

namespace BeardVis.Iconify;

/// <summary>A set of icons that can be looked up by key. The generator writes one for every assembly that includes icons.</summary>
public interface IIconifyIconSource
{
    /// <summary>Every key the source answers, aliases and hidden names included.</summary>
    IReadOnlyCollection<string> Keys { get; }

    /// <summary>Finds an icon by its key, such as <c>mdi:home</c>. Keys are compared exactly.</summary>
    /// <param name="key">The icon's key.</param>
    /// <param name="icon">The icon, when found.</param>
    /// <returns><see langword="true"/> when the source has the icon.</returns>
    bool TryGetIcon(string key, [NotNullWhen(true)] out IconifyIconData? icon);
}
