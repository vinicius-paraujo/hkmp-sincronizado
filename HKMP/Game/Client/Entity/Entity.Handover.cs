using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Hkmp.Collection;
using Hkmp.Fsm;
using Hkmp.Game.Client.Entity.Action;
using Hkmp.Game.Client.Entity.Component;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using HutongGames.PlayMaker;
using Modding;
using On.HutongGames.PlayMaker.Actions;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;
using Vector2 = Hkmp.Math.Vector2;

namespace Hkmp.Game.Client.Entity;
/// <summary>
/// Moves an entity between the roles when the scene host changes.
/// </summary>
internal partial class Entity {
    /// <summary>
    /// Makes the entity a client entity again if the server moved the scene host role away from this player while
    /// it was stalled. The client copy takes over where the host object was and follows the new host from then on.
    /// </summary>
    public void MakeClient() {
        Logger.Info($"Making entity ({Id}, {Type}) a client entity");

        _keptEvents.Clear();

        ActivateGameObject.DoActivateGameObject -= OnDoActivateGameObject;

        HandBodyToReplica();
        AdoptReplicaRole();
    }

    /// <summary>
    /// Keeps the body this client last showed, before it hands any entity of the room to the replicas. Called for
    /// every entity of the room before any of them is made a client entity.
    /// </summary>
    /// <remarks>
    /// A later handover uses what the next host shows, which replaces this as soon as it arrives. Until then the body
    /// this client last showed is the latest real one: the role can return before the next host reports, and the
    /// replica's body, without its collider or physics, would then stand in for the entity. Read after the entity's
    /// parent was handed over, the body counted as hidden, since the parent's original was already switched off:
    /// a Mantis Lord taken back that way stayed switched off in the middle of its attack, and the fight never ended.
    /// </remarks>
    public void KeepLastBody() {
        _bodyState = Object.Host != null ? BodyState.Of(Object.Host, IsCarried(Object.Host), OriginalIsDetached()) : null;
    }

    /// <summary>
    /// Puts the replica where the original is, as it is shown, and switches the original off.
    /// </summary>
    private void HandBodyToReplica() {
        if (Object.Host != null && Object.Client != null) {
            var hostActive = _hasParent ? Object.Host.activeSelf : Object.Host.activeInHierarchy;
            // If the role returns before the new host moves this entity, the handover must not use an older position
            _detached = OriginalIsDetached();
            _receivedPosition = UsesParentSpace ? Object.Host.transform.localPosition : Object.Host.transform.position;
            _hasReceivedPosition = true;
            // That position is inside the carrier while the body is carried, which a later handover must know.
            _carriedWhenHandedOver = IsCarried(Object.Host);
            _handedOverPosition = _receivedPosition;
            MatchHierarchy(Object.Client, _declaredReplicaParent, _detached);
            Object.Client.transform.position = Object.Host.transform.position;
            // Inside its parent the replica takes the original's own scale; the world scale would add the parent's
            // scale once more at every change of host.
            Object.Client.transform.localScale = UsesParentSpace ? Object.Host.transform.localScale : Object.Host.transform.lossyScale;
            // A state only this client ran can have switched the drawing on, as False Knight's fall does; a replica
            // left undrawn would hide the body when it stands in for a body state that has not arrived.
            var hostRenderer = Object.Host.GetComponent<MeshRenderer>();
            var clientRenderer = Object.Client.GetComponent<MeshRenderer>();
            if (hostRenderer != null && clientRenderer != null) clientRenderer.enabled = hostRenderer.enabled;
            // The replica was copied when the room started, and the host that switches children on never hears its
            // own report of it: the Mantis Lords' cage brought its walls down here, and the replica stood in without
            // them, so the whole arena vanished at every handover away from this client. Children the replica no
            // longer has, such as death effects removed from it, are left out.
            BodyChildren.Apply(Object.Client, BodyChildren.Read(Object.Host));
            // Drawn as the original is, its children included: what machines and effects set on the drawing ran on
            // the original only, such as a mask faded to clear or a clip that ended on its last frame.
            BodyLooks.Of(Object.Host).ApplyTo(Object.Client, exact: true, AllowClientAnimation);
            CopyInvincibility(Object.Host, Object.Client);
            if (!_model.KeepsOriginalOn) MachineKeepingSwitch.SetActive(Object.Host, false);
            Object.Client.SetActive(hostActive);
        } else if (Object.Host != null && !_model.KeepsOriginalOn) {
            Object.Host.SetActive(false);
        }
    }

