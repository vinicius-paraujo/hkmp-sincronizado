using System;
using System.Collections.Generic;

namespace Hkmp.Networking.Packet;

/// <summary>
/// Lets packet data that carries several kinds of content report how many bytes each kind took, while the packet
/// writes it. Only for network statistics: what is reported never changes what is written.
/// </summary>
internal static class WrittenSizeSink {
    /// <summary>
    /// The sizes of the packet being written on this thread, or null when nothing is being measured.
    /// </summary>
    [ThreadStatic]
    private static Dictionary<string, int> _sizes;

    /// <summary>
    /// The kind of the packet data being written, which prefixes the parts it reports.
    /// </summary>
    [ThreadStatic]
    private static string _kind;

    /// <summary>
    /// Measure the parts of the given kind of data into the given sizes until <see cref="End"/>.
    /// </summary>
    public static void Begin(Dictionary<string, int> sizes, string kind) {
        _sizes = sizes;
        _kind = kind;
    }

    /// <summary>
    /// Stop measuring: what is written from now on reports nothing.
    /// </summary>
    public static void End() {
        _sizes = null;
        _kind = null;
    }

    /// <summary>
    /// Count bytes for one part of the data being written, keyed as the kind followed by the part.
    /// </summary>
    public static void Add(string part, int bytes) {
        if (_sizes == null) {
            return;
        }

        var key = $"{_kind}/{part}";
        _sizes.TryGetValue(key, out var total);
        _sizes[key] = total + bytes;
    }
}
