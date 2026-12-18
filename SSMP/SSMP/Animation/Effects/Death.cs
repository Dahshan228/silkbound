using System.Collections;
using System.Diagnostics.CodeAnalysis;
using HutongGames.PlayMaker.Actions;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Animation.Effects;

/// <summary>
/// Animation effect for the death of the player.
/// </summary>
internal class Death : AnimationEffect {
    /// <summary>
    /// Name of the game object for the death particles.
    /// </summary>
    private const string DeathParticleObjectName = "Low Health Leak";

    /// <summary>
    /// Cached game object for the death particles.
    /// </summary>
    private static GameObject? _deathParticles;

    /// <inheritdoc/>
    public override byte[] GetEffectInfo() {
        var frosted = HeroController.instance.cState.isFrostDeath;

        byte[] info = [
            (byte)(frosted ? 1 : 0)
        ];

        return info;
    }

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        // the game's death type (HeroController.DeathTypes): 1 frost, (Silkbound) 2 the Sea of Sorrow's salt; a salt death
        // played as a plain one for the others before
        if (effectInfo is [1]) {
            var frost = HeroController.instance.heroDeathFrostPrefab;
            MonoBehaviourUtil.Instance.StartCoroutine(PlayCrystalDeath(playerObject, frost, "Hornet_Frosted", "Particle_Crystal Slow", "Particle_Crystal Final", 3f, 3f));
            return;
        }
        if (effectInfo is [2]) {
            var salt = HeroController.instance.heroDeathSaltPrefab;
            MonoBehaviourUtil.Instance.StartCoroutine(PlayCrystalDeath(playerObject, salt, "Hornet_Frost_Death", "Particle_Crystal Slow (2)", "Particle_Crystal Slow (3)", 1f, 1.5f));
            return;
        }