    /// <summary>
    /// Gives the replica the original's invincibility. The replica hears of a change only from another host, and
    /// the next host announces none while its value stays as this client left it: Uumuu, made invincible again here
    /// as it recovered, kept taking hits on the replica of this client that handed it over.
    /// </summary>
    private static void CopyInvincibility(GameObject original, GameObject replica) {
        var from = original.GetComponent<HealthManager>();
        var to = replica.GetComponent<HealthManager>();
        if (from == null || to == null) return;
        to.IsInvincible = from.IsInvincible;
        to.InvincibleFromDirection = from.InvincibleFromDirection;
    }

    /// <summary>
    /// From here on the replica follows the new scene host.
    /// </summary>
    private void AdoptReplicaRole() {
        SwitchRole(host: false);

        foreach (var component in _components.Values) {
            component.IsControlled = true;
        }
    }

    /// <summary>
    /// Makes the entity a host entity if the client user became the scene host.
    /// </summary>
    /// <remarks>
    /// This is the first of two phases. Every entity of the room is prepared before any of them enters its states
    /// again in <see cref="ReenterAfterHandover"/>, so no machine runs while another one, such as the boss a
    /// projectile reports to, is not ready yet.
    /// </remarks>
    /// <param name="deaths">The entities of the room known to be dead, from the server's authority over it.</param>
    public void MakeHost(KnownDeaths deaths) {
        Logger.Info($"Making entity ({Id}, {Type}) a host entity");

        // What this client published the last time it hosted says nothing to the players now following it: the body
        // is sent again on the first update, even if it looks the same, so the next host never takes over without it.
        _publishedBodyState = null;
        _publishedBodyStateAt = 0f;
        _lastVelocity = null;

        _awaitsReentry = false;
        if (!_model.ResumesAtHandover) {
            PrepareCatchUp();
            return;
        }

        // A dead entity comes first: its replica can already be gone, and the paths below for a missing object only
        // switch the original off, which left it alive for the game.
        if (TakesOverDead(deaths) || EndsWithoutTakingOver()) {
            _keptEvents.Clear();
            return;
        }

        PlaceBody();
        RestoreActivity();
        AdoptHostRole();
        ResumeAnimation();
        PrepareMachines();
        // After the machines: a first initialization sets up the body as the room starts it, such as Brooding
        // Mawlek's gravity of 0 while it hangs asleep, and the previous host's body must replace that setup.
        RestorePhysicsBody();
        _awaitsReentry = true;
    }

    /// <summary>
    /// The second phase of taking an entity over: enters each machine in its snapshot state again and settles the
    /// body. Called once every entity of the room was prepared by <see cref="MakeHost"/>.
    /// </summary>
    public void ReenterAfterHandover() {
        if (!_awaitsReentry) {
            return;
        }

        _awaitsReentry = false;
        if (!_model.ResumesAtHandover) {
            CatchUp();
            return;
        }

        ReenterMachines();
        SettleBody();
        DeliverKeptEvents();
    }

    /// <summary>Whether <see cref="MakeHost"/> prepared this entity and its machines still have to enter again.</summary>
    private bool _awaitsReentry;

    /// <summary>
    /// Whether this client's carrier released the body before the handover in progress, while the previous host still
    /// carried it.
    /// </summary>
    private bool _releasedHere;

    /// <summary>
    /// Whether the original was inside its carrier when this client last handed the body to the replica, which is
    /// where the position kept then was taken.
    /// </summary>
    private bool _carriedWhenHandedOver;

    /// <summary>
    /// Where this client left the original, in the space it is placed in, when it last handed the body to the
    /// replica; null before the first time.
    /// </summary>
    private Vector3? _handedOverPosition;

    /// <summary>
    /// Whether this client's own machines moved the original while the replica stood in for it, as noted when the
    /// handover in progress began.
    /// </summary>
    private bool _movedWhileFollowed;

