using Hkmp.Ui.Component;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hkmp.Ui;

/// <summary>
/// Keeps the back button of the multiplayer menu behind the form's own action: smaller, dimmer and without the menu
/// cursors. The button stays selected, as the only one of its screen, so the cancel key still leaves the menu.
/// </summary>
internal class QuietBackButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
    private static readonly Color Resting = new Color32(0xFF, 0xFF, 0xFF, 0xB8);

    private Text _label;
    private Transition _state;

    /// <summary>
    /// Applies the look to a button.
    /// </summary>
    /// <param name="button">The button of the menu.</param>
    public static void Attach(MenuButton button) {
        button.transform.localScale *= 0.8f;
        foreach (var cursor in new[] { button.leftCursor, button.rightCursor }) {
            if (cursor != null) {
                // The game shows and hides the cursors itself, so they are made too small to see instead
                cursor.transform.localScale = Vector3.zero;
            }
        }

        button.gameObject.AddComponent<QuietBackButton>();
    }

    private void Awake() {
        _label = GetComponentInChildren<Text>(true);
        _label.color = Resting;
        _state = Transition.Add(gameObject, () => _label.color = Color.Lerp(Resting, Color.white, _state.Hover));
    }

    // The player can change the game's language while the game runs
    private void OnEnable() => _label.text = Language.Language.Get("NAV_BACK", "MainMenu");

    /// <inheritdoc />
    public void OnPointerEnter(PointerEventData eventData) => _state.SetHover(true);

    /// <inheritdoc />
    public void OnPointerExit(PointerEventData eventData) => _state.SetHover(false);
}
