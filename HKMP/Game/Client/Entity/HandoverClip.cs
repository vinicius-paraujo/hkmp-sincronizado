using System.Collections.Generic;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Whether the clip the previous host last showed replaces the clip of the state a machine resumes in. It does only
/// when the state plays that same clip, or plays none: a state that waits for the end of its own clip, as an attack
/// wind-up, would never end under another clip that loops, as a walk the host reported a moment late.
/// </summary>
internal static class HandoverClip {
    /// <param name="reported">The clip the previous host last showed, or empty without one.</param>
    /// <param name="stateClips">The clips the actions of the resumed state play.</param>
    public static bool Resumes(string reported, IReadOnlyCollection<string> stateClips) {
        if (string.IsNullOrEmpty(reported)) return false;
        if (stateClips.Count == 0) return true;
        foreach (var clip in stateClips) {
            if (clip == reported) return true;
        }

        return false;
    }
}