    /// <summary>
    /// Notes whether this client's own machines moved the original while the replica stood in for it. Called for
    /// every entity of the room before any of them is taken over.
    /// </summary>
    /// <remarks>
    /// Taking an entity over switches its original on, and a machine that restarts when switched on can move other
    /// entities from its start state: False Knight's goes through 'Dormant', which lifts his head out of the room.
    /// Measured after that, the head counted as moved by this client and stayed out of reach. Only what happened
    /// before the handover counts.
    /// </remarks>
    public void NoteMoveWhileFollowed() {
        _movedWhileFollowed = false;
        if (Object?.Host == null || !_handedOverPosition.HasValue) return;

        // The position was kept in the space the original was in when this client handed it over, which is the
        // hierarchy it still has until the handover changes it.
        var current = _hasParent && !OriginalIsDetached()
            ? Object.Host.transform.localPosition
            : Object.Host.transform.position;
        _movedWhileFollowed = HandoverPosition.MovedHere(handedOver: true,
            distance: Vector3.Distance(current, _handedOverPosition.Value), keptOn: _model.KeepsOriginalOn,
            carriedHere: IsCarried(Object.Host));
    }

    /// <summary>
    /// The body state a handover in progress applies: the previous host's, or the replica's when none arrived.
    /// </summary>
    private BodyState _handoverBodyState;

