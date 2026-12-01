using Hkmp.Game.Client.Entity;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xunit;

namespace HKMP.Tests;

/// <summary>Shares the registry double, and its count of lookups, with the other tests of the registry.</summary>
[Collection("Registry")]
public class RegisteredEntitiesTests {
    private static GameObject Part(string name) => new GameObject("Body", new Scene("Room")).Child(name);

    [Fact]
    public void A_part_asked_about_every_frame_is_matched_against_the_registry_once() {
        RegisteredEntities.ForgetRoom();
        var part = Part("Blob");
        var before = EntityRegistry.Lookups;

        RegisteredEntities.IsEntity(part);
        RegisteredEntities.IsEntity(part);

        Assert.Equal(before + 1, EntityRegistry.Lookups);
    }

    [Fact]
    public void A_renamed_part_is_matched_again() {
        RegisteredEntities.ForgetRoom();
        var part = Part("Blob");
        Assert.False(RegisteredEntities.IsEntity(part));

        part.name = "Buzzer";
        part.Managed = true;

        Assert.True(RegisteredEntities.IsEntity(part));
    }

    [Fact]
    public void A_part_moved_to_another_parent_is_matched_again() {
        RegisteredEntities.ForgetRoom();
        var part = Part("Needle");
        Assert.False(RegisteredEntities.IsEntity(part));

        part.transform.parent = new GameObject("Hornet", new Scene("Room")).transform;
        part.Managed = true;

        Assert.True(RegisteredEntities.IsEntity(part));
    }

    [Fact]
    public void Leaving_the_room_forgets_what_was_matched() {
        RegisteredEntities.ForgetRoom();
        var part = Part("Blob");
        RegisteredEntities.IsEntity(part);
        var before = EntityRegistry.Lookups;

        RegisteredEntities.ForgetRoom();
        RegisteredEntities.IsEntity(part);

        Assert.Equal(before + 1, EntityRegistry.Lookups);
    }
}
