using Avalonia;
using TaskNotifier.Core;

namespace TaskNotifier;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Uso una tantum: TaskNotifier.exe --set-token <TOKEN_GITEA>
        if (args.Length == 2 && args[0] == "--set-token")
        {
            TokenProtector.Save(AppSettings.TokenFile, args[1]);
            Console.WriteLine("Token salvato.");
            return 0;
        }

        ToastNotifier.Initialize();
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
