using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hkmp.Networking;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using Xunit;

namespace Hkmp.NetworkTests;

/// <summary>
/// Data the fork added to packets reads back as it was written, and the texts it shows exist in every language.
/// </summary>
public class PacketDataTests {
    private static Packet Reread(Packet written) => new Packet(written.ToArray());

    [Fact]
    public void A_room_description_carries_its_scene_epoch_and_dead_entities() {
        var written = new Packet();
        var dead = new List<EntityLife> { new(4, 0), new(9, 2) };
        new ClientPlayerAlreadyInScene {
            SceneName = "Crossroads_04", SceneHost = true, Epoch = 7, DeadEntities = dead
        }.WriteData(written);

        var read = new ClientPlayerAlreadyInScene();
        read.ReadData(Reread(written));
        Assert.Equal("Crossroads_04", read.SceneName);
        Assert.True(read.SceneHost);
        Assert.Equal(7u, read.Epoch);
        Assert.Equal(dead, read.DeadEntities);
    }

    [Fact]
    public void A_room_description_without_deaths_carries_an_empty_list() {
        var written = new Packet();
        new ClientPlayerAlreadyInScene { SceneName = "Room", Epoch = 1 }.WriteData(written);

        var read = new ClientPlayerAlreadyInScene();
        read.ReadData(Reread(written));
        Assert.Equal("Room", read.SceneName);
        Assert.False(read.SceneHost);
        Assert.Empty(read.DeadEntities);
    }

    [Fact]
    public void A_ping_carries_the_player_and_its_round_trip_time() {
        var written = new Packet();
        new PlayerPing { Id = 12, Rtt = 345 }.WriteData(written);

        var read = new PlayerPing();
        read.ReadData(Reread(written));
        Assert.Equal(12, read.Id);
        Assert.Equal(345, read.Rtt);
    }

    [Fact]
    public void An_invalid_addon_response_carries_the_server_addon_list() {
        var written = new Packet();
        var serverInfo = new ServerInfo { ConnectionResult = ServerConnectionResult.InvalidAddons };
        serverInfo.AddonData.Add(new AddonData("Sincroniza", "1.2"));
        serverInfo.WriteData(written);

        var read = new ServerInfo();
        read.ReadData(Reread(written));

        var addon = Assert.Single(read.AddonData);
        Assert.Equal("Sincroniza", addon.Identifier);
        Assert.Equal("1.2", addon.Version);
    }

    [Fact]
    public void The_connection_texts_have_the_same_keys_in_every_language() {
        var english = Keys("en");
        Assert.NotEmpty(english);
        Assert.Equal(english, Keys("pt-BR"));
    }

    private static string[] Keys(string language) {
        var name = $"Hkmp.Resource.connection-{language}.json";
        using var stream = typeof(PlayerPing).Assembly.GetManifestResourceStream(name);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream);
        return Regex.Matches(reader.ReadToEnd(), "\"([^\"]+)\"\\s*:")
            .Cast<Match>()
            .Select(match => match.Groups[1].Value)
            .OrderBy(key => key)
            .ToArray();
    }
}
