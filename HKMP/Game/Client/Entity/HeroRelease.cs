using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// Lets this game's knight go from an object about to be switched off. A platform such as a lift makes the knight its
/// child while he stands on it, and lets him go when he leaves it; an object switched off with the knight inside
/// switches him off too, and the game cannot let him go while the object is being switched off, so he stayed inside,
/// frozen where the object was.
/// </summary>
internal static class HeroRelease {
    /// <summary>Lets the knight go if he is inside the given object.</summary>
    /// <param name="obj">The object about to be switched off.</param>
    public static void From(GameObject obj) {
        var hero = HeroController.instance;
        if (obj == null || hero == null || !hero.transform.IsChildOf(obj.transform)) return;

        // As the platform does when the knight steps off it.
        hero.SetHeroParent(null);
        var body = hero.GetComponent<Rigidbody2D>();
        if (body != null) body.interpolation = RigidbodyInterpolation2D.Interpolate;
    }
}
