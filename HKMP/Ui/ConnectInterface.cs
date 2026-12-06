using System;
using System.Collections;
using System.Collections.Generic;
using Hkmp.Game.Server;
using Hkmp.Game.Settings;
using Hkmp.Networking;
using Hkmp.Networking.Client;
using Hkmp.Ui.Component;
using Hkmp.Ui.Resources;
using Hkmp.Util;
using UnityEngine;
using Logger = Hkmp.Logging.Logger;

namespace Hkmp.Ui;

/// <summary>
/// Class for creating and managing the connect interface.
/// </summary>
internal class ConnectInterface {
    /// <summary>
    /// The width of the form and the widths of the address and port fields on its row.
    /// </summary>
    private const float FormWidth = 800f;
    private const float PortWidth = 200f;
    private const float RowGap = 40f;

    private const float LabelHeight = 30f;
    private const float FieldHeight = 56f;
    private const int TitleFontSize = 64;
    private const int TabFontSize = 36;
    private const int FieldFontSize = 34;
    private const int LabelFontSize = 22;
    private const int HintFontSize = 30;
    private const int ActionFontSize = 42;
    private const int FeedbackFontSize = 24;
    private const float InputTextInset = 5f;

    /// <summary>
    /// The time in seconds to hide the feedback text after it appeared.
    /// </summary>
    private const float FeedbackTextHideTime = 10f;

    private static readonly Color Text = new Color32(0xED, 0xE5, 0xED, 0xFF);
    private static readonly Color Amber = new Color32(0xEB, 0xB2, 0x3C, 0xFF);
    private static readonly Color Muted = new Color32(0x9A, 0x9A, 0xA6, 0xFF);
    private static readonly Color Caption = new Color32(0xC9, 0xC9, 0xD2, 0xFF);
    private static readonly Color Line = new Color32(0xED, 0xE5, 0xED, 0xD0);

    private readonly ModSettings _modSettings;
    private readonly ComponentGroup _connectGroup;

    private readonly List<(ITextComponent Text, string Key)> _labels = new List<(ITextComponent, string)>();

    private InputComponent _usernameInput;
    private InputComponent _addressInput;
    private InputComponent _portInput;

    private ITextComponent _nameLabel;
    private ITextComponent _addressLabel;
    private ITextComponent _portLabel;
    private Vector2 _portJoin;
    private Vector2 _portHost;
    private float _nameX;
    private float _nameHostX;
    private Vector2 _feedbackJoinPosition;
    private Vector2 _feedbackHostPosition;
    private ITextComponent _hostHint;
    private ButtonComponent _joinMode;
    private ButtonComponent _hostMode;
    private ImageComponent _joinUnderline;
    private ImageComponent _hostUnderline;

    /// <summary>
    /// The connect button, shown in the join mode.
    /// </summary>
    private IButtonComponent _connectionButton;

    /// <summary>
    /// The server host button, shown in the host mode.
    /// </summary>
    private IButtonComponent _serverButton;

    private ITextComponent _feedbackText;
    private Coroutine _feedbackHideCoroutine;
    private bool _connecting;

    /// <summary>
    /// Event that is executed when the connect button is pressed.
    /// </summary>
    public event Action<string, int, string> ConnectButtonPressed;

    /// <summary>
    /// Event that is executed when the start hosting button is pressed.
    /// </summary>
    public event Action<string, int> StartHostButtonPressed;

    public ConnectInterface(
        ModSettings modSettings,
        ComponentGroup connectGroup
    ) {
        _modSettings = modSettings;
        _connectGroup = connectGroup;

        Component.Component.CreateCentered = true;
        CreateConnectUi();
        Component.Component.CreateCentered = false;
        SetHostMode(false);
    }

