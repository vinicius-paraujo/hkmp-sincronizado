using System.Collections.Generic;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking.Client;

/// <summary>
/// Describes the most useful explanation for a rejected addon list.
/// </summary>
internal sealed class AddonMismatchDiagnostic {
    private const string SincronizaAddonName = "Sincroniza";

    public string FeedbackKey { get; }
    public string[] FeedbackArguments { get; }

    private AddonMismatchDiagnostic(string feedbackKey, params string[] feedbackArguments) {
        FeedbackKey = feedbackKey;
        FeedbackArguments = feedbackArguments;
    }

    public static AddonMismatchDiagnostic Determine(
        IReadOnlyList<AddonData> serverAddons,
        IReadOnlyList<AddonData> loadedClientAddons,
        IReadOnlyList<AddonData> enabledClientAddons
    ) {
        if (serverAddons == null || loadedClientAddons == null || enabledClientAddons == null) {
            return new AddonMismatchDiagnostic("addonMismatch");
        }

        if (
            FindByIdentifier(enabledClientAddons, SincronizaAddonName) != null &&
            FindByIdentifier(serverAddons, SincronizaAddonName) == null
        ) {
            return new AddonMismatchDiagnostic("sincronizaMissingOnServer");
        }

        foreach (var requiredAddon in serverAddons) {
            var installedAddon = FindByIdentifier(loadedClientAddons, requiredAddon.Identifier);
            if (installedAddon != null && installedAddon.Version != requiredAddon.Version) {
                return new AddonMismatchDiagnostic(
                    "addonVersionMismatch",
                    requiredAddon.Identifier,
                    requiredAddon.Version,
                    installedAddon.Version
                );
            }
        }

        foreach (var requiredAddon in serverAddons) {
            var installedAddon = FindByIdentifier(loadedClientAddons, requiredAddon.Identifier);
            if (
                installedAddon != null &&
                !Contains(enabledClientAddons, requiredAddon.Identifier, requiredAddon.Version)
            ) {
                return new AddonMismatchDiagnostic(
                    "requiredAddonDisabled",
                    requiredAddon.Identifier,
                    requiredAddon.Version
                );
            }
        }

        foreach (var requiredAddon in serverAddons) {
            if (FindByIdentifier(loadedClientAddons, requiredAddon.Identifier) == null) {
                return new AddonMismatchDiagnostic(
                    "requiredAddonMissing",
                    requiredAddon.Identifier,
                    requiredAddon.Version
                );
            }
        }

        foreach (var clientAddon in enabledClientAddons) {
            if (FindByIdentifier(serverAddons, clientAddon.Identifier) == null) {
                return new AddonMismatchDiagnostic(
                    "clientAddonExtra",
                    clientAddon.Identifier,
                    clientAddon.Version
                );
            }
        }

        return new AddonMismatchDiagnostic("addonMismatch");
    }

    private static AddonData FindByIdentifier(IReadOnlyList<AddonData> addons, string identifier) {
        foreach (var addon in addons) {
            if (addon.Identifier == identifier) {
                return addon;
            }
        }

        return null;
    }

    private static bool Contains(IReadOnlyList<AddonData> addons, string identifier, string version) {
        foreach (var addon in addons) {
            if (addon.Identifier == identifier && addon.Version == version) {
                return true;
            }
        }

        return false;
    }
}
