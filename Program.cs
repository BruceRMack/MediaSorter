using Avalonia;
using System;

namespace MediaSorter;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            var libvlcDir = System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "libvlc", System.Environment.Is64BitProcess ? "win-x64" : "win-x86");
            LibVLCSharp.Shared.Core.Initialize(libvlcDir);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"LibVLC error: {ex}");
        }

        Projektanker.Icons.Avalonia.IconProvider.Current
            .Register<Projektanker.Icons.Avalonia.FontAwesome.FontAwesomeIconProvider>();

        BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
