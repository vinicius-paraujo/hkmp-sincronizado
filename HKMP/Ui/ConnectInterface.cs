using System;
using System.Collections;
using System.Collections.Generic;
using Hkmp.Game.Server;
using Hkmp.Game.Settings;
using System.Linq;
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
    private const float FormWidth = 970f;
    private const float PortWidth = 200f;
    private const float RowGap = 40f;

    private const float CenterX = 1920f / 2f;
    private const float FormLeft = CenterX - FormWidth / 2f;
    private const float FormRight = CenterX + FormWidth / 2f;

    /// <summary>
    /// The width of the port field in the host mode, at the end of its own row.
    /// </summary>
    private const float PortHostWidth = 124f;

    /// <summary>
    /// The width of the feedback, wider than the form so its short messages fit on one line.
    /// </summary>
    private const float FeedbackWidth = 1300f;

    private const float LabelHeight = 30f;
    private const float FieldHeight = 56f;
    private const int TitleFontSize = 64;
    private const int TabFontSize = 36;
    private const int FieldFontSize = 34;
    private const int LabelFontSize = 22;
    private const int SectionFontSize = 30;
    private const int NoteFontSize = 24;
    private const int ActionFontSize = 46;
    private const int FeedbackFontSize = 24;

    /// <summary>
    /// The port offered to a host that never chose one.
    /// </summary>
    private const string DefaultPort = "26950";

    /// <summary>
    /// The time in seconds to hide the feedback text after it appeared.
    /// </summary>
    private const float FeedbackTextHideTime = 10f;

    private static readonly Color Text = new Color32(0xED, 0xE5, 0xED, 0xFF);
    private static readonly Color Amber = new Color32(0xEB, 0xB2, 0x3C, 0xFF);
    private static readonly Color Muted = new Color32(0xFF, 0xFF, 0xFF, 0xA6);
    private static readonly Color Caption = new Color32(0xFF, 0xFF, 0xFF, 0xD0);
    private static readonly Color Line = new Color32(0xED, 0xE5, 0xED, 0xD0);

    private readonly ModSettings _modSettings;
    private readonly ComponentGroup _connectGroup;

    private readonly List<(ITextComponent Text, string Key)> _labels = new List<(ITextComponent, string)>();

    private InputComponent _usernameInput;
    private InputComponent _addressInput;
    private InputComponent _portInput;

    /// <summary>
    /// What only one of the modes shows.
    /// </summary>
    private readonly List<IComponent> _joinOnly = new List<IComponent>();
    private readonly List<IComponent> _hostOnly = new List<IComponent>();

    private Vector2 _portJoin;
    private Vector2 _portHost;
    private Vector2 _feedbackJoinPosition;
    private Vector2 _feedbackHostPosition;
    private TextComponent _portDefault;
    private OptionCardComponent _globalCard;
    private OptionCardComponent _roomCard;
    private SwitchComponent _pvpSwitch;
    private bool _hosting;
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

        _globalCard.SetTexts(ConnectionFeedback.Get("balanceGlobal"), ConnectionFeedback.Get("balanceGlobalText"));
        _roomCard.SetTexts(ConnectionFeedback.Get("balanceRoom"), ConnectionFeedback.Get("balanceRoomText"));
        _pvpSwitch.SetTexts(ConnectionFeedback.Get("on"), ConnectionFeedback.Get("off"));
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
    /// <param name="addonFeedbackKey">The specific addon mismatch message, if one was identified.</param>
    /// <param name="addonFeedbackArguments">Arguments to insert into the addon mismatch message.</param>
    public void OnFailedConnect(
        ConnectionFailedResult result,
        AddonMismatchDiagnostic addonMismatchDiagnostic = null
    ) {
        switch (result.Reason) {
            case ConnectionFailedReason.InvalidAddons when addonMismatchDiagnostic != null:
                ShowFeedbackText(Amber, string.Join(" ", addonMismatchDiagnostic.Sentences.Select(sentence =>
                    string.Format(ConnectionFeedback.Get(sentence.Key), sentence.Arguments))));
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
                } else if (message == ConnectionRejection.ServerFailure) {
                    ShowFeedback(Amber, "serverFailure");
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
    /// Create the connection UI. Both modes share the title, the tabs and the name; joining then asks for the address
    /// and port, and hosting for the options of the server.
    /// </summary>
    private void CreateConnectUi() {
        var title = new TextComponent(_connectGroup, new Vector2(CenterX, 998f), new Vector2(FormWidth, 90f), "", TitleFontSize);
        title.SetFont(FontManager.UITitleFont);
        title.RemoveOutline();
        title.SetColor(Text);
        _labels.Add((title, "title"));

        const float tabsY = 911f;
        _joinMode = ModeButton(CenterX - 138f, tabsY);
        _hostMode = ModeButton(CenterX + 138f, tabsY);
        _joinMode.SetOnPress(() => SetHostMode(false));
        _hostMode.SetOnPress(() => SetHostMode(true));
        _joinUnderline = new ImageComponent(_connectGroup, new Vector2(CenterX - 138f, tabsY - 34f), new Vector2(202f, 2f), FormSprites.Solid);
        _hostUnderline = new ImageComponent(_connectGroup, new Vector2(CenterX + 138f, tabsY - 34f), new Vector2(202f, 2f), FormSprites.Solid);

        const float nameLabelY = 825f;
        Label(CenterX, nameLabelY, FormWidth, "name");
        _usernameInput = new InputComponent(
            _connectGroup,
            new Vector2(CenterX, FieldBelow(nameLabelY)),
            new Vector2(FormWidth, FieldHeight),
            _modSettings.Username,
            "",
            FormSprites.Field,
            FontManager.UIFontRegular,
            FieldFontSize,
            characterLimit: 20,
            onValidateInput: (_, _, addedChar) => char.IsLetterOrDigit(addedChar) ? addedChar : '\0'
        );
        Style(_usernameInput);

        CreateJoinForm();
        CreateHostForm();

        _feedbackText = new TextComponent(
            _connectGroup,
            _feedbackJoinPosition,
            new Vector2(FeedbackWidth, LabelHeight * 2f),
            new Vector2(0.5f, 1f),
            "",
            FeedbackFontSize,
            FontStyle.Normal,
            TextAnchor.UpperCenter
        );
        ((TextComponent) _feedbackText).SetFont(FontManager.UITitleFont);
        ((TextComponent) _feedbackText).RemoveOutline();
        _feedbackText.SetActive(false);

        RefreshLanguage();
    }

    /// <summary>
    /// Creates what only joining shows, and the port field, which hosting shows too.
    /// </summary>
    private void CreateJoinForm() {
        const float labelY = 697f;
        var fieldY = FieldBelow(labelY);
        var addressWidth = FormWidth - PortWidth - RowGap;
        var addressX = FormLeft + addressWidth / 2f;
        var portX = FormRight - PortWidth / 2f;

        _joinOnly.Add(Label(addressX, labelY, addressWidth, "address"));
        _joinOnly.Add(Label(portX, labelY, PortWidth, "port"));

        _addressInput = new IpInputComponent(
            _connectGroup,
            new Vector2(addressX, fieldY),
            new Vector2(addressWidth, FieldHeight),
            _modSettings.ConnectAddress,
            "",
            FormSprites.Field,
            FieldFontSize
        );
        Style(_addressInput);
        _joinOnly.Add(_addressInput);

        var joinPort = _modSettings.ConnectPort;
        _portJoin = new Vector2(portX, fieldY);
        _portInput = new PortInputComponent(
            _connectGroup,
            _portJoin,
            new Vector2(PortWidth, FieldHeight),
            joinPort == -1 ? "" : joinPort.ToString(),
            "",
            FormSprites.Field,
            FieldFontSize
        );
        Style(_portInput);
        _portInput.SetOnChange(_ => ShowPortDefault());

        var actionY = fieldY - FieldHeight / 2f - 79f;
        _connectionButton = ActionButton(CenterX, actionY);
        _connectionButton.SetOnPress(OnConnectButtonPressed);
        _joinOnly.Add(_connectionButton);
        _feedbackJoinPosition = new Vector2(CenterX, actionY - 50f);
    }

    /// <summary>
    /// Creates what only hosting shows: the options of the server, one per row.
    /// </summary>
    private void CreateHostForm() {
        var section = new TextComponent(_connectGroup, new Vector2(CenterX, 678f), new Vector2(FormWidth, 40f), "", SectionFontSize);
        section.SetFont(FontManager.UITitleFont);
        section.RemoveOutline();
        section.SetColor(Text);
        _labels.Add((section, "server"));
        _hostOnly.Add(section);

        const float portY = 610f;
        _hostOnly.Add(Label(CenterX, portY, FormWidth, "port"));
        _portHost = new Vector2(FormRight - PortHostWidth / 2f, portY);
        _portDefault = new TextComponent(
            _connectGroup,
            new Vector2(FormRight - PortHostWidth - 24f - 100f, portY),
            new Vector2(200f, LabelHeight),
            "",
            NoteFontSize,
            FontStyle.Normal,
            TextAnchor.MiddleRight
        );
        _portDefault.RemoveOutline();
        _portDefault.SetColor(Muted);
        _labels.Add((_portDefault, "portDefault"));

        _hostOnly.Add(Label(CenterX, 523f, FormWidth, "balance"));
        const float cardsY = 417f;
        const float cardGap = 22f;
        var cardSize = new Vector2((FormWidth - cardGap) / 2f, 152f);
        _globalCard = new OptionCardComponent(_connectGroup, new Vector2(FormLeft + cardSize.x / 2f, cardsY), cardSize);
        _roomCard = new OptionCardComponent(_connectGroup, new Vector2(FormRight - cardSize.x / 2f, cardsY), cardSize);
        _globalCard.SetOnPress(() => ChooseBalance(false));
        _roomCard.SetOnPress(() => ChooseBalance(true));
        _hostOnly.Add(_globalCard);
        _hostOnly.Add(_roomCard);

        const float pvpY = 285f;
        _hostOnly.Add(Label(CenterX, pvpY, FormWidth, "pvp"));
        var pvpSize = new Vector2(280f, 48f);
        _pvpSwitch = new SwitchComponent(_connectGroup, new Vector2(FormRight - pvpSize.x / 2f, pvpY), pvpSize);
        _pvpSwitch.Toggled += on => _modSettings.ServerSettings.IsPvpEnabled = on;
        _hostOnly.Add(_pvpSwitch);

        const float actionY = 180f;
        _serverButton = ActionButton(CenterX, actionY);
        _serverButton.SetOnPress(OnStartButtonPressed);
        _hostOnly.Add(_serverButton);
        _feedbackHostPosition = new Vector2(CenterX, actionY - 38f);
    }

    private static float FieldBelow(float labelY) => labelY - LabelHeight / 2f - 8f - FieldHeight / 2f;

    /// <summary>
    /// Keeps how the hosted server balances its fights and marks the chosen card.
    /// </summary>
    private void ChooseBalance(bool byRoom) {
        _modSettings.ServerSettings.BalanceFightsByRoom = byRoom;
        _globalCard.SetChosen(!byRoom);
        _roomCard.SetChosen(byRoom);
    }

    private void ShowPortDefault() {
        _portDefault.SetActive(_hosting && _portInput.GetInput() == DefaultPort);
    }

    private ITextComponent Label(float x, float y, float width, string key) {
        var label = new TextComponent(
            _connectGroup,
            new Vector2(x, y),
            new Vector2(width, LabelHeight),
            "",
            LabelFontSize,
            FontStyle.Normal,
            TextAnchor.MiddleLeft
        );
        label.SetFont(FontManager.UITitleFont);
        label.RemoveOutline();
        label.SetColor(Caption);
        _labels.Add((label, key));
        return label;
    }

    private static void Style(InputComponent input) {
        input.SetAlignment(TextAnchor.MiddleLeft);
        input.SetLineColor(Line);
    }

    private ButtonComponent ModeButton(float x, float y) => new ButtonComponent(
        _connectGroup,
        new Vector2(x, y),
        new Vector2(260f, 50f),
        "",
        FormSprites.Clear,
        FontManager.UITitleFont,
        Text,
        TabFontSize
    );

    private ButtonComponent ActionButton(float x, float y) {
        var button = new ButtonComponent(
            _connectGroup,
            new Vector2(x, y),
            new Vector2(700f, 70f),
            "",
            FormSprites.Clear,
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
        _hosting = host;
        _joinMode.SetTextColor(host ? Muted : Text);
        _hostMode.SetTextColor(host ? Text : Muted);
        _joinUnderline.SetActive(!host);
        _hostUnderline.SetActive(host);

        _joinOnly.ForEach(component => component.SetActive(!host));
        _hostOnly.ForEach(component => component.SetActive(host));

        _portInput.SetPosition(host ? _portHost : _portJoin);
        _portInput.SetWidth(host ? PortHostWidth : PortWidth);
        _portInput.SetAlignment(host ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        _feedbackText.SetPosition(host ? _feedbackHostPosition : _feedbackJoinPosition);

        if (host) {
            if (_portInput.GetInput().Length == 0) {
                _portInput.SetInput(DefaultPort);
            }

            // The chat command can have changed them since the last time
            ChooseBalance(_modSettings.ServerSettings.BalanceFightsByRoom);
            _pvpSwitch.SetOn(_modSettings.ServerSettings.IsPvpEnabled);
        }

        ShowPortDefault();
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
        ShowFeedbackText(color, ConnectionFeedback.Get(key), fields);
    }

    private void ShowFeedbackText(Color color, string message, params InputComponent[] fields) {
        ClearFeedback();

        foreach (var field in fields) {
            field.SetLineColor(Amber);
        }

        _feedbackText.SetColor(color);
        _feedbackText.SetText(message);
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
}
