using System.Collections.Generic;
using System.Linq;
using SSMP.Hooks;
using UnityEngine;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Skin;

/// <summary>
/// Class that manages skins for player objects.
/// </summary>
internal class SkinManager {
    /// <summary>
    /// Dictionary mapping skin IDs to PlayerSkin objects that store all relevant textures.
    /// </summary>
    private Dictionary<byte, PlayerSkin> _playerSkins;

    /// <summary>
    /// The fallback skin to use.
    /// </summary>
    private PlayerSkin? _defaultPlayerSkin;

    public SkinManager() {
        _playerSkins = new Dictionary<byte, PlayerSkin>();
    }

    /// <summary>
    /// Initialize the skin manager by loading all the skins.
    /// </summary>
    public void Initialize() {
        new SkinLoader().LoadAllSkins(ref _playerSkins);
    }

    /// <summary>
    /// Register hooks for skin-related operations.
    /// </summary>
    public void RegisterHooks() {
        // Only when the local player object is created can we retrieve the default materials from it,
        // so we register this on HeroController Start
        CustomHooks.HeroControllerStartAction += HeroControllerOnStart;
    }

    /// <summary>
    /// Deregister hooks for skin-related operations.
    /// </summary>
    public void DeregisterHooks() {
        CustomHooks.HeroControllerStartAction -= HeroControllerOnStart;
    }

    /// <summary>
    /// Callback method for when the HeroController is started so we can store the default skin and initialize sprites.
    /// </summary>
    private void HeroControllerOnStart() {
        // If we haven't saved the default skin already
        if (_defaultPlayerSkin == null) {
            Logger.Debug("Storing default player skin");
            StoreDefaultPlayerSkin(HeroController.instance);
        }

        InitializeSpritesOnLocalPlayer(HeroController.instance.gameObject);
        // (Silkbound) the skin the server gave this player before its hero was out (the waiting room's dress colour)
        if (_localSkinId != 0) UpdatePlayerSkin(HeroController.instance.gameObject, _localSkinId);
    }

    /// <summary>(Silkbound) The local player's skin id as the server last gave it, applied again to a new hero.</summary>
    private byte _localSkinId;

    /// <summary>
    /// This method loads the Sprint animation on the local player to ensure that whenever the animation
    /// library is copied for skin purposes, it doesn't lack the instantiations of that animation.
    ///
    /// Note: when expanding the skin system to more sprites, update this method as well.
    /// </summary>
    /// <param name="gameObject">The GameObject of the local player.</param>
    private void InitializeSpritesOnLocalPlayer(GameObject gameObject) {
        var spriteAnimator = gameObject.GetComponent<tk2dSpriteAnimator>();
        if (spriteAnimator == null) {
            Logger.Warn("Tried to initialize sprites on local player, but SpriteAnimator is null");
            return;
        }

        var firstSpriteFrame = spriteAnimator.GetClipByName("Sprint").frames[0];
        spriteAnimator.SetSprite(firstSpriteFrame.spriteCollection, firstSpriteFrame.spriteId);

        Logger.Debug("Initialized sprites on local player");
    }

    /// <summary>
    /// Update the player skin on the given player object with the given skin ID. An ID of 0 or an ID
    /// that doesn't have a valid skin loaded, will result in the default skin being loaded.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player to update.</param>
    /// <param name="skinId">The ID of the skin to apply.</param>
    public void UpdatePlayerSkin(GameObject playerObject, byte skinId) {
        if (playerObject == null) {
            return;
        }

        var playerSkin = _defaultPlayerSkin;
        var dressHue = DressColors.Hue(skinId);

        if (skinId != 0 && dressHue == null) {
            if (!_playerSkins.TryGetValue(skinId, out playerSkin)) {
                Logger.Warn($"Tried to update skin with ID: {skinId}, but there was no such skin loaded");

                playerSkin = _defaultPlayerSkin;
            }
        }

        if (playerSkin == null) {
            return;
        }

        // SetTextureInMaterialBlock(playerObject, playerSkin.KnightTexture);
        var spriteAnimator = playerObject.GetComponent<tk2dSpriteAnimator>();
        if (spriteAnimator == null) {
            Logger.Warn("Tried to update player skin, but SpriteAnimator is null");
            return;
        }

        if (playerSkin.HasHornetTexture) {
            spriteAnimator
                .GetClipByName("Idle")
                .frames[0]
                .spriteCollection
                .spriteDefinitions[0]
                .material
                .mainTexture = playerSkin.HornetTexture;
        }

        if (playerSkin.HasSprintTexture) {
            spriteAnimator
                .GetClipByName("Sprint")
                .frames[0]
                .spriteCollection
                .spriteDefinitions[0]
                .material
                .mainTexture = playerSkin.SprintTexture;
        }

        SetDressHue(spriteAnimator, dressHue);
        // the hero's own other sprites of Hornet herself: a tool's pose (Tool Hornet: the Linecaster's cast, charge and
        // fishing), the poison screw attack, the cursed bind; in the player's own game she was red through each of them
        foreach (var part in playerObject.GetComponentsInChildren<tk2dSpriteAnimator>(true)) {
            if (part != spriteAnimator && part.name.Contains("Hornet")) SetDressHue(part, dressHue);
        }
    }

