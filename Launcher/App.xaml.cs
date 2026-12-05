using System.Windows;

namespace SilkboundLauncher;

public partial class App : Application
{
    internal static string? VerifyRenderOutputPath { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        for (var i = 0; i < e.Args.Length - 1; i++)
        {
            if (string.Equals(e.Args[i], "--verify-render", StringComparison.OrdinalIgnoreCase))
            {
                VerifyRenderOutputPath = e.Args[i + 1];
                break;
            }
        }
        base.OnStartup(e);
    }
}
