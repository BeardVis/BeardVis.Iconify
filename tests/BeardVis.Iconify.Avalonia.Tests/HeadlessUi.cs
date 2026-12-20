using Avalonia;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;

[assembly: AssemblyFixture(typeof(BeardVis.Iconify.Avalonia.Tests.HeadlessUiStartup))]

namespace BeardVis.Iconify.Avalonia.Tests;

public sealed class TestApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());
}

public static class TestAppBuilder
{
    // Skia, because the headless drawing stand-in answers geometry questions from bounding boxes only.
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

/// <summary>Runs code on the UI thread of a headless Avalonia application.</summary>
internal static class HeadlessUi
{
    private static readonly HeadlessUnitTestSession Session =
        HeadlessUnitTestSession.StartNew(typeof(TestAppBuilder), AvaloniaTestIsolationLevel.PerAssembly);

    public static Task Run(Action action) => Session.Dispatch(action, CancellationToken.None);
}

/// <summary>Starts the headless application before any test, so no test thread becomes the UI thread first.</summary>
public sealed class HeadlessUiStartup : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await HeadlessUi.Run(() => { });

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