    /// <summary>
    /// (Silkbound) The dress colour on the hero's sprite: the hero shader's hue shift, or none for the game's own red.
    /// Set on the sprite (tk2dSprite.EnableKeyword/SetFloat, as the game recolours its clockwork hatchlings), which
    /// gives every material it draws with an instance of its own: a crest's moves draw from that crest's own library
    /// (the Reaper's, the Wanderer's, the Seafarer's slashes), whose materials a hue set on the hero library's materials
    /// never reached, so the dress turned red for each of those moves and back after (user, 2026-12-17).
    /// </summary>
    private static void SetDressHue(tk2dSpriteAnimator spriteAnimator, float? hue) {
        // it runs in the hero's start hook, before the other players' Hornet is made from the hero: one sprite that threw
        // (a hero part never drawn) left that undone, and no other player showed at all
        try {
            SetDressHueOn(spriteAnimator, hue);
        } catch (System.Exception e) {
            Logger.Debug($"Dress colour not set on {spriteAnimator.name}: {e.GetBaseException().Message}");
        }
    }

    private static void SetDressHueOn(tk2dSpriteAnimator spriteAnimator, float? hue) {
        if (spriteAnimator.GetComponent<tk2dSprite>() is not { } sprite) return;
        // a player object not drawn yet has no collection, and the sprite's material update needs one: it threw there, the
        // dress never took, and the other player kept the copy of this game's own hero material (this player's colour)
        if (sprite.Collection == null && (spriteAnimator.Library?.GetClipByName("Idle") ?? spriteAnimator.Library?.clips?.FirstOrDefault(c => c?.frames is { Length: > 0 }))?.frames is [{ } first, ..]) {
            sprite.SetSprite(first.spriteCollection, first.spriteId);
        }
        if (sprite.Collection == null) return;
        if (hue is { } shift) {
            // each stores its value first, then updates the material: a sprite not built yet (a tool sprite still off:
            // the poison screw attack's) throws there, and takes both when it builds
            try { sprite.SetFloat(HueShiftId, shift); } catch (System.NullReferenceException) { }
            try { sprite.EnableKeyword("CAN_HUESHIFT"); } catch (System.NullReferenceException) { }
        } else {
            sprite.DisableKeyword("CAN_HUESHIFT");
        }
    }

    private static readonly int HueShiftId = Shader.PropertyToID("_HueShift");

    /// <summary>
    /// Updates the local player skin to the skin with the given ID.
    /// </summary>
    /// <param name="skinId">The ID of the skin to apply.</param>
    public void UpdateLocalPlayerSkin(byte skinId) {
        _localSkinId = skinId;
        var heroController = HeroController.instance;
        if (heroController == null) {
            Logger.Warn("Tried to update local player skin, but HeroController instance is null");
            return;
        }

        var localPlayerObject = heroController.gameObject;
        if (localPlayerObject == null) {
            Logger.Warn("Tried to update local player skin, but HeroController object is null");
            return;
        }

        UpdatePlayerSkin(localPlayerObject, skinId);
    }

    /// <summary>
    /// Reset the skin of the given player to the default skin.
    /// </summary>
    /// <param name="playerObject">The GameObject representing the player.</param>
    public void ResetPlayerSkin(GameObject? playerObject) {
        if (playerObject == null) {
            return;
        }
        
        UpdatePlayerSkin(playerObject, 0);
    }

    /// <summary>
    /// Reset the local player skin to the default skin.
    /// </summary>
    public void ResetLocalPlayerSkin() {
        UpdateLocalPlayerSkin(0);
    }

    /// <summary>
    /// Store the default player skin from the given hero controller.
    /// </summary>
    /// <param name="heroController">The HeroController instance.</param>
    private void StoreDefaultPlayerSkin(HeroController heroController) {
        var localPlayerObject = heroController.gameObject;
        var spriteAnimator = localPlayerObject.GetComponent<tk2dSpriteAnimator>();

        if (spriteAnimator == null) {
            return;
        }

        // Get the hornet and sprint texture from the sprite definitions of the respective animation clips
        // in the sprite animator of the local HeroController object
        var hornetTexture = spriteAnimator
            .GetClipByName("Idle")?
            .frames[0]?
            .spriteCollection
            .spriteDefinitions[0]?
            .material
            .mainTexture as Texture2D;
        var sprintTexture = spriteAnimator
            .GetClipByName("Sprint")?
            .frames[0]?
            .spriteCollection
            .spriteDefinitions[0]?
            .material
            .mainTexture as Texture2D;

        if (hornetTexture == null) {
            Logger.Warn("Tried to store default player skin, but hornet texture was null");
            return;
        }

        if (sprintTexture == null) {
            Logger.Warn("Tried to store default player skin, but sprint texture was null");
            return;
        }

        _defaultPlayerSkin = new PlayerSkin();
        _defaultPlayerSkin.SetHornetTexture(hornetTexture);
        _defaultPlayerSkin.SetSprintTexture(sprintTexture);
    }
}
