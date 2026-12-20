using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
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
            Assert.IsType<CombinedGeometry>(drawing.Combined);
        });
    }

    [Theory]
    [InlineData("even-odd", IconifyFillRule.EvenOdd, "M5 0H15V10H5Z")]
    [InlineData("opposite-direction", IconifyFillRule.NonZero, "M5 0V10H15V0Z")]
    [InlineData("same-direction", IconifyFillRule.NonZero, "M5 0H15V10H5Z")]
    public async Task OverlappingPaths_StayFilledInTheCombinedGeometry(string name, IconifyFillRule fillRule, string secondPath)
    {
        await HeadlessUi.Run(() =>
        {
            var key = "overlap:" + name;
            IconifyRegistry.Register(new SingleIconSource(new IconifyIconData(key, ["M0 0H10V10H0Z", secondPath], 0, 0, 15, 10, fillRule)));

            var geometry = IconifyGeometries.GetGeometry(key)!;

            Assert.True(geometry.FillContains(new Point(2, 5)));
            Assert.True(geometry.FillContains(new Point(7, 5)));
            Assert.True(geometry.FillContains(new Point(12, 5)));
            Assert.Equal(new Rect(0, 0, 15, 10), geometry.Bounds);
        });
    }

    [Fact]
    public async Task HoleInsideOnePath_StaysAHoleInTheCombinedGeometry()
    {
        await HeadlessUi.Run(() =>
        {
            const string key = "overlap:hole";
            IconifyRegistry.Register(new SingleIconSource(new IconifyIconData(
                key, ["M0 0H10V10H0ZM3 3H7V7H3Z", "M12 0H15V10H12Z"], 0, 0, 15, 10, IconifyFillRule.EvenOdd)));

            var geometry = IconifyGeometries.GetGeometry(key)!;

            Assert.False(geometry.FillContains(new Point(5, 5)));
            Assert.True(geometry.FillContains(new Point(1, 5)));
            Assert.True(geometry.FillContains(new Point(13, 5)));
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

    [Fact]
    public async Task ManyPaths_AreCombinedInAShallowTree()
    {
        await HeadlessUi.Run(() =>
        {
            const string key = "overlap:many";
            var paths = Enumerable.Range(0, 1000).Select(i => FormattableString.Invariant($"M{i} 0h.5v1h-.5z")).ToList();
            IconifyRegistry.Register(new SingleIconSource(new IconifyIconData(key, paths, 0, 0, 1000, 1, IconifyFillRule.NonZero)));

            var geometry = IconifyGeometries.GetGeometry(key)!;

            // Each level unions everything below it again, so a chain of 1000 takes seconds on the UI thread.
            Assert.Equal(10, Depth(geometry));
            Assert.Equal(new Rect(0, 0, 999.5, 1), geometry.Bounds);
        });

        static int Depth(Geometry? geometry) =>
            geometry is CombinedGeometry combined ? 1 + Math.Max(Depth(combined.Geometry1), Depth(combined.Geometry2)) : 0;
    }

    [Theory]
    [InlineData(Fluent.Add20Regular)]
    [InlineData(Fluent.ArchiveClock20Regular)]
    public async Task StretchedGeometries_AreReleasedWithTheirControls(string key)
    {
        await HeadlessUi.Run(() =>
        {
            var rendered = Enumerable.Range(0, 20).Select(_ => RenderedGeometry(key)).ToList();

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.DoesNotContain(rendered, geometry => geometry.IsAlive);
        });

        // Not inlined, so no local of it keeps the control or its geometry alive.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference RenderedGeometry(string key)
        {
            var path = new global::Avalonia.Controls.Shapes.Path { Data = IconifyGeometries.GetGeometry(key), Stretch = Stretch.Uniform };
            path.Measure(new Size(40, 40));
            path.Arrange(new Rect(0, 0, 40, 40));
            Assert.NotNull(path.RenderedGeometry);
            return new WeakReference(path.RenderedGeometry);
        }
    }

    private sealed class SingleIconSource : IIconifyIconSource
    {
        private readonly IconifyIconData _icon;

        public SingleIconSource(IconifyIconData icon)
        {
            _icon = icon;
        }

        public IReadOnlyCollection<string> Keys => [_icon.Key];

        public bool TryGetIcon(string key, [NotNullWhen(true)] out IconifyIconData? icon)
        {
            icon = key == _icon.Key ? _icon : null;
            return icon is not null;
        }
    }
}