    /// <summary>
    /// Handles the entities there is nothing to take over for, and says whether one of them was this one.
    /// </summary>
    private bool EndsWithoutTakingOver() {
        // A projectile or other body spawned during play cannot be resumed: what drives it, such as its flight
        // and lifetime, ran on the previous host only, so it would hang in place and keep hurting players. It is
        // ended instead, and reported inactive so nobody entering the room later receives it again. Spawned
        // enemies, which have health, are taken over like any other.
        if (SpawnedDuringPlay && Object.Host != null && Object.Host.GetComponent<HealthManager>() == null) {
            Logger.Info($"  Spawned entity ({Id}, {Type}) ended at the handover");
            Object.Host.SetActive(false);
            Object.Client?.SetActive(false);
            SwitchRole(host: true);
            foreach (var component in _components.Values) {
                component.IsControlled = false;
            }

            _lastIsActive = false;
            _netClient.UpdateManager.UpdateEntityIsActive(Id, false);
            return true;
        }

        // If the client object is null, we don't have to care about doing anything for the host object anymore
        if (Object.Client == null) {
            if (Object.Host != null) {
                Object.Host.SetActive(false);
            }

            SwitchRole(host: true);

            foreach (var component in _components.Values) {
                component.IsControlled = false;
            }

            Logger.Debug("  Client object null, enabling host object and returning");
            return true;
        }

        // The host object can be destroyed while the client object still exists, for example when a battle
        // scene destroys its enemies on the previous scene host. There is nothing left to hand over then.
        if (Object.Host == null) {
            Object.Client.SetActive(false);

            SwitchRole(host: true);

            foreach (var component in _components.Values) {
                component.IsControlled = false;
            }

            Logger.Debug("  Host object null, disabling client object and returning");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Takes over a dead entity dead: the original stays switched off and dead, and its machines are not resumed.
    /// </summary>
    /// <remarks>
    /// The server's list decides, and so does the original's own death on this client, since a player that killed
    /// the entity while hosting has it dead before the server's list reaches it.
    /// </remarks>
    /// <param name="deaths">The entities of the room known to be dead.</param>
    /// <returns>Whether the entity was dead.</returns>
    private bool TakesOverDead(KnownDeaths deaths) {
        if (Object.Host == null || !_components.TryGetValue(EntityComponentType.Health, out var component)
            || !(component is HealthManagerComponent health)) {
            return false;
        }

        // Logged for every entity taken over, so a trace shows whether the original and the server counted it dead.
        Logger.Info($"  Entity ({Id}, {Type}) at the handover: {health.OriginalState}, known dead: {deaths.Contains(Id)}");
        if (!deaths.Contains(Id) && !health.OriginalDied) {
            return false;
        }

        if (Object.Client != null) {
            Object.Client.SetActive(false);
        }

        Object.Host.SetActive(false);
        AdoptHostRole();
        health.AdoptDeath();
        Logger.Info($"  Entity ({Id}, {Type}) was taken over dead");
        return true;
    }

    /// <summary>
    /// Places the original where the previous scene host last showed the entity, at the same scale.
    /// </summary>
    private void PlaceBody() {
        var releasedHere = _releasedHere = Object.Host != null && HandoverActivity.ReleasedHere(
            HandoverActivity.LastKnownCarried(_bodyState?.Carried, _carriedWhenHandedOver), IsCarried(Object.Host));
        if (releasedHere) {
            Logger.Info($"  Entity ({Id}, {Type}) was released here by its carrier, which the previous host had not " +
                        "done yet; it stays where it was released");
        }

        // A child the game took out of its parent on the previous host is taken out here too, before it is placed,
        // or it would be placed relative to the parent and follow it.
        // Without a body state from the previous host, what this client last knew holds: a summoned enemy the game
        // took out of its summoner stays out of it, or its room position would be placed relative to the summoner.
        _detached = _bodyState?.Detached ?? _detached;
        MatchHierarchy(Object.Host, _declaredParent, _detached);

        if (Object.Host != null && !releasedHere && _movedWhileFollowed) {
            Logger.Info($"  Entity ({Id}, {Type}) was moved here while the replica stood in for it; it stays " +
                        "where this client's machines put it");
            releasedHere = true;
        }

        if (UsesParentSpace) {
            Logger.Debug("  Entity has parent, only setting local transform");

            Object.Host.transform.localPosition = _lastPosition = HandoverPosition.Choose(_hasReceivedPosition,
                _receivedPosition, _initialPosition, releasedHere, Object.Host.transform.localPosition);
            Object.Host.transform.localScale = _lastScale = Object.Client.transform.localScale;
        } else {
            Logger.Debug("  Entity has no parent, calculating transform");

            var clientPos = HandoverPosition.Choose(_hasReceivedPosition, _receivedPosition, _initialPosition,
                releasedHere, Object.Host.transform.position);
            Logger.Info($"  Entity ({Id}, {Type}) placed at {(UnityEngine.Vector2) clientPos}; received {(_hasReceivedPosition ? ((UnityEngine.Vector2) _receivedPosition).ToString() : "nothing")}, original was at {(UnityEngine.Vector2) Object.Host.transform.position}");

            // Subtracting the parent's position ignores a scaled or rotated parent and moved such enemies far from
            // where they were, sometimes under the floor; the world position is placed directly instead.
            Object.Host.transform.position = clientPos;
            _lastPosition = Object.Host.transform.position;

            // Since the scale of the client object is the entire scale we have and the host object scale can be in a
            // hierarchy, we need to calculate what the new local scale of the host will be to match the client scale
            var clientScale = Object.Client.transform.localScale;
            var hostLocalScale = Object.Host.transform.localScale;
            var hostLossyScale = Object.Host.transform.lossyScale;

            var newScaleX = hostLocalScale.x == 0 || hostLossyScale.x == 0
                ? 0f
                : clientScale.x / (hostLossyScale.x / hostLocalScale.x);
            var newScaleY = hostLocalScale.y == 0 || hostLossyScale.y == 0
                ? 0f
                : clientScale.y / (hostLossyScale.y / hostLocalScale.y);
            var newScaleZ = hostLocalScale.z == 0 || hostLossyScale.z == 0
                ? 0f
                : clientScale.z / (hostLossyScale.z / hostLocalScale.z);

            Object.Host.transform.localScale = _lastScale = new Vector3(newScaleX, newScaleY, newScaleZ);
        }
    }

    /// <summary>
    /// Switches the original on or off as the previous scene host showed it, and the replica off.
    /// </summary>
    private void RestoreActivity() {
        _handoverBodyState = _bodyState ?? BodyState.Of(Object.Client, carried: false, detached: _detached);
        if (_bodyState == null) {
            Logger.Info($"  Entity ({Id}, {Type}) has no body state from the previous host; the replica's body stands in");
        }

        // Make sure that the sprite animator doesn't play the default clip after enabling the object
        if (_animator.Host != null) {
            _animator.Host.playAutomatically = false;
        }

        var clientHealth = Object.Client.GetComponent<HealthManager>();
        var clientActive = HandoverActivity.OriginalActive(_bodyState?.Shown, _bodyState?.Alive, Object.Client.activeSelf,
            clientHealth != null && clientHealth.GetIsDead());
        Object.Client.SetActive(false);
        MachineKeepingSwitch.SetActive(Object.Host, clientActive);

        Logger.Debug($"  Set Active of host object to: {clientActive}, disabling client object");
    }

    /// <summary>
    /// Sets the body as the previous scene host last had it: collider, renderer, physics, invincibility and contact
    /// damage. Without a state from the previous host, the replica's own body stands in, since it follows that host.
    /// </summary>
    private void RestorePhysicsBody() {
        _handoverBodyState.ApplyTo(Object.Host, $"({Id}, {Type})");

        // The original still moves as it did when this client last ran it, which can be long gone; it goes on moving
        // as the entity did on the previous host instead. Positions relative to a parent tell nothing of the body's
        // own motion in the room, so such a body starts still.
        // Only a dynamic body moves by its velocity alone; a kinematic one, moved by its machine or a tween, would
        // also drift by it every frame, so it starts still.
        var rigidbody = Object.Host.GetComponent<Rigidbody2D>();
        if (rigidbody != null) {
            // A body released here moved with its carrier on the previous host, not by its own motion.
            var now = UnityEngine.Time.time;
            var why = UsesParentSpace ? "placed inside its parent"
                : rigidbody.bodyType != RigidbodyType2D.Dynamic ? $"{rigidbody.bodyType} body"
                : _releasedHere ? "released here by its carrier"
                : _receivedVelocity.Why(now);
            var (x, y) = UsesParentSpace || rigidbody.bodyType != RigidbodyType2D.Dynamic || _releasedHere
                ? (0f, 0f)
                : _receivedVelocity.At(now);
            rigidbody.velocity = new UnityEngine.Vector2(x, y);
            Logger.Info($"  Entity ({Id}, {Type}) starts at velocity {rigidbody.velocity} ({why}), gravity {rigidbody.gravityScale}");
        }
        _receivedVelocity.Clear();
    }

    /// <summary>
    /// From here on this client runs the original and sends what it does.
    /// </summary>
    private void AdoptHostRole() {
        _lastIsActive = _hasParent ? Object.Host.activeSelf : Object.Host.activeInHierarchy;

        // From now on this client sends positions; a later handover must wait for the next host's own.
        _hasReceivedPosition = false;

        SwitchRole(host: true);
        EndReplicaActions("this client took the entity over");
        _reportsFirstHostFrame = true;

        foreach (var component in _components.Values) {
            component.IsControlled = false;
        }
    }

    /// <summary>
    /// Ends what the replica's machines still ran in their states. Those machines no longer hear of the host's
    /// states, so nothing else would end them.
    /// </summary>
    private void EndReplicaActions(string reason) {
        foreach (var fsm in _fsms.Client) {
            // A machine destroyed with its object still names the actions it started.
            if (!ReferenceEquals(fsm, null)) EntityFsmActions.EndActionsOf(fsm.Fsm, $"{reason}, entity ({Id}, {Type})");
        }
    }

    /// <summary>
    /// Draws the original as the replica was drawn: the sprite, its colours and the clip from the same point in it.
    /// </summary>
    /// <remarks>
    /// Starting the clip over, or at its last frame, made every body that stays in view jump at each handover, such
    /// as the Mantis Lords watching from their thrones.
    /// </remarks>
    private void ResumeAnimation() {
        BodyLook.Of(Object.Client).ApplyTo(Object.Host, exact: true, allowAnimation: null);
    }

    /// <summary>
    /// Initializes each machine when needed and restores its snapshot, without entering any state yet.
    /// </summary>
    private void PrepareMachines() {
        Logger.Debug("  Restoring FSMs from snapshots");

        var initialize = HandoverInitialization.ShouldInitialize(_originalInitialized);
        Logger.Info($"  Entity ({Id}, {Type}) {(initialize ? "initializes its machines for the first time" : "keeps the setup of its machines")}");

        // The game initializes a machine where the room placed the body, and some initializations fix things in
        // the world from there, such as the range a burrowed boss waits on before rising. The first initialization
        // runs at that place too, and the body goes back to where the handover put it afterwards. An
        // initialization can also set the body's own scale, which the handover already set from the previous host.
        // A body taken out of its parent has no room place in its current space, so it stays where it is.
        var scale = Object.Host.transform.localScale;
        var placed = initialize && !(_hasParent && _detached) ? MoveToInitialPlace() : (Vector3?) null;
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            InitializeMachine(_fsms.Host[fsmIndex], initialize);
        }
        if (placed.HasValue) {
            SetPlace(placed.Value);
        }
        Object.Host.transform.localScale = scale;

        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            Logger.Debug($"    Restoring FSM: {_fsms.Host[fsmIndex].Fsm.Name}");
            RestoreSnapshot(_fsms.Host[fsmIndex], fsmIndex);
        }

        _originalInitialized = true;
    }

