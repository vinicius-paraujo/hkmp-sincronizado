using System;
using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hkmp.Ui.Component;

/// <summary>
/// A part of the multiplayer form made of several images and texts that reacts to the mouse as one.
/// </summary>
internal abstract class FormPartComponent : Component {
    private readonly Vector2 _size;

    /// <summary>
    /// Whether the mouse is over the part.
    /// </summary>
    protected bool IsHover { get; private set; }

    /// <summary>
    /// The action that is executed when the part is pressed.
    /// </summary>
    private Action _onPress;

    protected FormPartComponent(ComponentGroup componentGroup, Vector2 position, Vector2 size)
        : base(componentGroup, position, size) {
        _size = size;

        // Invisible, but it takes the mouse over the whole part
        var area = GameObject.AddComponent<Image>();
        area.sprite = FormSprites.Clear.Neutral;

        var eventTrigger = GameObject.AddComponent<EventTrigger>();
        AddEventTrigger(eventTrigger, EventTriggerType.PointerEnter, _ => SetHover(true));
        AddEventTrigger(eventTrigger, EventTriggerType.PointerExit, _ => SetHover(false));
        AddEventTrigger(eventTrigger, EventTriggerType.PointerClick, _ => _onPress?.Invoke());
    }

    /// <summary>
    /// Sets the action that is executed when the part is pressed.
    /// </summary>
    /// <param name="action">The action.</param>
    public void SetOnPress(Action action) {
        _onPress = action;
    }

    /// <inheritdoc />
    public override void SetGroupActive(bool groupActive) {
        base.SetGroupActive(groupActive);
        ForgetHover();
    }

    /// <inheritdoc />
    public override void SetActive(bool active) {
        base.SetActive(active);
        ForgetHover();
    }

    /// <summary>
    /// Applies the colors and images of the current state.
    /// </summary>
    protected abstract void Refresh();

    /// <summary>
    /// Adds an image to the part.
    /// </summary>
    /// <param name="offset">The centre of the image, from the centre of the part.</param>
    /// <param name="size">The size of the image.</param>
    /// <param name="sprite">The sprite.</param>
    protected Image AddImage(Vector2 offset, Vector2 size, Sprite sprite) {
        var image = AddChild(offset, size).AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>
    /// Adds a text to the part.
    /// </summary>
    /// <param name="left">The left edge of the text, from the left edge of the part.</param>
    /// <param name="top">The top edge of the text, from the top edge of the part.</param>
    /// <param name="size">The size of the text's area.</param>
    /// <param name="font">The font.</param>
    /// <param name="fontSize">The font size.</param>
    /// <param name="alignment">The alignment in the area.</param>
    protected Text AddText(float left, float top, Vector2 size, Font font, int fontSize, TextAnchor alignment) {
        var offset = new Vector2(left + size.x / 2f - _size.x / 2f, _size.y / 2f - top - size.y / 2f);
        var text = AddChild(offset, size).AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private GameObject AddChild(Vector2 offset, Vector2 size) {
        var child = new GameObject();
        var rect = child.AddComponent<RectTransform>();
        rect.sizeDelta = size;
        rect.anchoredPosition = offset;
        child.transform.SetParent(GameObject.transform, false);
        Object.DontDestroyOnLoad(child);
        return child;
    }

    private void SetHover(bool hover) {
        IsHover = hover;
        Refresh();
    }

    // A part hidden under the mouse never hears that the mouse left it
    private void ForgetHover() {
        if (IsHover && GameObject != null && !GameObject.activeSelf) {
            SetHover(false);
        }
    }
}