    /// <summary>
    /// Applies the game's current language, which the player can change while the game runs.
    /// </summary>
    public void RefreshLanguage() {
        foreach (var (text, key) in _labels) {
            text.SetText(ConnectionFeedback.Get(key));
        }

        _joinMode.SetText(ConnectionFeedback.Get("join"));
        _hostMode.SetText(ConnectionFeedback.Get("host"));
        _serverButton.SetText(Action("open"));
        _connectionButton.SetText(Action(_connecting ? "connecting" : "connect"));
    }

    /// <summary>
    /// Callback method for when the client disconnects.
    /// </summary>
    public void OnClientDisconnect() {
        ResetConnectionButton();
        _connectionButton.SetOnPress(OnConnectButtonPressed);
    }

    /// <summary>
    /// Callback method for when the client successfully connects.
    /// </summary>
    public void OnSuccessfulConnect() {
        ShowFeedback(Text, "connected");
        ResetConnectionButton();
    }

    /// <summary>
    /// Callback method for when the client fails to connect.
    /// </summary>
    /// <param name="result">The result of the failed connection.</param>
    public void OnFailedConnect(ConnectionFailedResult result) {
        switch (result.Reason) {
            case ConnectionFailedReason.InvalidAddons:
                ShowFeedback(Amber, "versionMismatch");
                break;
            case ConnectionFailedReason.SocketException:
            case ConnectionFailedReason.IOException:
                ShowFeedback(Amber, "internalError");
                break;
            case ConnectionFailedReason.TimedOut:
                ShowFeedback(Amber, "noResponse", _addressInput, _portInput);
                break;
            case ConnectionFailedReason.Other:
                var message = ((ConnectionFailedMessageResult) result).Message;
                if (message == ConnectionRejection.UsernameInUse) {
                    ShowFeedback(Amber, "nameInUse", _usernameInput);
                } else if (message == ConnectionRejection.IdentityInUse) {
                    ShowFeedback(Amber, "identityInUse");
                } else {
                    // Addons can reject with any text, so it stays in the log and the player gets a translated line
                    Logger.Info($"Connection rejected: {message}");
                    ShowFeedback(Amber, "rejected");
                }

                break;
            default:
                ShowFeedback(Amber, "internalError");
                break;
        }

        ResetConnectionButton();
    }

