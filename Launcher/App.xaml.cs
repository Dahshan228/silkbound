using System.Diagnostics;
using System.Windows;
using SilkboundLauncher.Core;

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
            }
            // started by the launcher it replaced: that one shares the browser data folder, so it closes first
            if (string.Equals(e.Args[i], "--updated-from", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(e.Args[i + 1], out var pid))
            {
                try
                {
                    using var old = Process.GetProcessById(pid);
                    old.WaitForExit(15_000);
                }
                catch (ArgumentException)
                {
                    // already gone
                }
            }
        }
        if (Environment.ProcessPath is { } exe) LauncherSelfUpdate.CleanUp(exe);
        base.OnStartup(e);
    }
}
