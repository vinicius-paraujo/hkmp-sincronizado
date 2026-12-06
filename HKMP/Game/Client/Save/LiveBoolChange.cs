using System.Collections.Generic;
using System.Reflection;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using Modding;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Game.Client.Save;

/// <summary>
/// Applies a persistent bool that another player changed to an object already loaded in the room. Setting the
/// object's field is not enough: the game shows the change only when the object breaks or activates itself, or when
/// the room loads and the saved value goes through the object's own load handler. Without this, a wall broken by
/// another player stays whole and solid for everyone already in the room, and can no longer be broken there.
/// </summary>
internal static class LiveBoolChange {
    private static readonly FieldInfo SetSaveStateField = typeof(PersistentBoolItem).GetField(
        nameof(PersistentBoolItem.OnSetSaveState),
        BindingFlags.Instance | BindingFlags.NonPublic
    );

    /// <summary>
    /// State machines whose saved value belongs to a fight: arenas, boss camera locks and spawns that the fight
    /// synchronisation drives. Moving them to their final state while a fight runs would end it for the players inside.
    /// </summary>
    private static readonly HashSet<string> FightMachines = [
        "Battle Control",
        "Battle Scene",
        "Destroy",
        "activate",
        "Spawn Control",
        "ghost_npc_death",
        "Deactivate",
        "destroy camlock"
    ];

    /// <summary>
    /// Sets the "Activated" value of a state machine and, when it becomes true, moves the machine to the state it
    /// would be in had the room loaded with the value already true. The machines read the value once, right after the
    /// room starts, and go to that state; a machine that has passed that point ignores the value, so a floor broken
    /// or a lever pulled by another player would stay as it was for everyone already in the room. A machine that has
    /// not read the value yet is left to read it.
    /// </summary>
    public static void StateMachine(PlayMakerFSM fsm, FsmBool activated, bool value) {
        // A machine that set the value itself is already on its way, such as a chest still playing its opening; the
        // server's echo of that value must not cut it short.
        var setHere = activated.Value;
        activated.Value = value;
        if (setHere) {
            return;
        }

        // A machine of a room already left is destroyed; the value is kept for nothing, and there is nothing to move.
        if (fsm == null) {
            return;
        }

        if (!value || FightMachines.Contains(fsm.FsmName)) {
            return;
        }

        if (!FindActivatedState(fsm, out var check, out var target)) {
            return;
        }

        var current = fsm.ActiveStateName;
        if (current == target || current == check || current == fsm.Fsm.StartState || LeadsTo(fsm, current, check)) {
            return;
        }

        Logger.Info($"Moving {fsm.gameObject.name} ({fsm.FsmName}) from {current} to {target}, activated by another player");
        fsm.SetState(target);
    }

    /// <summary>
    /// Finds the state that tests "Activated" and the state it goes to when the value is true.
    /// </summary>
    private static bool FindActivatedState(PlayMakerFSM fsm, out string check, out string target) {
        foreach (var state in fsm.FsmStates) {
            foreach (var action in state.Actions) {
                if (action is not BoolTest test || test.boolVariable?.Name != "Activated" || test.isTrue == null) {
                    continue;
                }

                foreach (var transition in state.Transitions) {
                    if (transition.EventName == test.isTrue.Name) {
                        check = state.Name;
                        target = transition.ToState;
                        return true;
                    }
                }
            }
        }

        check = null;
        target = null;
        return false;
    }

    /// <summary>
    /// Whether the given state goes straight to the state that tests "Activated", as the pause at the start does.
    /// </summary>
    private static bool LeadsTo(PlayMakerFSM fsm, string from, string to) {
        foreach (var state in fsm.FsmStates) {
            if (state.Name != from) {
                continue;
            }

            foreach (var transition in state.Transitions) {
                if (transition.ToState == to) {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Breaks the wall as if hit, with its debris, when the value becomes true. A wall that is broken already is left
    /// as it is.
    /// </summary>
    public static void Breakable(Breakable breakable, bool value) {
        if (value) {
            breakable.BreakSelf();
            return;
        }

        ReflectionHelper.SetField(breakable, "isBroken", false);
    }

    /// <summary>
    /// Runs the object's own load handler, the same one the game runs when the room loads with the saved value, so
    /// the object looks as it would to a player entering the room afterwards.
    /// </summary>
    public static void ThroughLoadHandler(PersistentBoolItem item, bool value) {
        if (SetSaveStateField?.GetValue(item) is PersistentBoolItem.BoolEvent handler) {
            handler(value);
            return;
        }

        Logger.Warn($"No load handler on persistent bool {item.name}, the change shows on the next room load");
    }

    /// <summary>
    /// Shows a vine platform as fallen when another player cut it. Another player's nail also cuts the vine in this
    /// game, so the platform may already be falling here: it is left to land by itself, since the load handler turns
    /// its collider off and a platform still falling would then drop through the floor and out of the room.
    /// </summary>
    public static void VinePlatform(VinePlatform platform, PersistentBoolItem item, bool value) {
        if (value && Falling(platform)) {
            return;
        }

        ThroughLoadHandler(item, value);
    }

    /// <summary>
    /// Whether a vine platform is cut: landed, or falling since its vine was cut. The game marks it only when it
    /// lands, so a value received while it falls would otherwise read as not cut yet and be sent back as false.
    /// </summary>
    public static bool VineCut(VinePlatform platform) {
        return ReflectionHelper.GetField<VinePlatform, bool>(platform, "activated") || Falling(platform);
    }

    /// <summary>
    /// Leaves a vine hanging on a platform already shown as fallen, because another player cut it, uncut. Another
    /// player's nail still reaches the vine in this game, and cutting it would drop the fallen platform, its
    /// collider already off, through the floor and out of the room.
    /// </summary>
    public static void OnVineCut(On.VinePlatformCut.orig_Cut orig, VinePlatformCut self) {
        var platform = self.GetComponentInParent<VinePlatform>();
        if (platform != null && ReflectionHelper.GetField<VinePlatform, bool>(platform, "activated") && !Falling(platform)) {
            return;
        }

        orig(self);
    }

    // Only cutting the vine lets the body fall; it is kinematic while hanging and again once landed.
    private static bool Falling(VinePlatform platform) {
        var body = platform.GetComponent<UnityEngine.Rigidbody2D>();
        return body != null && !body.isKinematic;
    }

    /// <summary>
    /// Hides a dream orb collected by another player and takes it off its plant's count, without the essence and
    /// effects of collecting it. Its load handler applies only once per room load, so it cannot be used here.
    /// </summary>
    public static void DreamPlantOrb(DreamPlantOrb orb, bool value) {
        if (!value) {
            ReflectionHelper.SetField(orb, "pickedUp", false);
            return;
        }

        if (ReflectionHelper.GetField<DreamPlantOrb, bool>(orb, "pickedUp")) {
            return;
        }

        ReflectionHelper.CallMethod(orb, "Disable");
    }
}
