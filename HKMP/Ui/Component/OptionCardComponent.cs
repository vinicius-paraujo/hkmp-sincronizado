using Hkmp.Ui.Resources;
using UnityEngine;
using UnityEngine.UI;

namespace Hkmp.Ui.Component;

/// <summary>
/// One of the options of a choice: a card with the option's name and what it does, marked when it is the chosen one.
/// </summary>
internal class OptionCardComponent : FormPartComponent {
    private const float TextLeft = 71f;
    private const float TextRight = 40f;

    private static readonly Color ChosenLine = new Color32(0xD9, 0xBD, 0x7A, 0xFF);
    private static readonly Color ChosenFill = new Color32(0x00, 0x00, 0x00, 0xA0);
    private static readonly Color OtherLine = new Color32(0xFF, 0xFF, 0xFF, 0x59);
    private static readonly Color OtherFill = new Color32(0x00, 0x00, 0x00, 0x66);
    private static readonly Color OtherText = new Color32(0xFF, 0xFF, 0xFF, 0xB8);

    private readonly Image _fill;
    private readonly Image _line;
    private readonly Image _chosenLine;
    private readonly Image _mark;
    private readonly Image _chosenMark;
    private readonly Text _name;
    private readonly Text _description;

    public OptionCardComponent(ComponentGroup componentGroup, Vector2 position, Vector2 size)
        : base(componentGroup, position, size) {
        _fill = AddImage(Vector2.zero, size, FormSprites.CardFill);
        _line = AddImage(Vector2.zero, size, FormSprites.CardLine);
        _chosenLine = AddImage(Vector2.zero, size, FormSprites.CardSelectedLine);
        var markPosition = new Vector2(39f - size.x / 2f, size.y / 2f - 39f);
        _mark = AddImage(markPosition, new Vector2(28f, 28f), FormSprites.DiamondLine);
        _chosenMark = AddImage(markPosition, new Vector2(28f, 28f), FormSprites.DiamondChosen);

        var width = size.x - TextLeft - TextRight;
        _name = AddText(TextLeft, 20f, new Vector2(width, 36f), FontManager.UITitleFont, 26, TextAnchor.MiddleLeft);
        _description = AddText(TextLeft, 63f, new Vector2(width, 64f), FontManager.UIFontRegular, 25, TextAnchor.UpperLeft);
        Refresh();
    }

    /// <summary>
    /// Sets the option's name and what it does.
    /// </summary>
    public void SetTexts(string name, string description) {
        _name.text = name;
        _description.text = description;
    }

    /// <summary>
    /// Sets whether this is the chosen option.
    /// </summary>
    public void SetChosen(bool chosen) => State.SetOn(chosen);

    /// <inheritdoc />
    protected override void Refresh() {
        // The hidden state is drawn while the part is still being built
        if (_description == null) {
            return;
        }

        var chosen = State.On;
        var text = Color.Lerp(OtherText, Color.white, Mathf.Max(chosen, State.Hover));
        _name.color = text;
        _description.color = text;
        _fill.color = Color.Lerp(OtherFill, ChosenFill, chosen);
        _line.color = Faded(Color.Lerp(OtherLine, OtherText, State.Hover), 1f - chosen);
        _chosenLine.color = Faded(ChosenLine, chosen);
        _mark.color = Faded(text, 1f - chosen);
        _chosenMark.color = Faded(ChosenLine, chosen);
        _chosenMark.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1f, chosen);
    }

    private static Color Faded(Color color, float opacity) {
        color.a *= opacity;
        return color;
    }
}
