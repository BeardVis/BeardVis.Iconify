using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using BeardVis.Iconify.Avalonia.Tests.Icons;

namespace BeardVis.Iconify.Avalonia.Tests;

public sealed class IconifyIconTests
{
    private readonly ITestOutputHelper _output;

    public IconifyIconTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task EveryIncludedFluentIcon_ParsesAsAvaloniaGeometry()
    {
        await HeadlessUi.Run(() =>
        {
            var stopwatch = Stopwatch.StartNew();
            var failures = new List<string>();
            foreach (var key in IconifyKeys.All)
            {
                try
                {
                    var drawing = IconifyGeometries.GetDrawing(key);
                    if (drawing is null || drawing.Paths.Any(p => p.Bounds.Width <= 0 && p.Bounds.Height <= 0))
                    {
                        failures.Add(key + ": nothing to draw");
                    }
                }
                catch (Exception exception)
                {
                    failures.Add(key + ": " + exception.Message);
                }
            }

            _output.WriteLine($"{IconifyKeys.All.Count} icons parsed in {stopwatch.ElapsedMilliseconds} ms");
            Assert.True(IconifyKeys.All.Count > 5000, $"Only {IconifyKeys.All.Count} icons were included.");
            Assert.Empty(failures);
        });
    }

    [Fact]
    public async Task Icon_TakesItsDesignedSizeAndFillsWithForeground()
    {
        await HeadlessUi.Run(() =>
        {
            var icon = new IconifyIcon { Icon = Fluent.Add20Regular, Foreground = Brushes.Red };

            icon.Measure(Size.Infinity);

            Assert.Equal(new Size(20, 20), icon.DesiredSize);
            Assert.NotNull(icon.Drawing);
            Assert.Equal(new Rect(0, 0, 20, 20), icon.Drawing.Box);
        });
    }

    [Fact]
    public async Task Icon_ShrinksEvenlyToTheSpaceItHas()
    {
        await HeadlessUi.Run(() =>
        {
            var icon = new IconifyIcon { Icon = Fluent.Add20Regular };

            icon.Measure(new Size(10, 16));

            Assert.Equal(new Size(10, 10), icon.DesiredSize);
        });
    }

    [Fact]
    public async Task UnknownIcon_ShowsTheFallback()
    {
        await HeadlessUi.Run(() =>
        {
            var missing = new List<string>();
            void OnMissing(object? sender, IconifyIconMissingEventArgs e) => missing.Add(e.Key);
            IconifyRegistry.IconMissing += OnMissing;
            try
            {
                var icon = new IconifyIcon { Icon = "fluent:not-an-icon-20-regular", Fallback = Fluent.Question20Regular };

                Assert.Same(IconifyGeometries.GetDrawing(Fluent.Question20Regular), icon.Drawing);
                Assert.Contains("fluent:not-an-icon-20-regular", missing);
            }
            finally
            {
                IconifyRegistry.IconMissing -= OnMissing;
            }
        });
    }

    [Fact]
    public async Task UnknownIconWithoutFallback_DrawsNothing()
    {
        await HeadlessUi.Run(() =>
        {
            var icon = new IconifyIcon { Icon = "fluent:not-an-icon-20-regular" };

            icon.Measure(Size.Infinity);

            Assert.Null(icon.Drawing);
            Assert.Equal(default, icon.DesiredSize);
        });
    }

    [Fact]
    public async Task IconWithSeveralPaths_KeepsThemApartAndCombinesThemForPathIcon()
    {
        await HeadlessUi.Run(() =>
        {
            var drawing = IconifyGeometries.GetDrawing(Fluent.ArchiveClock20Regular)!;

            Assert.Equal(3, drawing.Paths.Count);
            Assert.IsType<GeometryGroup>(drawing.Combined);
        });
    }

    [Fact]
    public async Task PathIcon_ShowsTheIconOrItsFallback()
    {
        await HeadlessUi.Run(() =>
        {
            var icon = new IconifyPathIcon { Icon = Fluent.Add20Regular, Fallback = Fluent.Question20Regular };
            Assert.Same(IconifyGeometries.GetGeometry(Fluent.Add20Regular), icon.Data);

            icon.Icon = "fluent:not-an-icon-20-regular";
            Assert.Same(IconifyGeometries.GetGeometry(Fluent.Question20Regular), icon.Data);

            icon.Fallback = null;
            Assert.Null(icon.Data);
        });
    }

    [Fact]
    public async Task PathIcon_IsStyledAsAPathIcon()
    {
        await HeadlessUi.Run(() =>
        {
            var icon = new IconifyPathIcon { Icon = Fluent.Add20Regular };
            var window = new Window { Content = icon };
            window.Styles.Add(new Style(x => x.OfType<PathIcon>()) { Setters = { new Setter(Layoutable.WidthProperty, 24d) } });

            window.Show();
            try
            {
                Assert.Equal(24d, icon.Width);
                Assert.NotNull(icon.Template);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [Fact]
    public async Task Xaml_AcceptsKeysAndGeneratedConstants()
    {
        await HeadlessUi.Run(() =>
        {
            var view = new XamlSample();

            var byKey = view.FindControl<PathIcon>("ByKey")!;
            var byConstant = view.FindControl<IconifyIcon>("ByConstant")!;
            Assert.Same(IconifyGeometries.GetGeometry("fluent:add-20-regular"), byKey.Data);
            Assert.Equal(Fluent.Delete20Regular, byConstant.Icon);
            Assert.NotNull(byConstant.Drawing);
            var pathIcon = view.FindControl<IconifyPathIcon>("PathIconByConstant")!;
            Assert.Same(IconifyGeometries.GetGeometry(Fluent.Edit20Regular), pathIcon.Data);
        });
    }
}