    /// <summary>Moves the original to where the room placed it, and returns where it was.</summary>
    private Vector3 MoveToInitialPlace() {
        var placed = UsesParentSpace ? Object.Host.transform.localPosition : Object.Host.transform.position;
        SetPlace(_initialPosition);
        return placed;
    }

    private void SetPlace(Vector3 place) {
        if (UsesParentSpace) {
            Object.Host.transform.localPosition = place;
        } else {
            Object.Host.transform.position = place;
        }
    }

    /// <summary>
    /// Enters every machine of the entity in its snapshot state again, once all of them hold their snapshot.
    /// </summary>
    private void ReenterMachines() {
        for (var fsmIndex = 0; fsmIndex < _fsms.Host.Count; fsmIndex++) {
            Reenter(_fsms.Host[fsmIndex], fsmIndex);
        }
    }

    /// <summary>
    /// Initializes the machine the first time, or only prepares it when it already ran on this client.
    /// </summary>
    private static void InitializeMachine(PlayMakerFSM fsm, bool initialize) {
        // An original that never ran is initialized here once; repeating it would undo one-time setup, such as a
        // child the first initialization detached from the body and kept a reference to.
        if (initialize) {
            EntityInitializer.InitializeFsm(fsm);
        } else {
            EntityInitializer.CheckPreProcessFsm(fsm);
        }
    }

