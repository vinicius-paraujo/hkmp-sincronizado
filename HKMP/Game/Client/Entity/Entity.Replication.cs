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
/// The replica side of an entity: applies what the scene host sends.
/// </summary>
internal partial class Entity {
    /// <summary>
    /// Updates the position of the client entity.
    /// </summary>
    /// <param name="position">The new position.</param>
    public void UpdatePosition(Vector2 position) {
        if (Object.Client == null || Object.Host == null) {
            Logger.Warn($"Cannot update position for entity ({Id}, {Type}), client or host object is null");
            return;
        }
        
        var unityPos = new Vector3(
            position.X, 
            position.Y,
            UsesParentSpace ? Object.Host.transform.localPosition.z : Object.Host.transform.position.z
        );

        _receivedPosition = unityPos;
        _hasReceivedPosition = true;
        _receivedVelocity.Moved(UnityEngine.Time.time);

        var positionInterpolation = Object.Client.GetComponent<PositionInterpolation>();
        if (positionInterpolation == null) {
            return;
        }

        positionInterpolation.SetNewPosition(unityPos);
    }

    /// <summary>
    /// Records the velocity of the body on the scene host, which this client's original starts with if it takes over.
    /// </summary>
    /// <param name="velocity">The velocity of the body on the scene host.</param>
    public void UpdateVelocity(Vector2 velocity) =>
        _receivedVelocity.Reported(velocity.X, velocity.Y, UnityEngine.Time.time);

    /// <summary>
    /// Updates the scale of the client entity.
    /// </summary>
    /// <param name="scale">The new scale data.</param>
    public void UpdateScale(EntityUpdate.ScaleData scale) {
        if (Object.Client == null) {
            Logger.Warn($"Cannot update scale for entity ({Id}, {Type}), client object is null");
            return;
        }
        
        var transform = Object.Client.transform;
        var localScale = transform.localScale;
        
        if (scale.x) {
            if (scale.xFlipped) {
                var currentScaleX = localScale.x;

                if (currentScaleX > 0 != scale.xPos) {
                    currentScaleX *= -1;

                    localScale.x = currentScaleX;
                }
            } else {
                localScale.x = scale.xScale;
            }
        }
        
        if (scale.y) {
            if (scale.yFlipped) {
                var currentScaleY = localScale.y;

                if (currentScaleY > 0 != scale.yPos) {
                    currentScaleY *= -1;

                    localScale.y = currentScaleY;
                }
            } else {
                localScale.y = scale.yScale;
            }
        }

        if (scale.z) {
            if (scale.zFlipped) {
                var currentScaleZ = localScale.z;

                if (currentScaleZ > 0 != scale.zPos) {
                    currentScaleZ *= -1;

                    localScale.z = currentScaleZ;
                }
            } else {
                localScale.z = scale.zScale;
            }
        }

        transform.localScale = localScale;
    }

    /// <summary>
    /// Updates the animation of the client entity.
    /// </summary>
    /// <param name="animationId">The ID of the animation.</param>
    /// <param name="wrapMode">The wrap mode of the animation clip.</param>
    /// <param name="alreadyInSceneUpdate">Whether this update is when entering a new scene.</param>
    public void UpdateAnimation(
        byte animationId, 
        tk2dSpriteAnimationClip.WrapMode wrapMode, 
        bool alreadyInSceneUpdate
    ) {
        if (_animator.Client == null) {
            Logger.Warn($"Entity '{Object.Client.name}' received animation while client animator does not exist");
            return;
        }

        if (!_animationClipNameIds.TryGetValue(animationId, out var clipName)) {
            Logger.Warn($"Entity '{Object.Client.name}' received unknown animation ID: {animationId}");
            return;
        }

        Logger.Debug($"Entity '{Object.Client.name}' received animation: {animationId}, {clipName}, {wrapMode}");

        // All paths lead to calling the Play method of the sprite animator that is hooked, so we allow the call
        // through the hook
        _allowClientAnimation = true;

        if (alreadyInSceneUpdate) {
            // Since this is an animation update from an entity that was already present in a scene,
            // we need to determine where to start playing this specific animation
            LateUpdateAnimation(_animator.Client, clipName, wrapMode);
        }

        // Otherwise, default to just playing the clip
        _animator.Client.Play(clipName);
    }

