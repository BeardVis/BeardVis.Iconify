using Avalonia;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace BeardVis.Iconify.Avalonia;

/// <summary>
/// An icon's geometry in XAML, for places that take one, such as <c>PathIcon.Data</c>:
/// <c>Data="{iconify:IconifyGeometry mdi:home}"</c>. When the key is not registered the property keeps its default.
/// </summary>
/// <remarks>
/// <c>PathIcon</c> stretches the geometry to its paths' bounds, not the icon's box; <see cref="IconifyIcon"/> keeps the
/// box. <see cref="IconifyPathIcon"/> is a <c>PathIcon</c> that takes the key itself. Prefer it over this extension in
/// a style for icons with several paths: every control the style applies to shares the setter's geometry, which then
/// keeps the stretched copy of each of them for as long as the style lives.
/// </remarks>
public sealed class IconifyGeometryExtension : MarkupExtension
{
    /// <summary>Creates the extension without a key.</summary>
    public IconifyGeometryExtension()
    {
    }

    /// <summary>Creates the extension for an icon.</summary>
    /// <param name="key">The icon's key, such as <c>mdi:home</c>.</param>
    public IconifyGeometryExtension(string key)
    {
        Key = key;
    }

    /// <summary>The icon's key.</summary>
    public string? Key { get; set; }

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        (object?)IconifyGeometries.GetGeometry(Key) ?? AvaloniaProperty.UnsetValue;
}
