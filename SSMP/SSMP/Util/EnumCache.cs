using System;

namespace SSMP.Util;

/// <summary>
/// A helper class to cache properties of enum types to avoid repeating allocations and reflection overhead.
/// </summary>
/// <typeparam name="T">The enum type.</typeparam>
public static class EnumCache<T> where T : Enum {
    /// <summary>
    /// The number of values defined in the enum.
    /// </summary>
    public static readonly int Count = Enum.GetNames(typeof(T)).Length;

    /// <summary>
    /// (0.3.52) The values, as Enum.GetValues gives them: asked for several times a packet, that made a new array by
    /// reflection each time. Not to be changed.
    /// </summary>
    public static readonly T[] Values = (T[]) Enum.GetValues(typeof(T));
}
