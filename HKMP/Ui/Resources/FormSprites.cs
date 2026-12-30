using System;
using UnityEngine;

namespace Hkmp.Ui.Resources;

/// <summary>
/// Sprites of the multiplayer form, drawn in code because they are plain shapes that take their color from the image.
/// </summary>
internal static class FormSprites {
    /// <summary>
    /// How many pixels are drawn for each unit of the interface, so the shapes stay sharp above 1080p.
    /// </summary>
    private const int Detail = 3;

    private const int CardCorner = 11;

    public static readonly MultiStateSprite Field = States(Block(true));
    public static readonly MultiStateSprite Clear = States(Block(false));

    /// <summary>A plain white block.</summary>
    public static readonly Sprite Solid = Shape(4, 4, 0, (_, _) => 1f);

    /// <summary>A card with rounded corners, stretched to any size.</summary>
    public static readonly Sprite CardFill = Shape(32, 32, CardCorner, (x, y) => Inside(Card(x, y)));

    /// <summary>The thin outline of a card.</summary>
    public static readonly Sprite CardLine = Shape(32, 32, CardCorner, (x, y) => Outline(Card(x, y), 1.4f));

    /// <summary>The outline of the selected card.</summary>
    public static readonly Sprite CardSelectedLine = Shape(32, 32, CardCorner, (x, y) => Outline(Card(x, y), 2.6f));

    /// <summary>The mark of an option not chosen.</summary>
    public static readonly Sprite DiamondLine = Shape(28, 28, 0, (x, y) => Outline(Diamond(x, y, 13f), 1.8f));

    /// <summary>The mark of the chosen option.</summary>
    public static readonly Sprite DiamondChosen = Shape(28, 28, 0,
        (x, y) => Mathf.Max(Outline(Diamond(x, y, 13f), 1.8f), Inside(Diamond(x, y, 6f))));

    /// <summary>The knob of a switch.</summary>
    public static readonly Sprite Knob = Shape(22, 22, 0, (x, y) => Inside(Diamond(x, y, 10f)));

    /// <summary>The frame of a switch, a block with pointed ends.</summary>
    public static readonly Sprite SwitchLine = Shape(68, 34, 0, (x, y) => Outline(Pointed(x, y, 33f, 15.5f), 1.8f));

    private static MultiStateSprite States(Sprite sprite) => new MultiStateSprite {
        Neutral = sprite, Hover = sprite, Active = sprite, Disabled = sprite
    };

    // A field has only the line under it; a button has nothing but still takes the mouse.
    private static Sprite Block(bool bottomLine) {
        var texture = new Texture2D(8, 8, TextureFormat.ARGB32, false) {
            wrapMode = TextureWrapMode.Clamp
        };
        for (var px = 0; px < 8; px++) {
            for (var py = 0; py < 8; py++) {
                texture.SetPixel(px, py, bottomLine && py < 2 ? Color.white : Color.clear);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one / 2f, 100f, 0, SpriteMeshType.FullRect,
            new Vector4(3, 3, 3, 3));
    }

    /// <summary>
    /// Draws a white shape from how much of each point it covers, measured from the shape's centre.
    /// </summary>
    private static Sprite Shape(int width, int height, int border, Func<float, float, float> coverage) {
        var texture = new Texture2D(width * Detail, height * Detail, TextureFormat.ARGB32, true) {
            // Smaller versions keep the thin lines visible at low resolutions
            filterMode = FilterMode.Trilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        for (var px = 0; px < texture.width; px++) {
            for (var py = 0; py < texture.height; py++) {
                var x = (px + 0.5f) / Detail - width / 2f;
                var y = (py + 0.5f) / Detail - height / 2f;
                texture.SetPixel(px, py, new Color(1f, 1f, 1f, coverage(x, y)));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one / 2f, 100f * Detail, 0,
            SpriteMeshType.FullRect, Vector4.one * (border * Detail));
    }

    // The distances below are negative inside the shape, in units of the interface.
    private static float Card(float x, float y) {
        const float half = 16f - CardCorner;
        var dx = Mathf.Max(Mathf.Abs(x) - half, 0f);
        var dy = Mathf.Max(Mathf.Abs(y) - half, 0f);
        return Mathf.Sqrt(dx * dx + dy * dy) - CardCorner;
    }

    private static float Diamond(float x, float y, float radius) =>
        (Mathf.Abs(x) + Mathf.Abs(y) - radius) / Mathf.Sqrt(2f);

    private static float Pointed(float x, float y, float halfWidth, float halfHeight) =>
        Mathf.Max(Mathf.Abs(y) - halfHeight, (Mathf.Abs(x) + Mathf.Abs(y) - halfWidth) / Mathf.Sqrt(2f));

    private static float Inside(float distance) => Mathf.Clamp01(0.5f - distance * Detail);

    private static float Outline(float distance, float width) => Inside(distance) * (1f - Inside(distance + width));
}
