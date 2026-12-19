using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hkmp.Game.Client.Entity.Component;
using Newtonsoft.Json.Linq;
using Xunit;

namespace HKMP.Tests;

public class EntityComponentTypeTests {
    // Every kind of entity data travels as its number; a client of another build reads the same numbers.
    private static readonly Dictionary<string, ushort> Numbers = new Dictionary<string, ushort> {
        ["Fsm"] = 0,
        ["Death"] = 1,
        ["Invincibility"] = 2,
        ["Rotation"] = 3,
        ["Collider"] = 4,
        ["DamageHero"] = 5,
        ["MeshRenderer"] = 6,
        ["Velocity"] = 7,
        ["GravityScale"] = 8,
        ["ZPosition"] = 9,
        ["Climber"] = 10,
        ["EnemySpawner"] = 11,
        ["ChildrenActivation"] = 12,
        ["SpawnJar"] = 13,
        ["SpriteRenderer"] = 14,
        ["ChallengePrompt"] = 15,
        ["Music"] = 16,
        ["FlipPlatform"] = 17,
        ["DreamPlatform"] = 18,
        ["HazardRespawn"] = 19,
        ["Health"] = 20,
        ["Kinematic"] = 21,
        ["Body"] = 22,
        ["EnemyTarget"] = 23,
    };

    [Fact]
    public void Every_kind_keeps_the_number_it_travels_as() {
        var actual = Enum.GetNames(typeof(EntityComponentType))
            .ToDictionary(name => name, name => (ushort)(EntityComponentType)Enum.Parse(typeof(EntityComponentType), name));
        Assert.Equal(Numbers.OrderBy(pair => pair.Key), actual.OrderBy(pair => pair.Key));
    }

    // A component that sets the body's physics competes with the handover, which sets it from the body state and the
    // received positions; one kept from the time a client followed the entity overwrote what the resumed state set.
    [Theory]
    [InlineData("Velocity")]
    [InlineData("GravityScale")]
    [InlineData("Kinematic")]
    public void The_handover_alone_sets_the_body_physics(string kind) =>
        Assert.True(IsRetired(kind));

    [Fact]
    public void No_entity_declares_a_retired_component() {
        var retired = DeclaredComponents().Where(pair => IsRetired(pair.Component)).ToArray();
        Assert.True(retired.Length == 0, string.Join(", ", retired.Select(pair => $"{pair.Type}: {pair.Component}")));
    }

    [Fact]
    public void Every_declared_component_is_a_known_kind() {
        var unknown = DeclaredComponents()
            .Where(pair => !Enum.GetNames(typeof(EntityComponentType)).Contains(pair.Component)).ToArray();
        Assert.True(unknown.Length == 0, string.Join(", ", unknown.Select(pair => $"{pair.Type}: {pair.Component}")));
    }

    private static bool IsRetired(string kind) =>
        typeof(EntityComponentType).GetField(kind).IsDefined(typeof(ObsoleteAttribute), false);

    /// <summary>Every component the entity registry declares, with the type of the entity declaring it.</summary>
    private static IEnumerable<(string Type, string Component)> DeclaredComponents() {
        var path = Path.Combine(AppContext.BaseDirectory, "Production", "entity-registry.json");
        return Entries(JArray.Parse(File.ReadAllText(path)))
            .SelectMany(entry => (entry["components"] as JArray ?? new JArray())
                .Select(component => ((string)entry["type"], (string)component)));
    }

    private static IEnumerable<JObject> Entries(JArray entries) =>
        entries.OfType<JObject>().SelectMany(entry =>
            new[] { entry }.Concat(Entries(entry["children"] as JArray ?? new JArray())));
}
