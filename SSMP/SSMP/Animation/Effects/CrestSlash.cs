using SSMP.Internals;
using SSMP.Networking.Packet;
using SSMP.Util;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SSMP.Animation.Effects;

/// <summary>
/// (Silkbound 0.3.41) A slash made by one named object of the wearer's crest, for a crest move whose slash no config
/// property names: the Seafarer's tears ("Slash Tear", "AltSlash Tear", "UpSlash Tear", "Downstab Tear", "Dash Attack
/// Tear", the crest_attacks FSM's Tear state), the Wanderer's RecoilStab (Sprint FSM), the
/// Architect's DownSlash New Charged. A Seafarer heavy tear (a pip spent: Tear Heavy) also makes the rend "Slash Tear
/// Heavy", played "Alt" after the alt slash's hook, else "Regular", as that state does.
/// </summary>
internal class CrestSlash : SlashBase {
    /// <summary>The heavy rend under the hero, which Tear Heavy turns on before the tear's clip starts.</summary>
    private const string HeavyPath = "Attacks/Seafarer/Slash Tear Heavy";

    private readonly SlashType _slashType;
    private readonly string _objectName;

    /// <param name="slashType">The way the tear faces (as the slash it follows).</param>
    /// <param name="objectName">The slash under the crest's attacks.</param>
    public CrestSlash(SlashType slashType, string objectName) {
        _slashType = slashType;
        _objectName = objectName;
    }

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        Play(playerObject, crestType, effectInfo, _slashType);

        if (effectInfo is not { Length: > 0 }) return;
        var effects = new Packet(effectInfo).ReadBitFlag<SlashEffect>();
        if (effects.Contains(SlashEffect.HeavyTear) && !effects.Contains(SlashEffect.Repeat)) PlayRend(playerObject);
    }

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() {
        var heavy = HeroController.instance.transform.Find(HeavyPath);
        return GetSlashEffectInfo(heavyTear: heavy && heavy.gameObject.activeSelf);
    }

    /// <inheritdoc/>
    protected override NailAttackBase? GetNailAttackBase(
        SlashType type,
        CrestType crestType,
        bool isInBeastRageMode,
        HeroController.ConfigGroup configGroup,
        HeroController.ConfigGroup? overrideGroup
    ) => GetNailSlashInCrestObjectFromName(configGroup, _objectName);

    /// <summary>The heavy rend at the tearing player, without its hit-stop (that is the tearing player's game's).</summary>
    private void PlayRend(GameObject playerObject) {
        var local = HeroController.instance.transform.Find(HeavyPath);
        var attacks = playerObject.FindGameObjectInChildren("Attacks");
        if (!local || attacks == null) return;

        var rend = Object.Instantiate(local.gameObject, attacks.transform);
        rend.name = "Slash Tear Heavy (remote)";
        var freezer = rend.FindGameObjectInChildren("freezer");
        if (freezer != null) Object.DestroyImmediate(freezer);
        FixRemoteAttack(rend);

        rend.SetActive(true);
        var animator = rend.GetComponent<Animator>();
        if (animator) animator.Play(_slashType == SlashType.NormalAlt ? "Alt" : "Regular");
        rend.DestroyAfterTime(3f);
    }
}
