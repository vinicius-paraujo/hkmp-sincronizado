using System.Collections.Generic;

namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// When a lift at rest leaves its stop for the other floor. In the game a lift follows its knight: resting at the
/// top, it goes down once the knight is under a set height, and resting at the bottom, up once he is over it. With
/// several players on both floors that rule would send it back and forth, so the lift leaves a floor only when nobody
/// is left on it and somebody is on the other one. With one player it is the game's own rule.
/// </summary>
internal static class LiftFloors {
    /// <summary>
    /// Whether a lift resting at the given stop leaves it, given the height that splits the floors and the heights of
    /// the players in the room.
    /// </summary>
    public static bool Leaves(bool atTop, float split, IEnumerable<float> heights) {
        var onThisFloor = false;
        var onTheOther = false;
        foreach (var height in heights) {
            var above = height > split;
            if (above == atTop) onThisFloor = true;
            else onTheOther = true;
        }

        return onTheOther && !onThisFloor;
    }
}
