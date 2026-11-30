namespace Hkmp.Game.Client.Entity;

/// <summary>
/// The frame of a clip that a resumed state reached, so a new scene host shows an attack where it was instead of
/// playing it from the start.
/// </summary>
internal static class HandoverFrame {
    /// <summary>
    /// The frame a clip reached after the given time: the last one for a clip played once, and the frame within the
    /// current round for a looping clip.
    /// </summary>
    /// <param name="elapsed">How long the clip has played, in seconds.</param>
    /// <param name="fps">The clip's frames per second.</param>
    /// <param name="frames">How many frames the clip has.</param>
    /// <param name="loops">Whether the clip starts over at its end.</param>
    public static int Reached(float elapsed, float fps, int frames, bool loops) {
        if (frames <= 0 || elapsed <= 0f || fps <= 0f) return 0;
        var reached = (int) (elapsed * fps);
        return loops ? reached % frames : System.Math.Min(reached, frames - 1);
    }
}