        // Otherwise just play the normal animation
        MonoBehaviourUtil.Instance.StartCoroutine(PlayDeath(playerObject));
    }

    /// <summary>
    /// Plays a crystal death (frost; Silkbound: the Sea of Sorrow's salt, from its own prefab).
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player.</param>
    /// <param name="prefab">The game's death prefab for that kind (frost, salt).</param>
    /// <param name="figureName">Its encased Hornet; <paramref name="slowName"/>, <paramref name="finalName"/>: its crystal growth.</param>
    /// <param name="growthTime">How long the crystals grow; <paramref name="figureTime"/>: how long the figure stands before
    /// its fade (the salt death's own: crusted by 1 s, fading from 1.5 s on, gone by 2.5 s; frost's: 3 s and 3 s).</param>
    private static IEnumerator PlayCrystalDeath(GameObject playerObject, GameObject? prefab, string figureName, string slowName, string finalName,
        float growthTime, float figureTime) {
        if (prefab == null) {
            yield break;
        }

        // Play freeze audio
        var fsm = prefab.LocateMyFSM("Hero Death Anim");
        if (fsm != null && fsm.GetFirstAction<AudioPlayerOneShotSingle>("Start") is { } audio) AudioUtil.PlayAudio(audio, playerObject);

        // Spawn the two crystal growth particle systems
        var localCrystalSlow = prefab.FindGameObjectInChildren(slowName);
        var localCrystalFinal = prefab.FindGameObjectInChildren(finalName);

        var crystalSlow = EffectUtils.SpawnGlobalPoolObject(
            localCrystalSlow, 
            playerObject.transform, 
            growthTime, 
            true
        );
        var crystalFinal = EffectUtils.SpawnGlobalPoolObject(
            localCrystalFinal, 
            playerObject.transform, 
            growthTime, 
            true
        );

        // Reset their positions (a prefab without one of them plays the rest)
        if (crystalSlow != null) crystalSlow.transform.localPosition = new Vector3(-0.32f, 0, -2.22f);
        if (crystalFinal != null) crystalFinal.transform.localPosition = new Vector3(-0.22f, -0.04f, -2.2f);

        yield return new WaitForSeconds(growthTime);

        // Transition from growing the crystals to exploding them
        var localDestroyEffects = prefab.FindGameObjectInChildren("Destroy Effects");
        var destroyEffects = EffectUtils.SpawnGlobalPoolObject(
            localDestroyEffects, 
            playerObject.transform, 
            5
        );

        destroyEffects?.DestroyComponent<CameraShakeOnEnable>();

        // Hide the player. They're shown as a separate frosted object in the next step
        HidePlayer(playerObject);

        // Spawn the frosted hornet object
        var localFrostDeath = prefab.FindGameObjectInChildren(figureName);
        var frostDeath = EffectUtils.SpawnGlobalPoolObject(
            localFrostDeath, 
            playerObject.transform, 
            figureTime + 1.1f
        );
        if (frostDeath == null) {
            yield break;
        }

        frostDeath.transform.localPosition = playerObject.transform.position + new Vector3(0.11f, 0, -0.18f);
        // (Silkbound) shown in full: the salt prefab's figure is clear until its own Animator, not copied, draws it
        if (frostDeath.GetComponent<SpriteRenderer>() is { } figure) figure.color = new Color(figure.color.r, figure.color.g, figure.color.b, 1f);

        // Fade out and play particles
        yield return new WaitForSeconds(figureTime);
        frostDeath.AddComponent<SimpleFadeOut>();
        SpawnCocoonParticles(frostDeath);
    }

    /// <summary>
    /// Plays the normal death animation.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player.</param>
    private static IEnumerator PlayDeath(GameObject playerObject) {
        // Get/create a death particle system
        if (!CreateParticles(playerObject, out var particles)) {
            yield break;
        }

        // Enable the system by turning on emission
        var particleSystem = particles.GetComponent<ParticleSystem>();
        var emission = particleSystem.emission;
        emission.enabled = true;
        
        // Refresh particle system
        particles.SetActive(false);
        particles.SetActive(true);

        // Disable leak particle emission after time, then spawn black particles
        yield return new WaitForSeconds(4);
        emission.enabled = false;
        SpawnCocoonParticles(playerObject);
    }

    /// <summary>
    /// Spawns the particle system that is created when a player hits their cocoon.
    /// </summary>
    /// <param name="playerObject">The player object to spawn the particles on</param>
    private static void SpawnCocoonParticles(GameObject playerObject) {
        // Get the cocoon prefab
        var manager = GameManager.instance.GetSceneManager().GetComponent<CustomSceneManager>();
        var localCocoon = manager.heroCorpsePrefab;

        // Find the particle systems inside of it
        var localCocoonParticles = localCocoon
                                   .FindGameObjectInChildren("Core")?
                                   .FindGameObjectInChildren("Pt Spider Fall");
        if (localCocoonParticles == null) {
            Logger.Info("No particles");
            return;
        }

        // Spawn the particles
        EffectUtils.SpawnGlobalPoolObject(localCocoonParticles, playerObject.transform, 10f);
    }

    /// <summary>
    /// Attempts to locate and bind the 'Low Health Leak' GameObject to the specified player object.
    /// </summary>
    /// <param name="playerObject">The player's object.</param>
    /// <param name="deathParticles">The player's 'Low Health Leak' object, or null if not found.</param>
    /// <returns>true if the 'Low Health Leak' GameObject is successfully found and bound; otherwise, false.</returns>
    private static bool CreateParticles(
        GameObject playerObject, 
        [MaybeNullWhen(false)] out GameObject deathParticles
    ) {
        // Find the reference object
        _deathParticles ??= HeroController.instance.gameObject.FindGameObjectInChildren(DeathParticleObjectName);
        if (_deathParticles == null) {
            Logger.Warn("Could not find local Bind Effects object in hero object");
            deathParticles = null;
            return false;
        }

        // Find the existing particles for the player object
        deathParticles = playerObject.FindGameObjectInChildren(DeathParticleObjectName);

        // If not found, make it!
        if (deathParticles == null) {
            deathParticles = Object.Instantiate(_deathParticles);
            deathParticles.transform.SetParentReset(playerObject.transform);
            deathParticles.transform.SetLocalPositionZ(0.2f);
            deathParticles.name = DeathParticleObjectName;
            
            // Add timer to turn off
            var deactivator = deathParticles.AddComponent<DeactivateAfterDelay>();
            deactivator.time = 4f;

            // Ensure the particle system turns on automatically
            var particleSystem = deathParticles.GetComponent<ParticleSystem>();
            var main = particleSystem.main;
            main.playOnAwake = true;
        }

        // Particles were found or created!
        return true;
    }
}
