using System;
using System.Collections.Generic;
using HutongGames.PlayMaker;
using UnityEngine;
using FsmHook = On.HutongGames.PlayMaker.Fsm;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Catches the events sent to originals kept switched off because another player hosts their room.
/// </summary>
/// <remarks>
/// A switched-off machine is not among the game's running machines, so an event sent to it is lost. The room's own
/// machines still run on this client and send such events, as a summoner alerting the enemy it releases. Each one is
/// handed to the entity, which keeps it until it takes the original over.
/// </remarks>
internal static class KeptOffEvents {
    /// <summary>Who keeps the events of each original, given the target machine's name or null for all.</summary>
    private static readonly Dictionary<GameObject, Action<string, FsmEvent>> Keepers =
        new Dictionary<GameObject, Action<string, FsmEvent>>();

    public static void Add(GameObject original, Action<string, FsmEvent> keep) {
        if (original != null) {
            Keepers[original] = keep;
        }
    }

    public static void Remove(GameObject original) {
        if (original != null) {
            Keepers.Remove(original);
        }
    }

    public static void RegisterHooks() {
        FsmHook.Event_FsmEventTarget_FsmEvent += OnEvent;
    }

    public static void DeregisterHooks() {
        FsmHook.Event_FsmEventTarget_FsmEvent -= OnEvent;
        Keepers.Clear();
    }

    private static void OnEvent(
        FsmHook.orig_Event_FsmEventTarget_FsmEvent orig,
        HutongGames.PlayMaker.Fsm self,
        FsmEventTarget eventTarget,
        FsmEvent fsmEvent
    ) {
        if (Keepers.Count > 0 && eventTarget != null && !FsmEvent.IsNullOrEmpty(fsmEvent)) {
            switch (eventTarget.target) {
                case FsmEventTarget.EventTarget.GameObject:
                    KeepFor(self.GetOwnerDefaultTarget(eventTarget.gameObject), null, fsmEvent,
                        eventTarget.sendToChildren.Value);
                    break;
                case FsmEventTarget.EventTarget.GameObjectFSM:
                    KeepFor(self.GetOwnerDefaultTarget(eventTarget.gameObject), eventTarget.fsmName.Value, fsmEvent,
                        false);
                    break;
                case FsmEventTarget.EventTarget.BroadcastAll:
                    // An event to every running machine, as an arena closing its gates, misses every switched-off one.
                    foreach (var pair in new List<KeyValuePair<GameObject, Action<string, FsmEvent>>>(Keepers)) {
                        if (pair.Key != null && !pair.Key.activeInHierarchy) pair.Value(null, fsmEvent);
                    }
                    break;
            }
        }

        orig(self, eventTarget, fsmEvent);
    }

    private static void KeepFor(GameObject target, string fsmName, FsmEvent fsmEvent, bool children) {
        if (target == null) {
            return;
        }

        // Only a switched-off machine misses the event; a running one receives it from the game itself.
        if (!target.activeInHierarchy && Keepers.TryGetValue(target, out var keep)) {
            keep(fsmName, fsmEvent);
        }

        if (!children) {
            return;
        }

        foreach (Transform child in target.transform) {
            KeepFor(child.gameObject, fsmName, fsmEvent, true);
        }
    }
}
