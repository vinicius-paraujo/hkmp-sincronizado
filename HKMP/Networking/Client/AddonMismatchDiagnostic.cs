using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking.Client;

/// <summary>
/// Explains a rejected addon list to the player: with one difference, what to do about it; with more, all of them.
/// </summary>
internal sealed class AddonMismatchDiagnostic {
    private const string SincronizaAddonName = "Sincroniza";

    /// <summary>
    /// The sentences of the explanation, in order: the key of each translated text and its arguments.
    /// </summary>
    public IReadOnlyList<(string Key, string[] Arguments)> Sentences { get; }

    private AddonMismatchDiagnostic(IReadOnlyList<(string, string[])> sentences) {
        Sentences = sentences;
    }

    public static AddonMismatchDiagnostic Determine(
        IReadOnlyList<AddonData> serverAddons,
        IReadOnlyList<AddonData> loadedClientAddons,
        IReadOnlyList<AddonData> enabledClientAddons
    ) {
        var differences = AddonDifferences.Between(serverAddons, loadedClientAddons, enabledClientAddons);
        return new AddonMismatchDiagnostic(differences.Count switch {
            0 => new[] { Sentence("addonMismatch") },
            1 => new[] { Advise(differences) },
            _ => ListAll(differences).ToArray()
        });
    }

    private static (string, string[]) Advise(AddonDifferences differences) {
        foreach (var (server, client) in differences.OtherVersion) {
            return Sentence("addonVersionMismatch", server.Identifier, server.Version, client.Version);
        }

        foreach (var addon in differences.Disabled) {
            return Sentence("requiredAddonDisabled", addon.Identifier, addon.Version);
        }

        foreach (var addon in differences.Missing) {
            return Sentence("requiredAddonMissing", addon.Identifier, addon.Version);
        }

        var extra = differences.Extra[0];
        return extra.Identifier == SincronizaAddonName
            ? Sentence("sincronizaMissingOnServer")
            : Sentence("clientAddonExtra", extra.Identifier, extra.Version);
    }

    private static IEnumerable<(string, string[])> ListAll(AddonDifferences differences) {
        yield return Sentence("addonsDiffer");

        if (differences.Missing.Count > 0) {
            yield return Sentence("addonsMissing", AddonDifferences.List(differences.Missing));
        }

        if (differences.Disabled.Count > 0) {
            yield return Sentence("addonsDisabled", AddonDifferences.List(differences.Disabled));
        }

        foreach (var (server, client) in differences.OtherVersion) {
            yield return Sentence("addonsOtherVersion", server.Identifier, server.Version, client.Version);
        }

        if (differences.Extra.Count > 0) {
            yield return Sentence("addonsExtra", AddonDifferences.List(differences.Extra));
        }
    }

    private static (string, string[]) Sentence(string key, params string[] arguments) => (key, arguments);
}