    /// <summary>
    /// Create the connection UI.
    /// </summary>
    private void CreateConnectUi() {
        var x = 1920f / 2f;
        var line = LineSprites.Field;
        var left = x - FormWidth / 2f;

        // The menu has several backgrounds, some of them bright, so the form brings its own soft shadow
        // ReSharper disable once ObjectCreationAsStatement
        new ImageComponent(_connectGroup, new Vector2(x, 630f), new Vector2(1300f, 1000f), LineSprites.Backing);

        var title = new TextComponent(_connectGroup, new Vector2(x, 930f), new Vector2(FormWidth + 200f, 90f), "", TitleFontSize);
        title.SetFont(FontManager.UITitleFont);
        title.SetColor(Text);
        _labels.Add((title, "title"));

        const float tabsY = 738f;
        _joinMode = ModeButton(x - 150f, tabsY);
        _hostMode = ModeButton(x + 150f, tabsY);
        _joinMode.SetOnPress(() => SetHostMode(false));
        _hostMode.SetOnPress(() => SetHostMode(true));
        _joinUnderline = new ImageComponent(_connectGroup, new Vector2(x - 150f, tabsY - 34f), new Vector2(220f, 2f), LineSprites.Underline);
        _hostUnderline = new ImageComponent(_connectGroup, new Vector2(x + 150f, tabsY - 34f), new Vector2(220f, 2f), LineSprites.Underline);

        // Two rows of fields. Joining asks for the name on the first and the address and port on the second;
        // hosting needs no address, so the port joins the name on the first row.
        const float firstLabelY = 644f;
        const float firstFieldY = firstLabelY - LabelHeight / 2f - 8f - FieldHeight / 2f;
        const float secondLabelY = firstFieldY - FieldHeight / 2f - 26f - LabelHeight / 2f;
        const float secondFieldY = secondLabelY - LabelHeight / 2f - 8f - FieldHeight / 2f;

        var nameHostWidth = FormWidth - PortWidth - RowGap;
        _nameX = x;
        _nameHostX = left + nameHostWidth / 2f;
        _nameLabel = Label(x, firstLabelY, FormWidth, "name");
        _usernameInput = new InputComponent(
            _connectGroup,
            new Vector2(x, firstFieldY),
            new Vector2(FormWidth, FieldHeight),
            _modSettings.Username,
            "",
            line,
            FontManager.UIFontRegular,
            FieldFontSize,
            characterLimit: 20,
            onValidateInput: (_, _, addedChar) => char.IsLetterOrDigit(addedChar) ? addedChar : '\0'
        );
        Style(_usernameInput);

        var addressWidth = FormWidth - PortWidth - RowGap;
        var addressX = left + addressWidth / 2f;
        var portX = x + FormWidth / 2f - PortWidth / 2f;
        _portJoin = new Vector2(portX, secondFieldY);
        _portHost = new Vector2(portX, firstFieldY);

        _addressLabel = Label(addressX, secondLabelY, addressWidth, "address");
        _portLabel = Label(portX, secondLabelY, PortWidth, "port");

        _addressInput = new IpInputComponent(
            _connectGroup,
            new Vector2(addressX, secondFieldY),
            new Vector2(addressWidth, FieldHeight),
            _modSettings.ConnectAddress,
            "",
            line,
            FieldFontSize
        );
        Style(_addressInput);

        var joinPort = _modSettings.ConnectPort;
        _portInput = new PortInputComponent(
            _connectGroup,
            _portJoin,
            new Vector2(PortWidth, FieldHeight),
            joinPort == -1 ? "" : joinPort.ToString(),
            "",
            line,
            FieldFontSize
        );
        Style(_portInput);

        var hintY = firstFieldY - FieldHeight / 2f - 22f - LabelHeight / 2f;
        _hostHint = new TextComponent(
            _connectGroup,
            new Vector2(x, hintY),
            new Vector2(FormWidth, LabelHeight + 6f),
            "",
            HintFontSize,
            FontStyle.Italic,
            TextAnchor.MiddleCenter
        );
        _hostHint.SetColor(Caption);
        _labels.Add((_hostHint, "hostHint"));

        var joinActionY = secondFieldY - FieldHeight / 2f - 44f - 35f;
        var hostActionY = hintY - LabelHeight / 2f - 36f - 35f;
        _connectionButton = ActionButton(x, joinActionY);
        _connectionButton.SetOnPress(OnConnectButtonPressed);
        _serverButton = ActionButton(x, hostActionY);
        _serverButton.SetOnPress(OnStartButtonPressed);

        _feedbackJoinPosition = new Vector2(x, joinActionY - 50f);
        _feedbackHostPosition = new Vector2(x, hostActionY - 50f);
        _feedbackText = new TextComponent(
            _connectGroup,
            _feedbackJoinPosition,
            new Vector2(FormWidth, LabelHeight * 2f),
            new Vector2(0.5f, 1f),
            "",
            FeedbackFontSize,
            FontStyle.Normal,
            TextAnchor.UpperCenter
        );
        ((TextComponent) _feedbackText).SetFont(FontManager.UITitleFont);
        _feedbackText.SetActive(false);

        RefreshLanguage();
    }

    private ITextComponent Label(float x, float y, float width, string key) {
        var label = new TextComponent(
            _connectGroup,
            new Vector2(x + InputTextInset, y),
            new Vector2(width - InputTextInset, LabelHeight),
            "",
            LabelFontSize,
            FontStyle.Normal,
            TextAnchor.MiddleLeft
        );
        label.SetFont(FontManager.UITitleFont);
        label.SetColor(Caption);
        _labels.Add((label, key));
        return label;
    }

    private static void Style(InputComponent input) {
        input.SetLeftAligned();
        input.SetLineColor(Line);
    }

