using Avalonia.Controls;
using BeardVis.Iconify.Sample.Icons;

namespace BeardVis.Iconify.Sample;

public partial class MainWindow : Window
{
    // A plain WrapPanel builds every item; the first matches are enough to browse.
    private const int MaxShown = 400;

    public MainWindow()
    {
        InitializeComponent();
        Search.TextChanged += (_, _) => Filter();
        Filter();
    }

    private void Filter()
    {
        var text = Search.Text?.Trim() ?? string.Empty;
        var matches = IconifyKeys.All.Where(k => k.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        Icons.ItemsSource = matches.Take(MaxShown).ToList();
        Count.Text = matches.Count > MaxShown
            ? $"{MaxShown} of {matches.Count} icons"
            : $"{matches.Count} icons";
    }
}
