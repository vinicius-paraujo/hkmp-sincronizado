using System.Collections.Generic;
using Hkmp.Networking.Packet;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

/// <summary>
/// How one drawn part of a body looks: whether its renderer draws, which sprite it shows, its tint and its material's
/// colour, and the animation it plays and how far into it.
/// </summary>
/// <remarks>
/// The original and the replica are separate objects, and each player runs only one of them. Whatever a machine or
/// an effect set on the drawing of the one shown, such as Soul Master's mask fading to clear or a Mantis Lord throne
/// left on the last frame of its clip, is lost when the other one is shown instead: the mask came back black and the
/// thrones replayed their clip at every change of host. The look travels with the body so every player draws the
/// same thing.
/// </remarks>
internal sealed class BodyLook {
    private const byte RendererFlag = 1, RendererOnFlag = 2, SpriteFlag = 4, TintFlag = 8, MaterialFlag = 16,
        AnimatorFlag = 32, PlayingFlag = 64;

    private const string ColorProperty = "_Color";

    private bool _hasRenderer, _rendererOn;
    private bool _hasSprite;
    private string _collection = "";
    private int _spriteId;
    private Color32 _spriteColor;
    private bool _hasTint;
    private Color32 _tint;
    private bool _hasMaterialColor;
    private Color32 _materialColor;
    private bool _hasAnimator, _playing;
    private string _clip = "";
    private float _clipTime;

    /// <summary>Whether the object has anything drawn to describe.</summary>
    public bool IsEmpty => !_hasRenderer && !_hasSprite && !_hasTint && !_hasMaterialColor && !_hasAnimator;

    /// <summary>Reads how the object looks now.</summary>
    public static BodyLook Of(GameObject part) {
        var look = new BodyLook();
        var renderer = part.GetComponent<Renderer>();
        if (renderer != null) {
            look._hasRenderer = true;
            look._rendererOn = renderer.enabled;
            // The shared material is the object's own copy once anything changed its colour.
            var material = renderer.sharedMaterial;
            if (material != null && material.HasProperty(ColorProperty)) {
                look._hasMaterialColor = true;
                look._materialColor = material.color;
            }
        }

        var sprite = part.GetComponent<tk2dBaseSprite>();
        if (sprite != null && sprite.Collection != null) {
            look._hasSprite = true;
            look._collection = sprite.Collection.spriteCollectionName ?? "";
            look._spriteId = sprite.spriteId;
            look._spriteColor = sprite.color;
        }

        var spriteRenderer = part.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) {
            look._hasTint = true;
            look._tint = spriteRenderer.color;
        }

        var animator = part.GetComponent<tk2dSpriteAnimator>();
        if (animator != null && animator.CurrentClip != null) {
            look._hasAnimator = true;
            look._clip = animator.CurrentClip.name;
            look._playing = animator.Playing;
            look._clipTime = animator.ClipTimeSeconds;
        }

