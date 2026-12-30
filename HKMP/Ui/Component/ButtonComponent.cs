using System;
using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Hkmp.Ui.Component;

/// <inheritdoc cref="IButtonComponent" />
internal class ButtonComponent : Component, IButtonComponent {
    /// <summary>
    /// The default width of a button.
    /// </summary>
    private const float DefaultWidth = 240f;

    /// <summary>
    /// The default height of a button.
    /// </summary>
    public const float DefaultHeight = 38f;

    /// <summary>
    /// The background sprites.
    /// </summary>
    private readonly MultiStateSprite _bgSprite;

    /// <summary>
    /// The Unity Text component.
    /// </summary>
    private readonly Text _text;

    /// <summary>
    /// The Unity Image component.
    /// </summary>
    private readonly Image _image;

    /// <summary>
    /// The action that is executed when the button is pressed.
    /// </summary>
    private Action _onPress;

    /// <summary>
    /// Whether the button is interactable (i.e. can be pressed).
    /// </summary>
    private bool _interactable;

    /// <summary>
    /// Whether the user is hovering over the button.
    /// </summary>
    private bool _isHover;

    /// <summary>
    /// Whether the user has their mouse down on the button.
    /// </summary>
    private bool _isMouseDown;

    public ButtonComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        string text
    ) : this(
        componentGroup,
        position,
        new Vector2(DefaultWidth, DefaultHeight),
        text,
        TextureManager.ButtonBg,
        FontManager.UIFontRegular,
        UiManager.NormalFontSize) {
    }

    public ButtonComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        Vector2 size,
        string text,
        MultiStateSprite bgSprite,
        Font font,
        int fontSize
    ) : this(
        componentGroup,
        position,
        size,
        text,
        bgSprite,
        font,
        Color.white,
        fontSize
    ) {
    }

    public ButtonComponent(
        ComponentGroup componentGroup,
        Vector2 position,
        Vector2 size,
        string text,
        MultiStateSprite bgSprite,
        Font font,
        Color textColor,
        int fontSize
    ) : base(componentGroup, position, size) {
        _bgSprite = bgSprite;
        _interactable = true;

        // Create background image
        _image = GameObject.AddComponent<Image>();
        _image.sprite = bgSprite.Neutral;
        _image.type = Image.Type.Sliced;

        // Create the text component in the button
        var textObject = new GameObject();
        textObject.AddComponent<RectTransform>().sizeDelta = size;
        _text = textObject.AddComponent<Text>();
        _text.text = text;
        _text.font = font;
        _text.fontSize = fontSize;
        _text.alignment = TextAnchor.MiddleCenter;
        _text.supportRichText = true;
        _text.color = textColor;

        // Set the transform parent to the ButtonComponent gameObject
        textObject.transform.SetParent(GameObject.transform, false);
        Object.DontDestroyOnLoad(textObject);

        var eventTrigger = GameObject.AddComponent<EventTrigger>();
        _isMouseDown = false;
        _isHover = false;

        AddEventTrigger(eventTrigger, EventTriggerType.PointerEnter, data => {
            _isHover = true;

            if (_interactable) {
                _image.sprite = bgSprite.Hover;
                ReplayCursors();
            }
        });
        AddEventTrigger(eventTrigger, EventTriggerType.PointerExit, data => {
            _isHover = false;
            if (_interactable && !_isMouseDown) {
                _image.sprite = bgSprite.Neutral;
            }
        });
        AddEventTrigger(eventTrigger, EventTriggerType.PointerDown, data => {
            _isMouseDown = true;

            if (_interactable) {
                _image.sprite = bgSprite.Active;
            }
        });
        AddEventTrigger(eventTrigger, EventTriggerType.PointerUp, data => {
            _isMouseDown = false;

            if (_interactable) {
                if (_isHover) {
                    _image.sprite = bgSprite.Hover;
                    Flash();
                    _onPress?.Invoke();
                } else {
                    _image.sprite = bgSprite.Neutral;
                }
            }
        });
    }

    /// <inheritdoc />
    public void SetText(string text) {
        _text.text = text;
        PlaceCursors();
    }

    /// <summary>
    /// The size of what is copied from the main menu, whose label is larger than the button's.
    /// </summary>
    private const float GameScale = 0.45f;

    private RectTransform _leftCursor;
    private RectTransform _rightCursor;
    private Animator _flash;

    /// <summary>
    /// Shows the game's own menu cursors on both sides of the label and its flash when pressed, copied from a button
    /// of the main menu so the mod ships none of the game's art. Without a main menu button to copy, the button stays without cursors.
    /// </summary>
    public void AddGameCursors() {
        var source = UIManager.instance == null || UIManager.instance.mainMenuScreen == null
            ? null
            : UIManager.instance.mainMenuScreen.GetComponentInChildren<MenuButton>(true);
        if (source == null || source.leftCursor == null || source.rightCursor == null) {
            return;
        }

        _leftCursor = CopyCursor(source.leftCursor);
        _rightCursor = CopyCursor(source.rightCursor);
        PlaceCursors();

        if (source.flashEffect != null) {
            // Beside the button instead of in it, so the flash still plays when the press hides the form. The flash
            // stretches to its parent, which therefore gets the size of the game's button.
            var frame = new GameObject("Flash", typeof(RectTransform));
            Object.DontDestroyOnLoad(frame);
            frame.transform.SetParent(GameObject.transform.parent, false);
            frame.transform.position = GameObject.transform.position;
            frame.transform.localScale = Vector3.one * GameScale;
            ((RectTransform) frame.transform).sizeDelta = ((RectTransform) source.transform).rect.size;
            _flash = Object.Instantiate(source.flashEffect.gameObject, frame.transform, false).GetComponent<Animator>();
        }
    }

    // Opens the cursors again, as the game does on the button the mouse reaches
    private void ReplayCursors() {
        if (_leftCursor == null) {
            return;
        }

        foreach (var cursor in new[] { _leftCursor, _rightCursor }) {
            var animator = cursor.GetComponent<Animator>();
            animator.Rebind();
            animator.SetTrigger("show");
        }
    }

    private void Flash() {
        if (_flash == null) {
            return;
        }

        _flash.ResetTrigger("Flash");
        _flash.SetTrigger("Flash");
    }

    private RectTransform CopyCursor(Animator original) {
        var copy = Object.Instantiate(original.gameObject, GameObject.transform, false);
        copy.AddComponent<ShownCursor>();
        var rect = (RectTransform) copy.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.localScale *= GameScale;
        return rect;
    }

    private void PlaceCursors() {
        if (_leftCursor == null) {
            return;
        }

        var offset = Mathf.Min(_text.preferredWidth, _text.rectTransform.sizeDelta.x) / 2f + 48f;
        _leftCursor.anchoredPosition = new Vector2(-offset, 0f);
        _rightCursor.anchoredPosition = new Vector2(offset, 0f);
    }

    /// <summary>
    /// Keeps a copied cursor visible. Its animator forgets the trigger whenever the menu hides it, so the
    /// trigger is set again each time it appears.
    /// </summary>
    private class ShownCursor : MonoBehaviour {
        private void OnEnable() {
            var animator = GetComponent<Animator>();
            animator.ResetTrigger("hide");
            animator.SetTrigger("show");
        }
    }

    /// <summary>
    /// Sets the color of the text, keeping its current opacity.
    /// </summary>
    /// <param name="color">The color.</param>
    public void SetTextColor(Color color) {
        color.a *= _text.color.a > 0f ? 1f : 0f;
        _text.color = color;
    }

    /// <inheritdoc />
    public void SetOnPress(Action action) {
        _onPress = action;
    }

    /// <inheritdoc />
    public void SetInteractable(bool interactable) {
        _interactable = interactable;

        var color = _text.color;

        if (interactable) {
            _image.sprite = _bgSprite.Neutral;
            color.a = 1f;
        } else {
            _image.sprite = _bgSprite.Disabled;
            color.a = NotInteractableOpacity;
        }

        _text.color = color;
    }

    /// <summary>
    /// Evaluates the state of the button to make sure the background sprite is correct.
    /// </summary>
    private void EvaluateState() {
        if (GameObject == null || _image == null) {
            return;
        }

        if (!GameObject.activeSelf) {
            _image.sprite = _interactable ? _bgSprite.Neutral : _bgSprite.Disabled;

            _isHover = false;
            _isMouseDown = false;
        }
    }

    /// <inheritdoc />
    public override void SetGroupActive(bool groupActive) {
        base.SetGroupActive(groupActive);

        EvaluateState();
    }

    /// <inheritdoc />
    public override void SetActive(bool active) {
        base.SetActive(active);

        EvaluateState();
    }
}