    /// <summary>
    /// Update the animation for the given animator with the given clip name and wrap mode. This assumes that we need
    /// to replicate animation behaviour for a late update.
    /// </summary>
    /// <param name="animator">The sprite animator to update.</param>
    /// <param name="clipName">The name of the animation clip.</param>
    /// <param name="wrapMode">The wrap mode for the animation.</param>
    private void LateUpdateAnimation(
        tk2dSpriteAnimator animator, 
        string clipName, 
        tk2dSpriteAnimationClip.WrapMode wrapMode
    ) {
        if (wrapMode == tk2dSpriteAnimationClip.WrapMode.Loop) {
            animator.Play(clipName);
            return;
        }

        var clip = animator.GetClipByName(clipName);
        
        Logger.Debug($"Entity ({Id}, {Type}) LateUpdateAnimation: {clip.name}, {wrapMode}");

        if (wrapMode == tk2dSpriteAnimationClip.WrapMode.LoopSection) {
            // The clip loops in a specific section in the frames, so we start playing
            // it from the start of that section
            animator.PlayFromFrame(clipName, clip.loopStart);
            return;
        }

        if (wrapMode == tk2dSpriteAnimationClip.WrapMode.Once ||
            wrapMode == tk2dSpriteAnimationClip.WrapMode.Single) {
            // Since the clip was played once, it stops on the last frame,
            // so we emulate that by only "playing" the last frame of the clip
            var clipLength = clip.frames.Length;
            animator.PlayFromFrame(clipName, clipLength - 1);

            // Logger.Info(
            // $"  Played animation: {clipName}, {clipLength - 1} on {_animator.Client.name}, {_animator.Client.GetHashCode()}");
        }
    }

    /// <summary>
    /// Draws the replica the way the scene host shows the entity: visible only when the host shows it alive and
    /// released, with the same body and animation.
    /// </summary>
    private void ApplyBodyState(BodyState state) {
        _bodyState = state;
        if (IsHost || Object.Client == null) return;

        _detached = state.Detached;
        MatchHierarchy(Object.Client, _declaredReplicaParent, _detached);

        Object.Client.SetActive(state.Visible);
        var collider = Object.Client.GetComponent<Collider2D>();
        if (collider != null) collider.enabled = state.Collider;
        var renderer = Object.Client.GetComponent<MeshRenderer>();
        if (renderer != null) renderer.enabled = state.Renderer;
        // The host announces invincibility only when it changes, so a replica that missed it catches up here.
        var health = Object.Client.GetComponent<HealthManager>();
        if (health != null) health.IsInvincible = state.Invincible;

        // The replica is drawn as the host draws the original, its children included, and a clip the host is
        // already partway through starts there instead of from its first frame.
        if (state.Visible) state.Looks?.ApplyTo(Object.Client, exact: false, AllowClientAnimation);
    }

    /// <summary>Lets the replica's own animator play once, for a clip this client sets on purpose.</summary>
    private void AllowClientAnimation(tk2dSpriteAnimator animator) {
        if (animator == _animator.Client) _allowClientAnimation = true;
    }

    /// <summary>
    /// Updates whether the game object for the client entity is active.
    /// </summary>
    /// <param name="active">The new value for active.</param>
    public void UpdateIsActive(bool active) {
        // The presentation is the whole truth; an activity report must not show what the host hides.
        if (active && _bodyState != null && !_bodyState.Visible) active = false;
        if (Object.Client != null) {
            Logger.Debug($"Entity '{Object.Client.name}' received active: {active}");
            Object.Client.SetActive(active);
        } else {
            Logger.Warn($"Entity ({Id}, {Type}) could not update active, because client object is null");
        }
    }

    /// <summary>
    /// Updates generic data for the client entity.
    /// </summary>
    /// <param name="entityNetworkData">A list of data to update the client entity with.</param>
    /// <param name="alreadyInSceneUpdate">Whether this data is from an already in scene update.</param>
    public void UpdateData(List<EntityNetworkData> entityNetworkData, bool alreadyInSceneUpdate) {
        foreach (var data in entityNetworkData) {
            if (data.Type == EntityComponentType.Body) {
                ApplyBodyState(BodyState.Read(data.Packet));
                continue;
            }

            if (data.Type == EntityComponentType.Fsm) {
                PlayMakerFSM fsm;
                byte stateIndex;
                byte actionIndex;

                // A controller kept without a replica, such as an arena, has no client machines to replay on.
                if (_fsms.Client.Count == 0) {
                    continue;
                }

                if (_fsms.Client.Count > 1) {
                    // Do a check on the length of the data
                    if (data.Packet.Length < 3) {
                        continue;
                    }

                    var fsmIndex = data.Packet.ReadByte();
                    fsm = _fsms.Client[fsmIndex];

                    stateIndex = data.Packet.ReadByte();
                    actionIndex = data.Packet.ReadByte();
                } else {
                    // Do a check on the length of the data
                    if (data.Packet.Length < 2) {
                        continue;
                    }

                    fsm = _fsms.Client[0];

                    stateIndex = data.Packet.ReadByte();
                    actionIndex = data.Packet.ReadByte();
                }

                var state = fsm.FsmStates[stateIndex];
                var action = state.Actions[actionIndex];
                
                Logger.Debug($"Received entity network data for FSM: {fsm.Fsm.Name}, {state.Name}, {actionIndex} ({action.GetType()})");

                EntityFsmActions.ApplyNetworkDataFromAction(data, action);

                continue;
            }

            if (_components.TryGetValue(data.Type, out var component)) {
                component.Update(data, alreadyInSceneUpdate);
            }
        }
    }

