using System.Windows;
using PrecisionTouchpadConfigurator.Services;

namespace PrecisionTouchpadConfigurator;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        int? cliExitCode = PrecisionTouchpadRegistryService.TryHandleCliArgs(e.Args);
        if (cliExitCode.HasValue)
        {
            Shutdown(cliExitCode.Value);
            return;
        }

        base.OnStartup(e);

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        mainWindow.Show();
    }
}
