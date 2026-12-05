using SilkboundLauncher.Core;
using Xunit;

namespace Launcher.Tests;

public class DoorstopConfigTests
{
    [Fact]
    public void BuildIsolatedConfig_DefaultsEnabledFalseAndTargetsSilkboundPreloader()
    {
        var ini = DoorstopConfig.BuildIsolatedConfig(null);

        Assert.False(DoorstopConfig.ReadEnabled(ini));
        Assert.Equal(DoorstopConfig.DefaultTargetAssembly, DoorstopConfig.ReadTargetAssembly(ini));
        Assert.Contains("[UnityMono]", ini);
    }

    [Fact]
    public void BuildIsolatedConfig_PreservesBootConfigOverrideAndFlipsEnabledFalse()
    {
        const string existing = """
            # Custom header
            [General]
            enabled = true
            target_assembly = BepInEx\core\BepInEx.Preloader.dll
            boot_config_override = BepInEx\boot.multi.config
            ignore_disable_switch = true

            [UnityMono]
            debug_enabled = true
            """;

        var updated = DoorstopConfig.BuildIsolatedConfig(existing);

        Assert.False(DoorstopConfig.ReadEnabled(updated));
        Assert.Equal(DoorstopConfig.DefaultTargetAssembly, DoorstopConfig.ReadTargetAssembly(updated));
        Assert.Contains("boot_config_override = BepInEx\\boot.multi.config", updated);
        Assert.Contains("ignore_disable_switch = false", updated);
        Assert.Contains("debug_enabled = true", updated);
        Assert.Contains("# Custom header", updated);
    }

    [Fact]
    public void WithEnabled_TogglesTrueAndBackToFalse()
    {
        var ini = DoorstopConfig.BuildIsolatedConfig(null);
        var enabledIni = DoorstopConfig.WithEnabled(ini, true);
        Assert.True(DoorstopConfig.ReadEnabled(enabledIni));

        var disabledIni = DoorstopConfig.WithEnabled(enabledIni, false);
        Assert.False(DoorstopConfig.ReadEnabled(disabledIni));
    }
}
