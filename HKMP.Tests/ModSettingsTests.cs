using Hkmp.Game.Settings;
using Newtonsoft.Json;
using Xunit;

namespace HKMP.Tests;

/// <summary>
/// Whether a hosted session shares its world, by what the settings file holds. The host's value decides it for every
/// player who joins.
/// </summary>
public class ModSettingsTests {
    [Fact]
    public void Without_a_settings_file_full_synchronisation_is_on() =>
        Assert.True(new ModSettings().FullSynchronisation);

    [Fact]
    public void A_file_without_the_value_keeps_full_synchronisation_on() =>
        Assert.True(Load("{ \"Username\": \"Knight\" }").FullSynchronisation);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_choice_in_the_file_is_kept(bool chosen) {
        var saved = JsonConvert.SerializeObject(new ModSettings { FullSynchronisation = chosen });

        Assert.Equal(chosen, Load(saved).FullSynchronisation);
    }

    private static ModSettings Load(string json) => JsonConvert.DeserializeObject<ModSettings>(json);
}