    /// <summary>
    /// Enters the state with only the given actions. The state has all of its actions again as soon as the machine
    /// enters any state after it, even within this frame, and in any case once the entry is done.
    /// </summary>
    private static void EnterWithActions(PlayMakerFSM fsm, FsmState state, FsmStateAction[] actions) {
        var allActions = state.Actions;
        var machine = fsm.Fsm;
        var previousHook = machine.StateChanged;
        var scope = new ReentryScope<FsmState>(state);

        void GiveActionsBack() {
            state.Actions = allActions;
            machine.StateChanged = previousHook;
        }

        machine.StateChanged = entered => {
            scope.Entered(entered);
            if (scope.Ended) GiveActionsBack();
            previousHook?.Invoke(entered);
        };

        state.Actions = actions;
        try {
            fsm.SetState(state.Name);
        } finally {
            GiveActionsBack();
        }
    }

    /// <summary>
    /// Copies the previous scene host's variables into the machine and resolves its object references.
    /// </summary>
    private void RestoreSnapshot(PlayMakerFSM fsm, int fsmIndex) {
        var snapshot = _fsmSnapshots[fsmIndex];

        for (var i = 0; i < snapshot.Floats.Length; i++) {
            fsm.FsmVariables.FloatVariables[i].Value = snapshot.Floats[i];
        }
        for (var i = 0; i < snapshot.Ints.Length; i++) {
            fsm.FsmVariables.IntVariables[i].Value = snapshot.Ints[i];
        }
        for (var i = 0; i < snapshot.Bools.Length; i++) {
            fsm.FsmVariables.BoolVariables[i].Value = snapshot.Bools[i];
        }
        for (var i = 0; i < snapshot.Strings.Length; i++) {
            fsm.FsmVariables.StringVariables[i].Value = snapshot.Strings[i];
        }
        for (var i = 0; i < snapshot.Vector2s.Length; i++) {
            fsm.FsmVariables.Vector2Variables[i].Value = snapshot.Vector2s[i];
        }
        for (var i = 0; i < snapshot.Vector3s.Length; i++) {
            fsm.FsmVariables.Vector3Variables[i].Value = snapshot.Vector3s[i];
        }

        HandoverFsmReferences.Fill(fsm, $"({Id}, {Type})");
    }