        return look;
    }

    /// <summary>
    /// Draws the object as described. A clip already playing here goes on undisturbed unless the look is applied
    /// exactly, as when one object takes over from the other on the same player.
    /// </summary>
    /// <param name="part">The object to draw.</param>
    /// <param name="exact">Whether a playing clip is set to the described time even when it already plays.</param>
    /// <param name="allowAnimation">Called before the object's animator is played, for an animator that only plays
    /// when allowed.</param>
    public void ApplyTo(GameObject part, bool exact, System.Action<tk2dSpriteAnimator> allowAnimation) {
        var renderer = part.GetComponent<Renderer>();
        if (renderer != null && _hasRenderer) renderer.enabled = _rendererOn;
        if (renderer != null && _hasMaterialColor) {
            var material = renderer.sharedMaterial;
            // Only a colour that differs gets the object its own material, as the game itself does when it fades one.
            if (material != null && material.HasProperty(ColorProperty) && !Same(material.color, _materialColor)) {
                renderer.material.color = _materialColor;
            }
        }

        var spriteRenderer = part.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null && _hasTint) spriteRenderer.color = _tint;

        var sprite = part.GetComponent<tk2dBaseSprite>();
        if (sprite != null && _hasSprite) sprite.color = _spriteColor;

        var animator = part.GetComponent<tk2dSpriteAnimator>();
        var clip = animator != null && _hasAnimator ? animator.GetClipByName(_clip) : null;
        if (clip != null && _playing) {
            if (exact || !animator.IsPlaying(clip)) {
                allowAnimation?.Invoke(animator);
                animator.PlayFrom(clip, _clipTime);
            }
            return;
        }

        // A clip that stopped, or no clip, leaves the sprite where it was set, which only the sprite itself tells.
        if (animator != null && animator.Playing && _hasAnimator && !_playing) animator.Stop();
        if (sprite != null && _hasSprite && sprite.Collection != null
            && sprite.Collection.spriteCollectionName == _collection && sprite.spriteId != _spriteId) {
            sprite.spriteId = _spriteId;
        }
    }

    /// <summary>
    /// Whether the other look draws the same. The point in a playing clip, and the sprite it shows, change every
    /// frame and are not a change of look; they are sent along with any other change and at intervals.
    /// </summary>
    public bool SameAs(BodyLook other) =>
        other != null && other._hasRenderer == _hasRenderer && other._rendererOn == _rendererOn
        && other._hasSprite == _hasSprite && other._collection == _collection
        && (_playing || other._spriteId == _spriteId) && Same(other._spriteColor, _spriteColor)
        && other._hasTint == _hasTint && Same(other._tint, _tint)
        && other._hasMaterialColor == _hasMaterialColor && Same(other._materialColor, _materialColor)
        && other._hasAnimator == _hasAnimator && other._clip == _clip && other._playing == _playing;

    private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

    public void Write(Packet packet) {
        byte flags = 0;
        if (_hasRenderer) flags |= RendererFlag;
        if (_rendererOn) flags |= RendererOnFlag;
        if (_hasSprite) flags |= SpriteFlag;
        if (_hasTint) flags |= TintFlag;
        if (_hasMaterialColor) flags |= MaterialFlag;
        if (_hasAnimator) flags |= AnimatorFlag;
        if (_playing) flags |= PlayingFlag;
        packet.Write(flags);
        if (_hasSprite) {
            packet.Write(_collection);
            packet.Write(_spriteId);
            WriteColor(packet, _spriteColor);
        }
        if (_hasTint) WriteColor(packet, _tint);
        if (_hasMaterialColor) WriteColor(packet, _materialColor);
        if (_hasAnimator) {
            packet.Write(_clip);
            packet.Write(_clipTime);
        }
    }

    public static BodyLook Read(Packet packet) {
        var flags = packet.ReadByte();
        var look = new BodyLook {
            _hasRenderer = (flags & RendererFlag) != 0,
            _rendererOn = (flags & RendererOnFlag) != 0,
            _hasSprite = (flags & SpriteFlag) != 0,
            _hasTint = (flags & TintFlag) != 0,
            _hasMaterialColor = (flags & MaterialFlag) != 0,
            _hasAnimator = (flags & AnimatorFlag) != 0,
            _playing = (flags & PlayingFlag) != 0,
        };
        if (look._hasSprite) {
            look._collection = packet.ReadString();
            look._spriteId = packet.ReadInt();
            look._spriteColor = ReadColor(packet);
        }
        if (look._hasTint) look._tint = ReadColor(packet);
        if (look._hasMaterialColor) look._materialColor = ReadColor(packet);
        if (look._hasAnimator) {
            look._clip = packet.ReadString();
            look._clipTime = packet.ReadFloat();
        }

        return look;
    }

    private static void WriteColor(Packet packet, Color32 color) {
        packet.Write(color.r);
        packet.Write(color.g);
        packet.Write(color.b);
        packet.Write(color.a);
    }

    private static Color32 ReadColor(Packet packet) =>
        new Color32(packet.ReadByte(), packet.ReadByte(), packet.ReadByte(), packet.ReadByte());

    public override string ToString() =>
        (_hasRenderer ? $"renderer {_rendererOn}" : "no renderer") +
        (_hasSprite ? $", sprite {_spriteId}" : "") +
        (_hasMaterialColor ? $", colour {_materialColor}" : "") +
        (_hasAnimator ? $", clip '{_clip}' {(_playing ? $"at {_clipTime:F2}s" : "stopped")}" : "");
}

