using System;
using System.IO;
using System.Linq;
using Hkmp.Game.Client.Entity;
using Newtonsoft.Json.Linq;
using Xunit;

namespace HKMP.Tests;

/// <summary>
/// Common enemies whose object or machine names, as the game files have them, once matched no entry of the registry,
/// so they were never replicated. The match follows the registry's rule: the object's name holds the entry's base
/// name, the object has the entry's machine when the entry names one, and the longest base name wins.
/// </summary>
public class RegistryCoverageTests {
    [Theory]
    // Its machine is named "Shroom Mini" in every room it lives in.
    [InlineData("Mushroom Baby (1)", "Shroom Mini", "Shrumeling")]
    // It has none of the Moss Knight's machines, only its own attack machine.
    [InlineData("Moss Knight Fat", "Attack", "MossyVagabond")]
    [InlineData("Grave Zombie (2)", "Attack", "EntombedHusk")]
    // An infected Myla runs the Husk Miner's machine under a name that does not hold the miner's.
    [InlineData("Zombie Myla", "Zombie Miner", "HuskMiner")]
    // The Moss Knight itself still matches its own entry.
    [InlineData("Moss Knight", "Moss Knight Control", "MossKnight")]
    public void The_enemy_matches_its_entry(string name, string machine, string type) =>
        Assert.Equal(type, Match(name, machine));

    [Fact]
    public void Every_entry_names_a_known_type() {
        var unknown = Entries().Select(entry => (string)entry["type"])
            .Where(type => !Enum.IsDefined(typeof(EntityType), type)).Distinct().ToArray();
        Assert.True(unknown.Length == 0, string.Join(", ", unknown));
    }

    private static string Match(string name, string machine) =>
        Entries()
            .Where(entry => name.Contains((string)entry["base_object_name"]))
            .Where(entry => entry["fsm_name"] == null || (string)entry["fsm_name"] == machine)
            .Where(entry => entry["parent_name"] == null)
            .OrderByDescending(entry => ((string)entry["base_object_name"]).Length)
            .Select(entry => (string)entry["type"])
            .FirstOrDefault();

    private static JObject[] Entries() {
        var path = Path.Combine(AppContext.BaseDirectory, "Production", "entity-registry.json");
        return JArray.Parse(File.ReadAllText(path)).OfType<JObject>().ToArray();
    }
}
