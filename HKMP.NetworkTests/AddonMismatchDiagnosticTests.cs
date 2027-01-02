using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hkmp.Networking;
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

        Assert.Equal("sincronizaMissingOnServer", Assert.Single(diagnostic.Sentences).Key);
        Assert.Empty(diagnostic.Sentences[0].Arguments);
    }

    [Fact]
    public void Reports_the_server_and_client_versions_for_a_mismatch() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] { new AddonData("Sincroniza", "1.2.0") },
            new[] { new AddonData("Sincroniza", "1.1.0") },
            new[] { new AddonData("Sincroniza", "1.1.0") }
        );

        Assert.Equal("addonVersionMismatch", Assert.Single(diagnostic.Sentences).Key);
        Assert.Equal(new[] { "Sincroniza", "1.2.0", "1.1.0" }, diagnostic.Sentences[0].Arguments);
    }

    [Fact]
    public void Reports_a_required_addon_that_is_disabled() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            System.Array.Empty<AddonData>()
        );

        Assert.Equal("requiredAddonDisabled", Assert.Single(diagnostic.Sentences).Key);
        Assert.Equal(new[] { "HkmpPouch", "2.0.0" }, diagnostic.Sentences[0].Arguments);
    }

    [Fact]
    public void Reports_a_required_addon_that_is_missing() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            System.Array.Empty<AddonData>(),
            System.Array.Empty<AddonData>()
        );

        Assert.Equal("requiredAddonMissing", Assert.Single(diagnostic.Sentences).Key);
        Assert.Equal(new[] { "HkmpPouch", "2.0.0" }, diagnostic.Sentences[0].Arguments);
    }

    [Fact]
    public void Reports_an_extra_enabled_client_addon() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            System.Array.Empty<AddonData>(),
            new[] { new AddonData("HkmpPouch", "2.0.0") },
            new[] { new AddonData("HkmpPouch", "2.0.0") }
        );

        Assert.Equal("clientAddonExtra", Assert.Single(diagnostic.Sentences).Key);
        Assert.Equal(new[] { "HkmpPouch", "2.0.0" }, diagnostic.Sentences[0].Arguments);
    }

    [Fact]
    public void Uses_the_generic_message_when_the_mismatch_cannot_be_classified() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            System.Array.Empty<AddonData>(),
            System.Array.Empty<AddonData>(),
            System.Array.Empty<AddonData>()
        );

        Assert.Equal("addonMismatch", Assert.Single(diagnostic.Sentences).Key);
        Assert.Empty(diagnostic.Sentences[0].Arguments);
    }

    [Fact]
    public void Lists_every_difference_when_there_is_more_than_one() {
        var diagnostic = AddonMismatchDiagnostic.Determine(
            new[] {
                new AddonData("Absent", "1.0"), new AddonData("AlsoAbsent", "2.0"), new AddonData("Off", "3.0"),
                new AddonData("Old", "4.1"), new AddonData("Same", "5.0")
            },
            new[] {
                new AddonData("Off", "3.0"), new AddonData("Old", "4.0"), new AddonData("Same", "5.0"),
                new AddonData("Extra", "6.0")
            },
            new[] { new AddonData("Old", "4.0"), new AddonData("Same", "5.0"), new AddonData("Extra", "6.0") }
        );

        Assert.Equal(
            new[] {
                "addonsDiffer", "addonsMissing Absent v1.0, AlsoAbsent v2.0", "addonsDisabled Off v3.0",
                "addonsOtherVersion Old 4.1 4.0", "addonsExtra Extra v6.0"
            },
            diagnostic.Sentences.Select(sentence => string.Join(" ", new[] { sentence.Key }.Concat(sentence.Arguments)))
        );
    }

    [Fact]
    public void The_server_log_names_the_addons_that_differ() {
        var description = AddonDifferences.DescribeForServer(
            new[] { new AddonData("HkmpPouch", "2.0.0"), new AddonData("Sincroniza", "1.3") },
            new[] { new AddonData("Sincroniza", "1.2"), new AddonData("Other", "1.0") }
        );

        Assert.Equal(
            "Missing on client: HkmpPouch v2.0.0. Different version: Sincroniza (server v1.3, client v1.2). " +
            "Missing on server: Other v1.0",
            description
        );
    }

    [Theory]
    [InlineData("sincronizaMissingOnServer", 0)]
    [InlineData("addonVersionMismatch", 3)]
    [InlineData("requiredAddonDisabled", 2)]
    [InlineData("requiredAddonMissing", 2)]
    [InlineData("clientAddonExtra", 2)]
    [InlineData("addonMismatch", 0)]
    [InlineData("addonsDiffer", 0)]
    [InlineData("addonsMissing", 1)]
    [InlineData("addonsDisabled", 1)]
    [InlineData("addonsOtherVersion", 3)]
    [InlineData("addonsExtra", 1)]
    [InlineData("serverFailure", 0)]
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