    /// <summary>
    /// The clips the given actions of a state play.
    /// </summary>
    private static string[] ClipsOf(IEnumerable<FsmStateAction> actions) => actions
        .Select(action => action switch {
            HutongGames.PlayMaker.Actions.Tk2dPlayAnimationWithEvents withEvents => withEvents.clipName?.Value,
            HutongGames.PlayMaker.Actions.Tk2dPlayAnimation plain => plain.clipName?.Value,
            _ => null
        })
        .Where(name => !string.IsNullOrEmpty(name))
        .ToArray();

    /// <summary>
    /// Enters the snapshot state again, or its anchor, running the actions the re-entry table allows.
    /// </summary>
    private void Reenter(PlayMakerFSM fsm, int fsmIndex) {
        var snapshot = _fsmSnapshots[fsmIndex];

        // The machine enters its state again from the start, running every action except the ones that must not
        // happen twice, such as creating a projectile the previous host already created. A state that chooses its
        // way out chooses again, and the state's own effects, such as its animation, are made again.
        var stateName = ReentryRegistry.StateToEnter(Type, fsm.Fsm.Name, snapshot.CurrentState);
        var state = fsm.GetState(stateName);
        if (state == null) {
            Logger.Debug("  Not setting FSM state, because current state is empty");
            return;
        }

        var allActions = state.Actions;
        var runActions = ReentryRegistry.ActionsToRun(allActions);
        Logger.Info($"  Entity ({Id}, {Type}) enters '{fsm.Fsm.Name}' again in '{stateName}'" +
                    (stateName != snapshot.CurrentState ? $" (anchor of '{snapshot.CurrentState}')" : "") +
                    $", running {runActions.Length} of {allActions.Length} actions; left out: " +
                    string.Join(", ", allActions.Except(runActions).Select(a => a.GetType().Name)));

        var stranded = HandoverExits.Stranded(state, runActions, allActions.Except(runActions));

        // A state that cannot end by its own actions, as a gate that closed, waits as the previous host has it. What
        // its actions did once on entering is not repeated; only those that keep working while it lasts, as a chase
        // that drives the body, run again.
        if (HandoverExits.Settled(state)) {
            var once = runActions.Where(action => !ReentryRegistry.KeepsWorking(action)).ToArray();
            if (once.Length > 0) {
                Logger.Info($"  Entity ({Id}, {Type}) '{fsm.Fsm.Name}' state '{stateName}' only waits; not repeated: " +
                            string.Join(", ", once.Select(action => action.GetType().Name)));
                runActions = runActions.Except(once).ToArray();
            }
        }

        EnterWithActions(fsm, state, runActions);

        // The state goes on where the previous host left it, so its waits keep the time they already counted.
        var elapsed = stateName == snapshot.CurrentState && snapshot.EnteredAt >= 0f
            ? HandoverTimers.Now - snapshot.EnteredAt
            : 0f;
        if (elapsed > 0f) {
            var moved = HandoverTimers.Advance(state, elapsed, ReentryRegistry.CountsTime);
            Logger.Info($"  Entity ({Id}, {Type}) '{stateName}' had run {elapsed:0.00} s; {moved} wait(s) moved on by it");
        }

        // The clip the previous host last showed goes on at the frame the time in the state reached, so an attack goes
        // on instead of starting over; only when the state plays that clip or none, since a state that waits for its
        // own clip to end would never end under another. A local entity's body is its own, so a machine that catches
        // up plays what its state plays.
        if (_model.ResumesAtHandover && fsmIndex == 0 && _bodyState != null && _animator.Host != null
            && fsm.ActiveStateName == stateName && HandoverClip.Resumes(_bodyState.Clip, ClipsOf(allActions))) {
            var clip = _animator.Host.GetClipByName(_bodyState.Clip);
            if (clip != null) {
                var frame = HandoverFrame.Reached(elapsed, clip.fps, clip.frames.Length,
                    clip.wrapMode == tk2dSpriteAnimationClip.WrapMode.Loop);
                _animator.Host.PlayFromFrame(clip.name, frame);
            }
        }

        // A state whose only way out comes from an action that does not run again, such as a summoner's glide in,
        // would never end; the previous host already did that action, so the state ends at once by its event. It
        // ends last, once the state's time and clip are set, so nothing above acts on the next state.
        if (stranded != null && fsm.ActiveStateName == stateName) {
            Logger.Info($"  Entity ({Id}, {Type}) '{stateName}' can only end through actions left out; it ends now by '{stranded.Name}'");
            fsm.Fsm.Event(stranded);
        }
    }

