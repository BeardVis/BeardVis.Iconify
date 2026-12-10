using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace BeardVis.Iconify.Avalonia;

/// <summary>
/// Shows an Iconify icon by its key, filled with <see cref="Foreground"/>. The icon keeps its own box, so icons of
/// one set line up, and scales evenly to the control's size. Without a set size it takes the size of the icon's box.
/// </summary>
public class IconifyIcon : Control
{
    /// <summary>Defines <see cref="Icon"/>.</summary>
    public static readonly StyledProperty<string?> IconProperty =
        AvaloniaProperty.Register<IconifyIcon, string?>(nameof(Icon));

    /// <summary>Defines <see cref="Fallback"/>.</summary>
    public static readonly StyledProperty<string?> FallbackProperty =
        AvaloniaProperty.Register<IconifyIcon, string?>(nameof(Fallback));

    /// <summary>Defines <see cref="Foreground"/>.</summary>
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<IconifyIcon>();

    private IconifyDrawing? _drawing;

    static IconifyIcon()
    {
        AffectsMeasure<IconifyIcon>(IconProperty, FallbackProperty);
        AffectsRender<IconifyIcon>(IconProperty, FallbackProperty, ForegroundProperty);
    }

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

    /// <summary>The brush the icon is filled with; inherited like text colour.</summary>
    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>The drawing shown: <see cref="Icon"/>'s, else <see cref="Fallback"/>'s, else none.</summary>
    public IconifyDrawing? Drawing => _drawing;

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconProperty || change.Property == FallbackProperty)
        {
            _drawing = IconifyGeometries.GetDrawing(Icon) ?? IconifyGeometries.GetDrawing(Fallback);
        }
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        if (_drawing is null)
        {
            return default;
        }

        var size = _drawing.Box.Size;
        var scale = Math.Min(
            double.IsInfinity(availableSize.Width) ? 1 : availableSize.Width / size.Width,
            double.IsInfinity(availableSize.Height) ? 1 : availableSize.Height / size.Height);
        return scale < 1 ? size * scale : size;
    }

    /// <inheritdoc />
    public override void Render(DrawingContext context)
    {
        var drawing = _drawing;
        var brush = Foreground;
        if (drawing is null || brush is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var box = drawing.Box;
        var scale = Math.Min(Bounds.Width / box.Width, Bounds.Height / box.Height);
        var offsetX = (Bounds.Width - box.Width * scale) / 2;
        var offsetY = (Bounds.Height - box.Height * scale) / 2;
        var transform = Matrix.CreateTranslation(-box.X, -box.Y)
            * Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation(offsetX, offsetY);

        using (context.PushTransform(transform))
        {
            foreach (var path in drawing.Paths)
            {
                context.DrawGeometry(brush, null, path);
            }
        }
    }
}
