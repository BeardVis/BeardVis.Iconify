using Avalonia;
using Avalonia.Controls;

namespace BeardVis.Iconify.Avalonia;

/// <summary>
/// A <see cref="PathIcon"/> that shows an Iconify icon by its key. Like every <c>PathIcon</c> it stretches the
/// icon's paths to fill its size, leaving out the padding of the icon's box; <see cref="IconifyIcon"/> keeps the box.
/// It uses <c>PathIcon</c>'s theme and is matched by <c>PathIcon</c> style selectors.
/// </summary>
public class IconifyPathIcon : PathIcon
{
    /// <summary>Defines <see cref="Icon"/>.</summary>
    public static readonly StyledProperty<string?> IconProperty =
        AvaloniaProperty.Register<IconifyPathIcon, string?>(nameof(Icon));

    /// <summary>Defines <see cref="Fallback"/>.</summary>
    public static readonly StyledProperty<string?> FallbackProperty =
        AvaloniaProperty.Register<IconifyPathIcon, string?>(nameof(Fallback));

    /// <summary>The icon's key, such as <c>mdi:home</c> or a generated constant.</summary>
    public string? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>The icon shown when <see cref="Icon"/> is not registered, such as an unknown key from an extension.</summary>
    public string? Fallback
    {
        get => GetValue(FallbackProperty);
        set => SetValue(FallbackProperty, value);
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(PathIcon);

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconProperty || change.Property == FallbackProperty)
        {
            SetCurrentValue(DataProperty, IconifyGeometries.GetGeometry(Icon) ?? IconifyGeometries.GetGeometry(Fallback));
        }
    }
}