    private ButtonComponent ModeButton(float x, float y) => new ButtonComponent(
        _connectGroup,
        new Vector2(x, y),
        new Vector2(260f, 50f),
        "",
        LineSprites.Clear,
        FontManager.UITitleFont,
        Text,
        TabFontSize
    );

    private ButtonComponent ActionButton(float x, float y) {
        var button = new ButtonComponent(
            _connectGroup,
            new Vector2(x, y),
            new Vector2(FormWidth - 200f, 70f),
            "",
            LineSprites.Clear,
            FontManager.UITitleFont,
            Text,
            ActionFontSize
        );
        button.AddGameCursors();
        return button;
    }

    private static string Action(string key) => ConnectionFeedback.Get(key);

    /// <summary>
    /// Shows only what the selected mode needs. Hosting shares the name and port fields with joining.
    /// </summary>
    private void SetHostMode(bool host) {
        _joinMode.SetTextColor(host ? Muted : Text);
        _hostMode.SetTextColor(host ? Text : Muted);
        _joinUnderline.SetActive(!host);
        _hostUnderline.SetActive(host);

        var nameX = host ? _nameHostX : _nameX;
        _usernameInput.SetWidth(host ? FormWidth - PortWidth - RowGap : FormWidth);
        _usernameInput.SetPosition(new Vector2(nameX, _usernameInput.GetPosition().y));
        var port = host ? _portHost : _portJoin;
        _portInput.SetPosition(port);
        _portLabel.SetPosition(new Vector2(port.x + InputTextInset, (host ? _nameLabel : _addressLabel).GetPosition().y));
        _feedbackText.SetPosition(host ? _feedbackHostPosition : _feedbackJoinPosition);

        _addressLabel.SetActive(!host);
        _addressInput.SetActive(!host);
        _hostHint.SetActive(host);
        _connectionButton.SetActive(!host);
        _serverButton.SetActive(host);
        ClearFeedback();
    }

    private void ResetConnectionButton() {
        _connecting = false;
        _connectionButton.SetText(Action("connect"));
        _connectionButton.SetInteractable(true);
    }

    /// <summary>
    /// Callback method for when the connect button is pressed.
    /// </summary>
    private void OnConnectButtonPressed() {
        var address = _addressInput.GetInput();

        if (address.Length == 0) {
            ShowFeedback(Amber, "addressMissing", _addressInput);
            return;
        }

        var portString = _portInput.GetInput();

        var parsedPort = int.TryParse(portString, out var port);
        if (!parsedPort || port == 0) {
            ShowFeedback(Amber, "portInvalid", _portInput);
            return;
        }

        Logger.Debug($"Connect button pressed, address: {address}:{port}");

        if (!ValidateUsername(out var username)) {
            return;
        }

        // Input values were valid, so we can store them in the settings
        Logger.Debug($"Saving join address {address} in global settings");
        Logger.Debug($"Saving join port {port} in global settings");
        Logger.Debug($"Saving join username {username} in global settings");
        _modSettings.ConnectAddress = address;
        _modSettings.ConnectPort = port;
        _modSettings.Username = username;

        ClearFeedback();

        // Disable the connect button while we are trying to establish a connection
        _connecting = true;
        _connectionButton.SetText(Action("connecting"));
        _connectionButton.SetInteractable(false);

        ConnectButtonPressed?.Invoke(address, port, username);
    }

    /// <summary>
    /// Callback method for when the start hosting button is pressed.
    /// </summary>
    private void OnStartButtonPressed() {
        var portString = _portInput.GetInput();

        var parsedPort = int.TryParse(portString, out var port);
        if (!parsedPort || port == 0) {
            ShowFeedback(Amber, "portInvalid", _portInput);
            return;
        }

        if (!ValidateUsername(out var username)) {
            return;
        }

        ClearFeedback();

        // Start the server in networkManager
        StartHostButtonPressed?.Invoke(username, port);
    }