    /// <summary>
    /// Update the FSMs of the host entity to prepare for host transfer or disconnects.
    /// </summary>
    /// <param name="hostFsmData">Dictionary mapping FSM index to data.</param>
    public void UpdateHostFsmData(Dictionary<byte, EntityHostFsmData> hostFsmData) {
        foreach (var fsmPair in hostFsmData) {
            var fsmIndex = fsmPair.Key;
            var data = fsmPair.Value;

            if (_fsms.Host.Count <= fsmIndex) {
                Logger.Warn($"Tried to update host FSM data for unknown FSM index: {fsmIndex}");
                continue;
            }

            var hostFsm = _fsms.Host[fsmIndex];
            var snapshot = _fsmSnapshots[fsmIndex];

            if (data.Types.Contains(EntityHostFsmData.Type.State)) {
                var states = hostFsm.FsmStates;
                if (data.CurrentState != FsmStateIndex.NoState && !FsmStateIndex.Names(data.CurrentState, states.Length)) {
                    Logger.Warn($"Tried to update host FSM state for unknown state index: {data.CurrentState}");
                } else {
                    // A machine with no active state, as one whose object switched itself off, is no longer in the
                    // last state it reported; the empty name is what the machine itself reports then.
                    var stateName = FsmStateIndex.Names(data.CurrentState, states.Length)
                        ? states[data.CurrentState].Name
                        : string.Empty;

                    if (snapshot.CurrentState != stateName) {
                        snapshot.EnteredAt = HandoverTimers.Now;
                        // The host went on without the events this client kept for that machine.
                        _keptEvents.Forget(fsmIndex);
                    }
                    snapshot.CurrentState = stateName;
                    
                    // Also propagate this state change to the EntityFsmActions class with the client FSM for the
                    // same index
                    if (stateName.Length > 0 && _fsms.Client.Count > fsmIndex) {
                        EntityFsmActions.RegisterStateChange(_fsms.Client[fsmIndex].Fsm, stateName);
                    }
                }
            }

            var fsms = _fsms.Client.Count > fsmIndex
                ? new[] { hostFsm, _fsms.Client[fsmIndex] }
                : new[] { hostFsm };

            void CondUpdateVars<TFsm, TBase>(
                EntityHostFsmData.Type type,
                Dictionary<byte, TBase> dataDict,
                TFsm[] fsmVarArray,
                Action<byte, TFsm, TBase> setValueAction
            ) {
                if (data.Types.Contains(type)) {
                    foreach (var pair in dataDict) {
                        if (fsmVarArray.Length <= pair.Key) {
                            Logger.Warn($"Tried to update host FSM var ({typeof(TBase)}) for unknown index: {pair.Key}");
                        } else {
                            setValueAction.Invoke(pair.Key, fsmVarArray[pair.Key], pair.Value);
                        }
                    }
                }
            }

            // A machine that runs on every player must not have its own values overwritten; the host's values are
            // only kept in the snapshot for a handover, through a scratch copy of its variables.
            var variableSets = fsms.Select(machine => !_model.AppliesReceivedMachineValues && machine == hostFsm
                ? new FsmVariables(machine.FsmVariables)
                : machine.FsmVariables);
            foreach (var variables in variableSets) {
                CondUpdateVars(
                    EntityHostFsmData.Type.Floats,
                    data.Floats,
                    variables.FloatVariables,
                    (index, fsmVar, value) => {
                        fsmVar.Value = value;
                        snapshot.Floats[index] = value;
                    }
                );
                CondUpdateVars(
                    EntityHostFsmData.Type.Ints,
                    data.Ints,
                    variables.IntVariables,
                    (index, fsmVar, value) => {
                        fsmVar.Value = value;
                        snapshot.Ints[index] = value;
                    }
                );
                CondUpdateVars(
                    EntityHostFsmData.Type.Bools,
                    data.Bools,
                    variables.BoolVariables,
                    (index, fsmVar, value) => {
                        fsmVar.Value = value;
                        snapshot.Bools[index] = value;
                    }
                );
                CondUpdateVars(
                    EntityHostFsmData.Type.Strings,
                    data.Strings,
                    variables.StringVariables,
                    (index, fsmVar, value) => {
                        fsmVar.Value = value;
                        snapshot.Strings[index] = value;
                    }
                );
                CondUpdateVars(
                    EntityHostFsmData.Type.Vector2s,
                    data.Vec2s,
                    variables.Vector2Variables,
                    (index, fsmVar, value) => {
                        fsmVar.Value = (UnityEngine.Vector2) value;
                        snapshot.Vector2s[index] = (UnityEngine.Vector2) value;
                    }
                );
                CondUpdateVars(
                    EntityHostFsmData.Type.Vector3s,
                    data.Vec3s,
                    variables.Vector3Variables,
                    (index, fsmVar, value) => {
                        fsmVar.Value = (Vector3) value;
                        snapshot.Vector3s[index] = (Vector3) value;
                    }
                );
            }
        }
    }

}
