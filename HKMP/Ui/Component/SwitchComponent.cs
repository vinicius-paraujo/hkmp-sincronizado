using System;
using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.UI;

namespace Hkmp.Ui.Component;

/// <summary>
/// An on and off switch at the right end of its area, with its state in words beside it.
/// </summary>
internal class SwitchComponent : FormPartComponent {
    private const float KnobTravel = 15f;

    private static readonly Vector2 FrameSize = new Vector2(68f, 34f);
    private static readonly Color OnColor = new Color32(0xD9, 0xBD, 0x7A, 0xFF);
    private static readonly Color OffColor = new Color32(0xFF, 0xFF, 0xFF, 0xB8);

    private readonly Image _frame;
    private readonly Image _knob;
    private readonly Text _state;
    private readonly float _frameX;
    private bool _isOn;
    private string _onText = "";
    private string _offText = "";

    public SwitchComponent(ComponentGroup componentGroup, Vector2 position, Vector2 size)
        : base(componentGroup, position, size) {
        _frameX = (size.x - FrameSize.x) / 2f;
        _frame = AddImage(new Vector2(_frameX, 0f), FrameSize, FormSprites.SwitchLine);
        _knob = AddImage(new Vector2(_frameX, 0f), new Vector2(22f, 22f), FormSprites.Knob);
        _state = AddText(0f, 0f, new Vector2(size.x - FrameSize.x - 20f, size.y), FontManager.UIFontRegular, 28,
            TextAnchor.MiddleRight);
        SetOnPress(() => {
            SetOn(!_isOn);
            Toggled?.Invoke(_isOn);
        });
        Refresh();
    }

    /// <summary>
    /// Event that is executed when the player turns the switch, with its new state.
    /// </summary>
    public event Action<bool> Toggled;

    /// <summary>
    /// Sets the words for each state.
    /// </summary>
    public void SetTexts(string on, string off) {
        _onText = on;
        _offText = off;
        Refresh();
    }

    /// <summary>
    /// Sets the state of the switch.
    /// </summary>
    public void SetOn(bool on) {
        _isOn = on;
        State.SetOn(on);
        Refresh();
    }

    /// <inheritdoc />
    protected override void Refresh() {
        // The hidden state is drawn while the part is still being built
        if (_state == null) {
            return;
        }

        var resting = Color.Lerp(OffColor, Color.white, State.Hover);
        var color = Color.Lerp(resting, OnColor, State.On);
        _state.text = _isOn ? _onText : _offText;
        _state.color = Color.Lerp(resting, Color.white, State.On);
        _frame.color = color;
        _knob.color = color;
        _knob.rectTransform.anchoredPosition = new Vector2(_frameX + Mathf.Lerp(-KnobTravel, KnobTravel, State.On), 0f);
    }
}
