using System;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Chooses the ID of an entity the scene host spawns during play.
/// </summary>
/// <remarks>
/// Each host used to take the next free ID of its own counter, so after a change of host the new host could give a
/// projectile the ID of one the previous host had just spawned and that was still on its way to the other players.
/// Spawned entities now take IDs from a range of their own, split by the epoch of the host that spawns them: two
/// hosts of one room never draw from the same part of it, and the range lies above the IDs of the room's own
/// entities.
/// </remarks>
internal static class SpawnIds {
    /// <summary>The first ID of the range for spawned entities.</summary>
    public const ushort First = 0x8000;

    /// <summary>How many spawned entities one epoch can number.</summary>
    public const int PerEpoch = 512;

    /// <summary>How many epochs the range tells apart before a part is used again.</summary>
    private const int Epochs = (ushort.MaxValue + 1 - First) / PerEpoch;

    /// <summary>
    /// The first ID of the epoch's part that is not taken, or null when the whole part is taken.
    /// </summary>
    /// <param name="epoch">The epoch of the room this client hosts.</param>
    /// <param name="taken">Whether an ID already belongs to an entity.</param>
    public static ushort? Next(uint epoch, Func<ushort, bool> taken) {
        var start = First + (int) (epoch % Epochs) * PerEpoch;
        for (var id = start; id < start + PerEpoch; id++) {
            if (!taken((ushort) id)) return (ushort) id;
        }

        return null;
    }
}
