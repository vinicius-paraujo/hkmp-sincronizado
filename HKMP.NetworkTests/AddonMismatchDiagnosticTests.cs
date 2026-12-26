using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Xunit;

namespace Hkmp.NetworkTests;

public class AddonMismatchDiagnosticTests {
    [Fact]
    public void Reports_when_Sincroniza_was_not_loaded_on_the_server() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            new[] { new AddonData("Sincroniza", "1.2.0"), new AddonData("HkmpPouch", "2.0.0") },
            new[] { new AddonData("Sincroniza", "1.2.0"), new AddonData("HkmpPouch", "2.0.0") }
        );

        Assert.Equal("sincronizaMissingOnServer", diagnostic.FeedbackKey);
        Assert.Empty(diagnostic.FeedbackArguments);
    }

    [Fact]
    public void Reports_the_server_and_client_versions_for_a_mismatch() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] { new AddonData("Sincroniza", "1.2.0") },
            new[] { new AddonData("Sincroniza", "1.1.0") },
            new[] { new AddonData("Sincroniza", "1.1.0") }
        );

        Assert.Equal("addonVersionMismatch", diagnostic.FeedbackKey);
        Assert.Equal(new[] { "Sincroniza", "1.2.0", "1.1.0" }, diagnostic.FeedbackArguments);
    }

    [Fact]
    public void Reports_a_required_addon_that_is_disabled() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            System.Array.Empty<AddonData>()
        );

        Assert.Equal("requiredAddonDisabled", diagnostic.FeedbackKey);
        Assert.Equal(new[] { "HkmpPouch", "2.0.0" }, diagnostic.FeedbackArguments);
    }

    [Fact]
    public void Reports_a_required_addon_that_is_missing() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            System.Array.Empty<AddonData>(),
            System.Array.Empty<AddonData>()
        );

        Assert.Equal("requiredAddonMissing", diagnostic.FeedbackKey);
        Assert.Equal(new[] { "HkmpPouch", "2.0.0" }, diagnostic.FeedbackArguments);
    }

    [Fact]
    public void Reports_an_extra_enabled_client_addon() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            System.Array.Empty<AddonData>(),
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            new[] { new AddonData("HkmpPouch", "2.0.0") }
        );

        Assert.Equal("clientAddonExtra", diagnostic.FeedbackKey);
        Assert.Equal(new[] { "HkmpPouch", "2.0.0" }, diagnostic.FeedbackArguments);
    }

    [Fact]
    public void Uses_the_generic_message_when_the_mismatch_cannot_be_classified() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            System.Array.Empty<AddonData>(),
            System.Array.Empty<AddonData>(),
            System.Array.Empty<AddonData>()
        );

        Assert.Equal("addonMismatch", diagnostic.FeedbackKey);
        Assert.Empty(diagnostic.FeedbackArguments);
    }

    [Theory]
    [InlineData("sincronizaMissingOnServer", 0)]
    [InlineData("addonVersionMismatch", 3)]
    [InlineData("requiredAddonDisabled", 2)]
    [InlineData("requiredAddonMissing", 2)]
    [InlineData("clientAddonExtra", 2)]
    [InlineData("addonMismatch", 0)]
    public void Localized_diagnoses_use_the_expected_format_arguments(string key, int argumentCount) {
        foreach (var language in new[] { "en", "pt-BR" }) {
            var resourceName = $"Hkmp.Resource.connection-{language}.json";
            using var stream = typeof(AddonMismatchDiagnostic).Assembly.GetManifestResourceStream(resourceName);
            Assert.NotNull(stream);
            using var reader = new StreamReader(stream);
            var match = Regex.Match(reader.ReadToEnd(), $"\"{key}\"\\s*:\\s*\"([^\"]*)\"");

            Assert.True(match.Success, $"Missing '{key}' in {resourceName}");
            var placeholderIndexes = Regex.Matches(match.Groups[1].Value, @"\{(\d+)\}")
                .Cast<Match>()
                .Select(placeholder => int.Parse(placeholder.Groups[1].Value))
                .Distinct()
                .OrderBy(index => index)
                .ToArray();
            Assert.Equal(Enumerable.Range(0, argumentCount), placeholderIndexes);

            var arguments = Enumerable.Range(0, argumentCount).Select(index => $"value{index}").ToArray();
            Assert.NotEmpty(string.Format(match.Groups[1].Value, arguments));
        }
    }
}
