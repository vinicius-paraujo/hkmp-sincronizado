using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking;

/// <summary>
/// What keeps the networked addons of a client from matching the server's. Each addon is in one list at most.
/// </summary>
internal sealed class AddonDifferences {
    /// <summary>
    /// The server's addons that the client does not have.
    /// </summary>
    public List<AddonData> Missing { get; } = new();

    /// <summary>
    /// The server's addons that the client has in the same version, but disabled.
    /// </summary>
    public List<AddonData> Disabled { get; } = new();

    /// <summary>
    /// The addons that both have in different versions.
    /// </summary>
    public List<(AddonData Server, AddonData Client)> OtherVersion { get; } = new();

    /// <summary>
    /// The client's enabled addons that the server does not have.
    /// </summary>
    public List<AddonData> Extra { get; } = new();

    public int Count => Missing.Count + Disabled.Count + OtherVersion.Count + Extra.Count;

    /// <summary>
    /// Compares the addons of both sides.
    /// </summary>
    /// <param name="server">The networked addons of the server.</param>
    /// <param name="loaded">The networked addons the client loaded, whether enabled or not.</param>
    /// <param name="enabled">The networked addons the client presents to the server.</param>
    /// <returns>The differences.</returns>
    public static AddonDifferences Between(
        IReadOnlyList<AddonData> server,
        IReadOnlyList<AddonData> loaded,
        IReadOnlyList<AddonData> enabled
    ) {
        var differences = new AddonDifferences();
        foreach (var required in server) {
            var installed = Find(loaded, required.Identifier);
            if (installed == null) {
                differences.Missing.Add(required);
            } else if (installed.Version != required.Version) {
                differences.OtherVersion.Add((required, installed));
            } else if (Find(enabled, required.Identifier) == null) {
                differences.Disabled.Add(required);
            }
        }

        differences.Extra.AddRange(enabled.Where(addon => Find(server, addon.Identifier) == null));
        return differences;
    }

    /// <summary>
    /// Describes the differences for the server's log. The server only hears of enabled addons, so one that is
    /// disabled in the client's game counts as missing.
    /// </summary>
    /// <param name="server">The networked addons of the server.</param>
    /// <param name="client">The networked addons the client presented.</param>
    /// <returns>The description.</returns>
    public static string DescribeForServer(IReadOnlyList<AddonData> server, IReadOnlyList<AddonData> client) {
        var differences = Between(server, client, client);
        var parts = new List<string>();
        if (differences.Missing.Count > 0) {
            parts.Add($"Missing on client: {List(differences.Missing)}");
        }

        if (differences.OtherVersion.Count > 0) {
            parts.Add("Different version: " + string.Join(", ", differences.OtherVersion.Select(pair =>
                $"{pair.Server.Identifier} (server v{pair.Server.Version}, client v{pair.Client.Version})")));
        }

        if (differences.Extra.Count > 0) {
            parts.Add($"Missing on server: {List(differences.Extra)}");
        }

        return string.Join(". ", parts);
    }

    /// <summary>
    /// The names and versions of the addons, separated by commas.
    /// </summary>
    public static string List(IEnumerable<AddonData> addons) =>
        string.Join(", ", addons.Select(addon => $"{addon.Identifier} v{addon.Version}"));

    private static AddonData Find(IReadOnlyList<AddonData> addons, string identifier) =>
        addons.FirstOrDefault(addon => addon.Identifier == identifier);
}
