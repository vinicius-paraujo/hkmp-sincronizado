using System.Reflection;
using HutongGames.PlayMaker;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Carries the time a state already ran into a state entered again at a change of scene host.
/// </summary>
/// <remarks>
/// A new scene host resumes a machine by entering its current state again, which starts the state's waits from zero.
/// A state that ends when its wait runs out, such as False Knight waiting with its head out before getting up, would
/// then never end while the role keeps moving faster than the wait. The waits therefore go on from the time the state
/// already ran on the previous host.
/// </remarks>
internal static class HandoverTimers {
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>
    /// Moves every wait of the state forward by the given time, as if it had been counting since the state began.
    /// </summary>
    /// <param name="state">The state just entered again.</param>
    /// <param name="elapsed">How long the state already ran, in seconds.</param>
    /// <param name="countsTime">Whether an action is a wait whose timer counts up the time in the state. A field
    /// named timer alone does not say so: an action can count down in it, or keep something else there.</param>
    /// <returns>How many waits were moved forward.</returns>
    public static int Advance(FsmState state, float elapsed, System.Func<FsmStateAction, bool> countsTime) {
        if (state == null || elapsed <= 0f) return 0;

        var moved = 0;
        foreach (var action in state.Actions) {
            // Waits keep their count in a private timer, and those that count real time also in a start time.
            var type = action.GetType();
            var timer = type.GetField("timer", Private);
            if (timer == null || timer.FieldType != typeof(float) || !action.Active || !countsTime(action)) continue;

            timer.SetValue(action, (float) timer.GetValue(action) + elapsed);
            var start = type.GetField("startTime", Private);
            if (start != null && start.FieldType == typeof(float)) {
                start.SetValue(action, (float) start.GetValue(action) - elapsed);
            }
            moved++;
        }

        return moved;
    }

    /// <summary>The game time in which the states' entry is recorded.</summary>
    public static float Now => Time.time;
}