    /// <summary>
    /// Settles what resuming the machines can disturb: child hitboxes, the position and the health.
    /// </summary>
    private void SettleBody() {
        // Resuming a machine does not replay what earlier states switched on, such as Gruz Mother's Hero Damager,
        // so the children are set as the previous host had them before the new host simulates a frame.
        _handoverBodyState.ApplyChildrenTo(Object.Host, $"({Id}, {Type})");
        // The children are drawn as on the replica, which followed the previous host, or as this client left them
        // when it handed the body over; the body's own animation was set with the machines.
        BodyLooks.Of(Object.Client).ApplyChildrenTo(Object.Host, exact: true);

        // Initialising and resuming the machines can run actions that place the body, such as a spawn that moves
        // the enemy to where it hides before entering, so the position chosen above is placed once more.
        if (UsesParentSpace) {
            Object.Host.transform.localPosition = _lastPosition;
        } else {
            Object.Host.transform.position = _lastPosition;
        }

        if (_components.TryGetValue(EntityComponentType.Health, out var health)) {
            ((HealthManagerComponent)health).RestoreHealth();
        }

        // Once the body is placed: a walker heads as the pose it was handed over in says.
        StartedRoutines.Resume(Object.Host, $"({Id}, {Type})");

        // Entering the states again can set the motion itself, so what the body goes on with is logged after them.
        var rigidbody = Object.Host.GetComponent<Rigidbody2D>();
        if (rigidbody != null) {
            Logger.Info($"  Entity ({Id}, {Type}) goes on at {(UnityEngine.Vector2) Object.Host.transform.position}, " +
                        $"velocity {rigidbody.velocity}, gravity {rigidbody.gravityScale}, {rigidbody.bodyType}, " +
                        BodySwitches(Object.Host));
        }
    }


    /// <summary>
    /// Switches on the parents that keep this entity's original hidden after it was taken over.
    /// </summary>
    public void ShowParents() {
        // What hides a local entity is its own room on this client, which the handover does not touch.
        if (!_model.ResumesAtHandover) {
            _shownAtHandover = false;
            return;
        }

        // An enemy the previous host still had inside its carrier stays there, to be released as in normal play.
        // A carrier runs on every player, so this client's may have released it already; it is not caught again.
        if (_bodyState != null && HandoverActivity.StaysCarried(_bodyState.Carried, Object.Host != null && IsCarried(Object.Host))) {
            _shownAtHandover = false;
            return;
        }
        if (Object.Host != null && IsHost) HandoverParents.Show(Object.Host, $"({Id}, {Type})");
        _shownAtHandover = Object.Host != null && IsHost && Object.Host.activeInHierarchy;
    }

    /// <summary>
    /// Shows this entity again if its room hid it after the handover while it is still alive.
    /// </summary>
    /// <remarks>
    /// An arena resumed mid-fight can replay a state that switches its wave groups off, hiding enemies that were
    /// fighting. Only an enemy shown at the handover and not dead is brought back.
    /// </remarks>
    public void KeepShown() {
        if (!_shownAtHandover || !IsHost || Object.Host == null) return;
        var health = Object.Host.GetComponent<HealthManager>();
        if (health != null && health.GetIsDead()) {
            _shownAtHandover = false;
            return;
        }

        HandoverParents.Show(Object.Host, $"({Id}, {Type})");
    }

    /// <summary>
    /// Stops keeping this entity shown, once the room has settled after a handover.
    /// </summary>
    public void SettleAfterHandover() => _shownAtHandover = false;

}
