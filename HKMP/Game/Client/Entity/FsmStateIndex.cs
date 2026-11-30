namespace Hkmp.Game.Client.Entity;

/// <summary>
/// How the state of a machine travels: its index among the machine's states, or a reserved value when the machine has
/// no active state, as a summoner that switched itself off. Without that value the players following the host would
/// keep the last named state the host had, and take it as where the machine is.
/// </summary>
internal static class FsmStateIndex {
    /// <summary>The value sent for a machine with no active state.</summary>
    public const byte NoState = byte.MaxValue;

    /// <summary>The value to send for the given index of the active state, or -1 without one.</summary>
    public static byte Encode(int index) => index < 0 || index >= NoState ? NoState : (byte) index;

    /// <summary>Whether a received value names a state of a machine with the given number of states.</summary>
    public static bool Names(byte value, int stateCount) => value != NoState && value < stateCount;
}