    /// <summary>
    /// Shows why hosting ended, in the host mode, so the player can host again from where it is; a reason about the
    /// port marks the port field.
    /// </summary>
    /// <param name="key">The text of the reason.</param>
    internal void ShowHostingFailure(string key) {
        SetHostMode(true);
        if (key.StartsWith("hostPort")) {
            ShowFeedback(Amber, key, _portInput);
        } else {
            ShowFeedback(Amber, key);
        }
    }

    /// <summary>
    /// Shows a translated message and marks the fields it refers to.
    /// </summary>
    private void ShowFeedback(Color color, string key, params InputComponent[] fields) {
        ClearFeedback();

        foreach (var field in fields) {
            field.SetLineColor(Amber);
        }

        _feedbackText.SetColor(color);
        _feedbackText.SetText(ConnectionFeedback.Get(key));
        _feedbackText.SetActive(true);

        _feedbackHideCoroutine = MonoBehaviourUtil.Instance.StartCoroutine(WaitHideFeedbackText());
    }

    private void ClearFeedback() {
        if (_feedbackHideCoroutine != null) {
            MonoBehaviourUtil.Instance.StopCoroutine(_feedbackHideCoroutine);
            _feedbackHideCoroutine = null;
        }

        _feedbackText.SetActive(false);
        _usernameInput.SetLineColor(Line);
        _addressInput.SetLineColor(Line);
        _portInput.SetLineColor(Line);
    }

    /// <summary>
    /// Coroutine for hiding the feedback text after a delay.
    /// </summary>
    /// <returns>An enumerator for the coroutine.</returns>
    private IEnumerator WaitHideFeedbackText() {
        yield return new WaitForSeconds(FeedbackTextHideTime);

        _feedbackHideCoroutine = null;
        ClearFeedback();
    }

    private bool ValidateUsername(out string username) {
        username = _usernameInput.GetInput();

        if (username.Length == 0) {
            ShowFeedback(Amber, "nameMissing", _usernameInput);
            return false;
        }

        if (username.Length > ServerManager.UsernameMaxLength) {
            ShowFeedback(Amber, "nameTooLong", _usernameInput);
            return false;
        }

        return true;
    }

    /// <summary>
    /// Sprites of the form, drawn here because they are plain shapes that take their color from the image.
    /// </summary>
    private static class LineSprites {
        public static readonly MultiStateSprite Field = States(Draw(true));
        public static readonly MultiStateSprite Clear = States(Draw(false));
        public static readonly Sprite Underline = FadedLine();
        public static readonly Sprite Backing = Feathered();

        // A wide shadow with no visible edge, so the backing reads as part of the scene and not as a box.
        private static Sprite Feathered() {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            for (var px = 0; px < size; px++) {
                for (var py = 0; py < size; py++) {
                    var dx = (px + 0.5f) / size * 2f - 1f;
                    var dy = (py + 0.5f) / size * 2f - 1f;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var alpha = 0.9f * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1f, distance));
                    texture.SetPixel(px, py, new Color(0.015f, 0.02f, 0.03f, alpha));
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one / 2f);
        }

        private static MultiStateSprite States(Sprite sprite) => new MultiStateSprite {
            Neutral = sprite, Hover = sprite, Active = sprite, Disabled = sprite
        };

        private static Sprite Draw(bool bottomLine) {
            var texture = new Texture2D(8, 8, TextureFormat.ARGB32, false);
            for (var px = 0; px < 8; px++) {
                for (var py = 0; py < 8; py++) {
                    texture.SetPixel(px, py, bottomLine && py < 2 ? Color.white : Color.clear);
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one / 2f, 100f, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        }

        // A white line that fades out at both ends, as under the game's selected tab.
        private static Sprite FadedLine() {
            const int width = 128;
            var texture = new Texture2D(width, 1, TextureFormat.ARGB32, false);
            for (var px = 0; px < width; px++) {
                var t = (px + 0.5f) / width;
                texture.SetPixel(px, 0, new Color(1f, 1f, 1f, Mathf.Sin(t * Mathf.PI)));
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, 1), Vector2.one / 2f);
        }
    }
}
