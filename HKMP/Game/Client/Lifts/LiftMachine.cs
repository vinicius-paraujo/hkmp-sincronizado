using System.Linq;
using Hkmp.Util;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Game.Client.Lifts;

/// <summary>
/// The 'Lift Control' machine of a two-stop lift, such as the stagway lifts. It rests in 'Up' or 'Down' and leaves
/// its stop on the event 'TOUCHED', which the game sends when the knight lands on the lift, or when the knight is on
/// the other floor: a comparison of his height in the resting states.
/// </summary>
internal sealed class LiftMachine {
    /// <summary>The name of the machine.</summary>
    public const string FsmName = "Lift Control";

    private const string TopState = "Up";
    private const string BottomState = "Down";
    private const string TouchedEvent = "TOUCHED";
    private const string HeroHeight = "Hero Y";

    /// <summary>The objects whose machine has this shape: the stagway and Crystal Peak lifts.</summary>
    private static readonly string[] Lifts = { "Stag Lift", "Mines Lift", "Mines Exit Lift" };

    private readonly PlayMakerFSM _fsm;

    private LiftMachine(PlayMakerFSM fsm, float split, float bottomY) {
        _fsm = fsm;
        Split = split;
        BottomY = bottomY;
    }

    /// <summary>The knight's height that splits the two floors.</summary>
    public float Split { get; }

    /// <summary>The height of the lift's position at its bottom stop.</summary>
    public float BottomY { get; }

    /// <summary>The state the machine is in.</summary>
    public string State => _fsm.ActiveStateName;

    /// <summary>Whether the lift rests at a stop, where it can be sent off.</summary>
    public bool Resting => State is TopState or BottomState;

    /// <summary>Whether the lift rests at its top stop.</summary>
    public bool AtTop => State == TopState;

    /// <summary>The machine's own record of the stop it rests at, which decides where it goes when sent off.</summary>
    public bool IsDown => _fsm.FsmVariables.FindFsmBool("Is Down")?.Value ?? false;

    /// <summary>Sends the lift off its stop, as the knight landing on it does.</summary>
    public void SendOff() => _fsm.SendEvent(TouchedEvent);

    /// <summary>
    /// The machine of the given lift object, or null if it has none of the two-stop shape.
    /// </summary>
    public static LiftMachine Of(GameObject lift) {
        if (lift == null) return null;
        var fsm = lift.GetComponents<PlayMakerFSM>().FirstOrDefault(machine => machine.Fsm.Name == FsmName);
        if (fsm == null || !IsTwoStopLift(fsm)) return null;
        var compare = HeightCompare(fsm, TopState);
        var bottom = fsm.FsmVariables.FindFsmFloat("Bot Start Y");
        if (compare == null || bottom == null) return null;
        return new LiftMachine(fsm, compare.float2.Value, bottom.Value);
    }

    /// <summary>
    /// Switches off the game's rule that a resting lift goes to the floor its knight is on. In a room with several
    /// players the scene host's knight would be the only one the lift follows; the lift then follows every player.
    /// </summary>
    /// <returns>How many comparisons were switched off now.</returns>
    public int StopFollowingTheKnight() => StopFollowingTheKnight(_fsm);

    /// <inheritdoc cref="StopFollowingTheKnight()"/>
    public static int StopFollowingTheKnight(PlayMakerFSM fsm) {
        var count = 0;
        foreach (var stateName in new[] { TopState, BottomState }) {
            var compare = HeightCompare(fsm, stateName);
            if (compare == null || !compare.Enabled) continue;
            compare.Enabled = false;
            count++;
        }

        return count;
    }

    /// <summary>Whether the given machine is the 'Lift Control' of a two-stop lift.</summary>
    public static bool IsTwoStopLift(PlayMakerFSM fsm) =>
        fsm.Fsm.Name == FsmName && Lifts.Any(name => fsm.gameObject.name.StartsWith(name));

    private static FloatCompare HeightCompare(PlayMakerFSM fsm, string stateName) =>
        fsm.GetState(stateName)?.Actions.OfType<FloatCompare>().FirstOrDefault(compare => compare.float1.Name == HeroHeight);
}
