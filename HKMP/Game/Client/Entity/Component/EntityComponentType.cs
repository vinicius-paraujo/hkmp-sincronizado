using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Hkmp.Game.Client.Entity.Component;

/// <summary>
/// The kinds of entity data. Each is sent as its number, so a member is never removed or reordered; one that is no
/// longer sent stays, marked obsolete, to keep the numbers after it.
/// </summary>
[JsonConverter(typeof(StringEnumConverter))]
internal enum EntityComponentType : ushort {
    Fsm = 0,
    Death,
    Invincibility,
    Rotation,
    Collider,
    DamageHero,
    MeshRenderer,

    /// <summary>
    /// The body's velocity. A taken over body starts with the velocity the previous host reported; a value kept
    /// from the time this client followed the entity overwrote it, and what the resumed state had set, a frame later.
    /// </summary>
    [Obsolete("The handover sets the velocity the previous host reported.")]
    Velocity,

    /// <summary>
    /// The body's gravity. A value kept from the time this client followed the entity overwrote, a frame after the
    /// handover, the gravity the resumed state had just set, and a diving boss fell out of the room.
    /// </summary>
    [Obsolete("The gravity is part of the body state.")]
    GravityScale,

    ZPosition,
    Climber,
    EnemySpawner,
    ChildrenActivation,
    SpawnJar,
    SpriteRenderer,
    ChallengePrompt,
    Music,
    FlipPlatform,
    DreamPlatform,
    HazardRespawn,
    Health,

    /// <summary>Whether physics leaves the body alone.</summary>
    [Obsolete("Whether the body is kinematic is part of the body state.")]
    Kinematic,

    /// <summary>Everything the machines can set on the body, sent whole; see BodyState.</summary>
    Body,

    /// <summary>The player an enemy is chasing, so the next scene host resumes the chase; see EnemyTargetComponent.</summary>
    EnemyTarget
}
