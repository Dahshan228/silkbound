using System;
using SSMP.Networking.Client;
using SSMP.Networking.Packet.Data;
using UnityEngine;

namespace SSMP.Game.Client.Entity.Component;

/// <summary>
/// (0.3.52) Which of an enemy's looping particle effects are on. A stop its script gave before the friend's game had the
/// copy never reached it: the Watcher at the Edge, woken once before, shakes off the sand he sleeps under as the first
/// player comes in, and the one who came after saw him behind blowing sand all fight. Sent once it has settled, as
/// <see cref="TintComponent"/>'s colour is: what a state plays for a moment the copy plays itself.
/// </summary>
internal class LoopingEffectsComponent : EntityComponent {
    /// <summary>How long the effects must stay as they are to count as settled.</summary>
    private const float SettledAfter = 0.25f;

    /// <summary>How long a copy's effect may differ before it is put right: one that came on with its object, later.</summary>
    private const float DiffersFor = 0.75f;

    private readonly ParticleSystem[] _host;
    private readonly ParticleSystem?[] _client;
    private readonly bool[] _last;
    private readonly bool[] _sent;
    private readonly float[] _differsSince;

    private bool _everSent;
    private float _since;
    private float _nextHold;

    /// <summary>The effects of the game that runs the enemy, as last heard; null before.</summary>
    private bool[]? _heard;

    /// <summary>This game took the enemy over: its original's effects, begun afresh with it, become the copy's.</summary>
    private bool _takesOver;

    /// <param name="netClient">The net client.</param>
    /// <param name="entityId">The entity's ID.</param>
    /// <param name="gameObject">The original and the copy.</param>
    /// <param name="host">The original's looping effects.</param>
    /// <param name="client">The copy's, each at its original's place, null for one it lacks.</param>
    public LoopingEffectsComponent(NetClient netClient, ushort entityId, HostClientPair<GameObject> gameObject,
        ParticleSystem[] host, ParticleSystem?[] client) : base(netClient, entityId, gameObject) {
        _host = host;
        _client = client;
        _last = new bool[host.Length];
        _sent = new bool[host.Length];
        _differsSince = new float[host.Length];
    }

    /// <inheritdoc />
    public override void OnUpdate() {
        if (IsControlled || GameObject.Host == null) return;
        if (_takesOver && GameObject.Host.activeInHierarchy) {
            _takesOver = false;
            if (_heard != null) for (var i = 0; i < _host.Length; i++) Set(_host[i], _heard[i]);
        }

        for (var i = 0; i < _host.Length; i++) {
            var on = IsOn(_host[i]);
            if (on == _last[i]) continue;
            _last[i] = on;
            _since = Time.time;
        }

        if (Time.time - _since < SettledAfter || _everSent && _last.AsSpan().SequenceEqual(_sent)) return;
        _everSent = true;
        Array.Copy(_last, _sent, _last.Length);
        var data = new EntityNetworkData { Type = EntityComponentType.LoopingEffects };
        data.Packet.Write((byte) _last.Length);
        foreach (var on in _last) data.Packet.Write(on);
        SendData(data);
    }

    /// <inheritdoc />
    protected override void InitializeHost() {
        _everSent = false;
        _takesOver = _heard != null;
        _since = Time.time;
    }

    /// <inheritdoc />
    public override void Update(EntityNetworkData data, bool alreadyInSceneUpdate) {
        var count = data.Packet.ReadByte();
        var heard = new bool[_host.Length];
        for (var i = 0; i < count; i++) {
            var on = data.Packet.ReadBool();
            if (i < heard.Length) heard[i] = on;
        }

        var before = _heard;
        _heard = heard;
        if (!IsControlled) return;
        // only what this is about: another may be on for a moment, by the copy's own replay
        for (var i = 0; i < _client.Length; i++) if (before == null || before[i] != heard[i]) Set(_client[i], heard[i]);
    }

    /// <summary>Each frame on a copy: an effect that came on with its object after the word on it is put right too.</summary>
    public void Hold() {
        if (_heard == null || Time.time < _nextHold) return;
        _nextHold = Time.time + SettledAfter;
        for (var i = 0; i < _client.Length; i++) {
            if (_client[i] is not { } effect || !effect || !effect.gameObject.activeInHierarchy || IsOn(effect) == _heard[i]) {
                _differsSince[i] = 0f;
            } else if (_differsSince[i] == 0f) {
                _differsSince[i] = Time.time;
            } else if (Time.time - _differsSince[i] >= DiffersFor) {
                _differsSince[i] = 0f;
                Set(effect, _heard[i]);
            }
        }
    }

    private static bool IsOn(ParticleSystem? effect) => effect != null && effect.gameObject.activeInHierarchy && effect.isEmitting;

    // its children are effects of their own here
    private void Set(ParticleSystem? effect, bool on) {
        if (effect == null || !effect.gameObject.activeInHierarchy || effect.isEmitting == on) return;
        // (0.3.53) one a death stopped and left behind in the room stays off: the last word before the death was "on", and
        // the Court of Craws rained feathers in the friend's game wherever a craw had died
        if (on && !IsPartOf(effect, GameObject.Host) && !IsPartOf(effect, GameObject.Client)) return;
        if (on) effect.Play(false);
        else effect.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    private static bool IsPartOf(ParticleSystem effect, GameObject? enemy) => enemy != null && effect.transform.IsChildOf(enemy.transform);

    /// <inheritdoc />
    public override void Destroy() {
    }
}