/// <summary>
/// The looks of a body and of its own drawn children. A child is named by its name and by its place among siblings of
/// the same name, never by its position: the order of siblings can differ between copies of the game. Children that
/// are entities of their own are left out, since they carry their own look, and so is a child with nothing drawn in
/// it, so a body holding a whole room, such as an arena, sends only what is drawn.
/// </summary>
internal sealed class BodyLooks {
    private sealed class Part {
        public string Name;
        public ushort Occurrence;
        public BodyLooks Looks;
    }

    private BodyLook _look;
    private readonly List<Part> _children = new List<Part>();

    /// <summary>Reads the looks of the body and of every own child that draws anything.</summary>
    public static BodyLooks Of(GameObject body) => Of(body, isBody: true);

    private static BodyLooks Of(GameObject part, bool isBody) {
        var looks = new BodyLooks { _look = BodyLook.Of(part) };
        var seen = new Dictionary<string, ushort>();
        foreach (var child in OwnChildren(part)) {
            var name = child.name;
            seen.TryGetValue(name, out var occurrence);
            seen[name] = (ushort)(occurrence + 1);
            var childLooks = Of(child, isBody: false);
            if (childLooks != null) {
                looks._children.Add(new Part { Name = name, Occurrence = occurrence, Looks = childLooks });
            }
        }

        return !isBody && looks._look.IsEmpty && looks._children.Count == 0 ? null : looks;
    }

    private static IEnumerable<GameObject> OwnChildren(GameObject part) {
        foreach (Transform child in part.transform) {
            if (!RegisteredEntities.IsEntity(child.gameObject)) yield return child.gameObject;
        }
    }

    /// <summary>
    /// Draws the body and its own children as described; a listed child the body lacks is skipped.
    /// </summary>
    /// <param name="body">The object to draw.</param>
    /// <param name="exact">Whether playing clips are set to the described time even when already playing.</param>
    /// <param name="allowAnimation">Called before an animator is played, for one that only plays when allowed.</param>
    public void ApplyTo(GameObject body, bool exact, System.Action<tk2dSpriteAnimator> allowAnimation) {
        _look.ApplyTo(body, exact, allowAnimation);
        ApplyChildrenTo(body, exact);
    }

    /// <summary>
    /// Draws the body's own children as described, leaving the body itself as it is.
    /// </summary>
    /// <param name="body">The object whose children are drawn.</param>
    /// <param name="exact">Whether playing clips are set to the described time even when already playing.</param>
    public void ApplyChildrenTo(GameObject body, bool exact) {
        var byName = new Dictionary<string, List<GameObject>>();
        foreach (var child in OwnChildren(body)) {
            if (!byName.TryGetValue(child.name, out var list)) {
                list = new List<GameObject>();
                byName[child.name] = list;
            }
            list.Add(child);
        }

        foreach (var part in _children) {
            if (byName.TryGetValue(part.Name, out var matches) && part.Occurrence < matches.Count) {
                part.Looks.ApplyTo(matches[part.Occurrence], exact, allowAnimation: null);
            }
        }
    }

    /// <summary>Whether the other tree draws the same, part by part.</summary>
    public bool SameAs(BodyLooks other) {
        if (other == null || !_look.SameAs(other._look) || other._children.Count != _children.Count) return false;
        for (var i = 0; i < _children.Count; i++) {
            var mine = _children[i];
            var theirs = other._children[i];
            if (mine.Name != theirs.Name || mine.Occurrence != theirs.Occurrence || !mine.Looks.SameAs(theirs.Looks)) {
                return false;
            }
        }

        return true;
    }

    public void Write(Packet packet) {
        _look.Write(packet);
        packet.Write((ushort)_children.Count);
        foreach (var part in _children) {
            packet.Write(part.Name);
            packet.Write(part.Occurrence);
            part.Looks.Write(packet);
        }
    }

    public static BodyLooks Read(Packet packet) {
        var looks = new BodyLooks { _look = BodyLook.Read(packet) };
        var count = packet.ReadUShort();
        for (var i = 0; i < count; i++) {
            looks._children.Add(new Part {
                Name = packet.ReadString(), Occurrence = packet.ReadUShort(), Looks = Read(packet),
            });
        }

        return looks;
    }

    public override string ToString() => $"{_look}, {_children.Count} drawn children";
}
