using System;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using SSMP.Api.Addon;

namespace SSMP.Game;

/// <summary>
/// (coop, Sea of Sorrow day) The game version two players must share to join: major.minor and a hash of PlayerData's
/// fields (names and types: the save the sync reads and writes), e.g. "1.1 3fa2c9". A hotfix that changes
/// neither still joins: on DLC day Game Pass got 1.1.33242 and Steam a 1.1.33339 hotfix (no save field, room or hooked
/// member changed). BossRule's "Silksong" addon sends it; ConnectInterface names it when a join is refused.
/// </summary>
public static partial class GameVersion {
    /// <summary>The major.minor part of a key ("1.1").</summary>
    public static string Release(string key) => key.Split(' ')[0];

    // ponytail: rooms aren't in the key (a hotfix adding a room without a save field would still join); add the
    // Addressables scene list to the hash if that ever happens
    internal static string Make(string appVersion, Type playerData) {
        var layout = string.Join(";", playerData
            .GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(f => f.FieldType.FullName + " " + f.Name)
            .OrderBy(s => s, StringComparer.Ordinal));
        using var sha = SHA256.Create();
        var hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(layout))).Replace("-", "").ToLowerInvariant();
        // As much of the hash as an addon's version carries: the login cuts a longer one, and
        // "1.1 (save 3fa2c9d1)" went out as "1.1 (save " for every save
        return $"{string.Join(".", appVersion.Split('.').Take(2))} {hash}"[..Addon.MaxVersionLength];
    }
}
