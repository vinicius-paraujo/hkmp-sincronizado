namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Whether a sample of an enemy differs from the last one logged. A sample that repeats the previous one adds nothing
/// to the log and buries the lines around it, while one that changed is what shows a divergence between two players.
/// </summary>
internal sealed class SampleChange {
    /// <summary>How far the body must move from where the last logged sample had it, in units.</summary>
    public const float PositionMargin = 0.1f;

    /// <summary>How much the velocity must change from the last logged sample, in units per second.</summary>
    public const float VelocityMargin = 0.1f;

    private bool _logged;
    private float _x;
    private float _y;
    private float _velocityX;
    private float _velocityY;
    private string _rest;

    /// <summary>
    /// Whether the sample differs from the last one logged. When it does, it becomes the one later samples are
    /// compared with.
    /// </summary>
    /// <param name="x">The horizontal position of the body.</param>
    /// <param name="y">The vertical position of the body.</param>
    /// <param name="velocityX">The horizontal velocity of the body.</param>
    /// <param name="velocityY">The vertical velocity of the body.</param>
    /// <param name="rest">Everything else the sample shows, such as the role, gravity, clip and states.</param>
    public bool Differs(float x, float y, float velocityX, float velocityY, string rest) {
        var differs = !_logged
                      || Distance(x - _x, y - _y) > PositionMargin
                      || Distance(velocityX - _velocityX, velocityY - _velocityY) > VelocityMargin
                      || rest != _rest;
        if (!differs) {
            return false;
        }

        _logged = true;
        _x = x;
        _y = y;
        _velocityX = velocityX;
        _velocityY = velocityY;
        _rest = rest;
        return true;
    }

    private static float Distance(float dx, float dy) => (float) System.Math.Sqrt(dx * dx + dy * dy);
}
