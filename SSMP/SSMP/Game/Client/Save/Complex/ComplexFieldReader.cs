using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace SSMP.Game.Client.Save.Complex;

/// <summary>
/// Reads the game's item containers (PlayerData fields such as Tools) into projections of their shared members.
/// </summary>
internal static class ComplexFieldReader {
    /// <summary>
    /// The shared members of every entry of the container, bools as 0 or 1. The same instance as <paramref name="last"/>
    /// while nothing changed: this is asked five times a second and hardly ever has.
    /// </summary>
    /// <param name="fieldName">A field name from <see cref="ComplexFieldSpecs.All"/>.</param>
    /// <param name="last">What was read before, or null.</param>
    public static Projection Read(string fieldName, Projection? last) {
        if (last != null) {
            var (spec, scratch, entries, same) = (ComplexFieldSpecs.All[fieldName], new Dictionary<string, int>(), 0, true);
            foreach (var (entry, data) in Entries(Container(fieldName))) {
                entries++;
                scratch.Clear();
                ReadMembers(spec, data, scratch);
                if (!last.TryGetValue(entry, out var known) || !Same(known, scratch)) {
                    same = false;
                    break;
                }
            }

            if (same && entries == last.Count) return last;
        }

        return Read(fieldName);
    }

    private static bool Same(Dictionary<string, int> a, Dictionary<string, int> b) {
        if (a.Count != b.Count) return false;
        foreach (var pair in a) if (!b.TryGetValue(pair.Key, out var value) || value != pair.Value) return false;
        return true;
    }

    /// <inheritdoc cref="Read(string, Projection)"/>
    public static Projection Read(string fieldName) {
        var spec = ComplexFieldSpecs.All[fieldName];
        var projection = new Projection();
        foreach (var (entry, data) in Entries(Container(fieldName))) {
            var members = new Dictionary<string, int>();
            ReadMembers(spec, data, members);
            projection[entry] = members;
        }

        return projection;
    }

    private static readonly Dictionary<(System.Type, string), FieldInfo?> Fields = new();

    /// <summary>The type's public field of that name, looked up once.</summary>
    private static FieldInfo? Field(System.Type type, string name) {
        lock (Fields) {
            return Fields.TryGetValue((type, name), out var field) ? field : Fields[(type, name)] = type.GetField(name);
        }
    }

    private static void ReadMembers(ComplexFieldSpec spec, object data, Dictionary<string, int> members) {
        foreach (var member in spec.SharedMembers.Keys) {
            if (Field(data.GetType(), member) is not { } field) continue;
            members[member] = field.GetValue(data) switch {
                bool flag => flag ? 1 : 0,
                int number => number,
                _ => 0
            };
        }

        if (data is ToolCrestsData.Data crest && crest.Slots != null) {
            for (int i = 0; i < crest.Slots.Count; i++)
                if (crest.Slots[i].IsUnlocked) members[ComplexFieldSpec.Slot(i)] = 1;
        }
    }

    /// <summary>
    /// The container object in the current PlayerData, or null.
    /// </summary>
    public static object? Container(string fieldName) =>
        Field(typeof(PlayerData), fieldName)?.GetValue(PlayerData.instance);

    /// <summary>
    /// The container's entries as (name, boxed data). The journal is a dictionary, the others are
    /// SerializableNamedLists with Enumerate().
    /// </summary>
    private static IEnumerable<(string Entry, object Data)> Entries(object? container) {
        switch (container) {
            case null:
                yield break;
            case EnemyJournalKillData journal:
                foreach (var pair in journal.Dictionary) {
                    yield return (pair.Key, pair.Value);
                }

                yield break;
        }

        if (container.GetType().GetMethod("Enumerate")?.Invoke(container, null) is not IEnumerable entries) {
            yield break;
        }

        PropertyInfo? key = null, value = null;
        foreach (var pair in entries) {
            key ??= pair.GetType().GetProperty("Key");
            value ??= pair.GetType().GetProperty("Value");
            if (key?.GetValue(pair) is string { Length: > 0 } name && value?.GetValue(pair) is { } data) {
                yield return (name, data);
            }
        }
    }
}
