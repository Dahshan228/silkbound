using SSMP.Api.Client;
using SSMP.Api.Server;

namespace BossRule;

/// <summary>
/// (coop, before Sea of Sorrow) The game's own version as a networked addon ("Silksong" v1.0.30000). SSMP's join refuses a
/// player whose networked addons differ from the host's, so two games on different updates (one updated for a DLC, one
/// not: different rooms, enemies and save fields) no longer join and break each other's world; the join screen names the
/// host's version (ConnectInterface).
/// </summary>
internal class GameVersionClientAddon : ClientAddon {
    protected override string Name => "Silksong";
    protected override string Version => UnityEngine.Application.version;
    public override bool NeedsNetwork => true;
    public override uint ApiVersion => 1;
    public override void Initialize(IClientApi clientApi) { }
}

/// <inheritdoc cref="GameVersionClientAddon"/>
internal class GameVersionServerAddon : ServerAddon {
    protected override string Name => "Silksong";
    protected override string Version => UnityEngine.Application.version;
    public override bool NeedsNetwork => true;
    public override uint ApiVersion => 1;
    public override void Initialize(IServerApi serverApi) { }
}
