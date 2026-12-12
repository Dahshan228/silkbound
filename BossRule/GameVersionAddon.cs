using SSMP.Api.Client;
using SSMP.Api.Server;

namespace BossRule;

/// <summary>
/// (coop, before Sea of Sorrow) The game's own version as a networked addon ("Silksong" v"1.1 (save 3fa2c9d1)",
/// SSMP.Game.GameVersion). SSMP's join refuses a player whose networked addons differ from the host's, so two games on
/// different updates (one updated for a DLC, one not: different rooms, enemies and save fields) no longer join and break
/// each other's world; a hotfix with the same save still joins. The join screen names the host's version (ConnectInterface).
/// </summary>
internal class GameVersionClientAddon : ClientAddon {
    protected override string Name => "Silksong";
    protected override string Version => SSMP.Game.GameVersion.Key;
    public override bool NeedsNetwork => true;
    public override uint ApiVersion => 1;
    public override void Initialize(IClientApi clientApi) { }
}

/// <inheritdoc cref="GameVersionClientAddon"/>
internal class GameVersionServerAddon : ServerAddon {
    protected override string Name => "Silksong";
    protected override string Version => SSMP.Game.GameVersion.Key;
    public override bool NeedsNetwork => true;
    public override uint ApiVersion => 1;
    public override void Initialize(IServerApi serverApi) { }
}
