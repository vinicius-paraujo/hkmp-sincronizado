using System;
using System.Collections;
using System.Collections.Generic;
using GlobalEnums;
using Hkmp.Api.Client;
using Hkmp.Game.Client.Hosting;
using Hkmp.Game.Settings;
using Hkmp.Networking.Client;
using Hkmp.Ui.Chat;
using Hkmp.Util;
using Modding;
using Modding.Menu;
using Modding.Menu.Config;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Logger = Hkmp.Logging.Logger;
using Object = UnityEngine.Object;

namespace Hkmp.Ui;

/// <inheritdoc />
internal class UiManager : IUiManager {
    #region Internal UI manager variables and properties

    /// <summary>
    /// The font size of header text.
    /// </summary>
    public const int HeaderFontSize = 34;

    /// <summary>
    /// The font size of normal text.
    /// </summary>
    public const int NormalFontSize = 24;

    /// <summary>
    /// The font size of the chat text.
    /// </summary>
    public const int ChatFontSize = 22;

    /// <summary>
    /// The font size of sub text.
    /// </summary>
    public const int SubTextFontSize = 22;
    
    /// <summary>
    /// The address to connect to the local device.
    /// </summary>
    internal const string LocalhostAddress = "127.0.0.1";

    /// <summary>
    /// Expression for the GameManager instance.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    private static GameManager GM => GameManager.instance;
    
    /// <summary>
    /// Expression for the UIManager instance.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    private static UIManager UM => UIManager.instance;
    
    /// <summary>
    /// Expression for the InputHandler instance.
    /// </summary>
    // ReSharper disable once InconsistentNaming
    private static InputHandler IH => InputHandler.Instance;

    /// <summary>
    /// The global GameObject in which all UI is created.
    /// </summary>
    internal static GameObject UiGameObject;

    /// <summary>
    /// The chat box instance.
    /// </summary>
    internal static ChatBox InternalChatBox;
    
    /// <summary>
    /// Event that is fired when the player chose a save to host with. The save is not loaded yet; the request
    /// carries the action that loads it.
    /// </summary>
    public event Action<HostingRequest> HostRequestedEvent;

    /// <summary>
    /// Event that is fired when the player leaves the game, which ends any hosting.
    /// </summary>
    public event Action RequestServerStopHostEvent;

    /// <summary>
    /// The name and port of a hosting whose save selection is open, or null.
    /// </summary>
    private (string Username, int Port)? _pendingHost;

    /// <summary>
    /// Event that is fired when a connection is requested with the given username, IP, port and whether it was a
    /// connection from hosting.
    /// </summary>
    public event Action<string, int, string, bool> RequestClientConnectEvent;

    /// <summary>
    /// Event that is fired when a disconnect is requested.
    /// </summary>
    public event Action RequestClientDisconnectEvent;

    /// <summary>
    /// The mod settings for HKMP.
    /// </summary>
    private readonly ModSettings _modSettings;

    /// <summary>
    /// The net client to check if we are connected to a server or not.
    /// </summary>
    private readonly NetClient _netClient;

    /// <summary>
    /// The connect interface.
    /// </summary>
    private ConnectInterface _connectInterface;

    /// <summary>
    /// The menu screen for the connection UI.
    /// </summary>
    private MenuScreen _connectMenu;
    
    /// <summary>
    /// The list of players shown while the quick map is held.
    /// </summary>
    private PlayerListInterface _playerList;

    /// <summary>
    /// Returns the rows of the player list; set by the client manager.
    /// </summary>
    public Func<List<(string Name, int? Ping)>> PlayerListSource { get; set; }
    
    /// <summary>
    /// The group that controls the connection UI.
    /// </summary>
    private ComponentGroup _connectGroup;

    /// <summary>
    /// List of event trigger entries for the original back triggers for the save selection screen. These triggers are
    /// stored when they are override to get back to our connection menu.
    /// </summary>
    private List<EventTrigger.Entry> _originalBackTriggers;

    /// <summary>
    /// The event trigger of the back button on the save selection screen whose triggers were overridden, or null if
    /// they are the game's own.
    /// </summary>
    private EventTrigger _overriddenBackTrigger;

    /// <summary>
    /// The save slot selection opened from the multiplayer menu.
    /// </summary>
    private readonly SaveSlotSelection _saveSlotSelection = new();

    #endregion

    #region IUiManager properties

    /// <inheritdoc />
    public IChatBox ChatBox => InternalChatBox;

    #endregion

    public UiManager(ModSettings modSettings, NetClient netClient) {
        _modSettings = modSettings;
        _netClient = netClient;
    }
    
    /// <summary>
    /// Initialize the UI manager by creating UI and register various hooks.
    /// </summary>
    public void Initialize() {
        // First we create a gameObject that will hold all other objects of the UI
        UiGameObject = new GameObject();

        // Create event system object
        var eventSystemObj = new GameObject("EventSystem");

        var eventSystem = eventSystemObj.AddComponent<EventSystem>();
        eventSystem.sendNavigationEvents = true;
        eventSystem.pixelDragThreshold = 10;

        eventSystemObj.AddComponent<StandaloneInputModule>();

        Object.DontDestroyOnLoad(eventSystemObj);

        // Make sure that our UI is an overlay on the screen
        UiGameObject.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

        // Also scale the UI with the screen size
        var canvasScaler = UiGameObject.AddComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        UiGameObject.AddComponent<GraphicRaycaster>();

        Object.DontDestroyOnLoad(UiGameObject);

        var uiGroup = new ComponentGroup();

        _connectGroup = new ComponentGroup(false);

        _connectInterface = new ConnectInterface(
            _modSettings,
            _connectGroup
        );

        var inGameGroup = new ComponentGroup(parent: uiGroup);

        var infoBoxGroup = new ComponentGroup(parent: inGameGroup);

        InternalChatBox = new ChatBox(infoBoxGroup, _modSettings);

        _playerList = new PlayerListInterface(
            new ComponentGroup(parent: inGameGroup),
            _modSettings,
            _netClient
        ) {
            Source = () => PlayerListSource?.Invoke()
        };

        // Register callbacks to make sure the UI is hidden and shown at correct times
        On.UIManager.SetState += (orig, self, state) => {
            orig(self, state);

            if (state == UIState.PAUSED) {
                inGameGroup.SetActive(false);
            } else {
                // Only show chat box UI in gameplay scenes
                if (!SceneUtil.IsNonGameplayScene(SceneUtil.GetCurrentSceneName())) {
                    inGameGroup.SetActive(true);
                }
            }
        };
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (_, newScene) => {
            var isNonGamePlayScene = SceneUtil.IsNonGameplayScene(newScene.name);
            
            eventSystem.enabled = !isNonGamePlayScene;
            inGameGroup.SetActive(!isNonGamePlayScene);
        };

        ModHooks.LanguageGetHook += (key, sheet, orig) => {
            if (key == "StartMultiplayerBtn" && sheet == "MainMenu") {
                return ConnectionFeedback.Get("menuButton");
            }
            
            if (key == "MODAL_PROGRESS" && sheet == "MainMenu" && _netClient.IsConnected) {
                return "You will be disconnected";
            }

            return orig;
        };
        
        On.UIManager.UIGoToMainMenu += (orig, self) => {
            // Cancelling the save selection screen (escape or the controller's back button) goes straight to the
            // main menu without passing through its back button, so the selection has to end here as well
            EndSaveSlotSelection(false);

            orig(self);

            TryAddMultiplayerScreen();
        };
        
        TryAddMultiplayerScreen();

        // The chosen save is only loaded once the server is open and the local client connected, so the
        // selection hands the loading over instead of letting the game start it.
        _connectInterface.StartHostButtonPressed += (username, port) => {
            _pendingHost = (username, port);
            OpenSaveSlotSelection(saveSelected => {
                if (!saveSelected) {
                    _pendingHost = null;
                }
            });
        };

        _connectInterface.ConnectButtonPressed += (address, port, username) => {
            RequestClientConnectEvent?.Invoke(address, port, username, false);
        };

        // Hosting learns that the player leaves before the local client disconnects, so the disconnect is not taken
        // for a failure.
        On.UIManager.ReturnToMainMenu += (orig, self) => {
            RequestServerStopHostEvent?.Invoke();
            RequestClientDisconnectEvent?.Invoke();

            return orig(self);
        };

        // Hook to make sure that after game completion cutscenes we do not head to the main menu, but stay hosting/
        // connected to the server. Otherwise, if the host would go to the main menu, every other player would be
        // disconnected
        On.CutsceneHelper.DoSceneLoad += (orig, self) => {
            if (!_netClient.IsConnected) {
                orig(self);
                return;
            }

            var sceneName = self.gameObject.scene.name;
            
            Logger.Debug($"DoSceneLoad of CutsceneHelper for next scene type: {self.nextSceneType}, scene name: {sceneName}");

            var toMainMenu = self.nextSceneType.Equals(CutsceneHelper.NextScene.MainMenu) 
                             || self.nextSceneType.Equals(CutsceneHelper.NextScene.MainMenuNoSave);
            if (self.nextSceneType.Equals(CutsceneHelper.NextScene.PermaDeathUnlock)) {
                toMainMenu |= GM.GetStatusRecordInt("RecPermadeathMode") != 0;
            }

            if (toMainMenu) {
                if (PlayerData.instance.GetInt("permadeathMode") != 0) {
                    // We are running Steel Soul mode, so we disconnect and go to main menu instead of reloading to
                    // the last save point
                    Logger.Debug("  NextSceneType is main menu, disconnecting because of Steel Soul");
                    
                    RequestServerStopHostEvent?.Invoke();
                    RequestClientDisconnectEvent?.Invoke();

                    orig(self);
                    return;
                }
                
                Logger.Debug("  NextSceneType is main menu, transitioning to last save point instead");
                
                GameManager.instance.ContinueGame();
                return;
            }

            orig(self);
        };
    }
    
    /// <summary>
    /// Enter the game with the current PlayerData from the multiplayer menu. This assumes that the PlayerData
    /// instance is populated with values already.
    /// </summary>
    public void EnterGameFromMultiplayerMenu(bool newGame) {
        IH.StopUIInput();

        _connectGroup.SetActive(false);

        UM.uiAudioPlayer.PlayStartGame();
        if (MenuStyles.Instance) {
            MenuStyles.Instance.StopAudio();
        }

        if (newGame) {
            Logger.Debug("Entering game from MP menu for new game");
            GM.StartCoroutine(GM.RunStartNewGame());
        } else {
            Logger.Debug("Entering game from MP menu for a continued game");
            GM.ContinueGame();
        }
    }
    
    /// <summary>
    /// Return to the main menu from in-game. Used whenever the player disconnects from the current server.
    /// </summary>
    public void ReturnToMainMenuFromGame() {
        IH.StopUIInput();
        
        UM.StartCoroutine(GM.ReturnToMainMenu(
            GameManager.ReturnToMainMenuSaveModes.DontSave,
            _ => {
                IH.StartUIInput();
                UM.returnMainMenuPrompt.HighlightDefault();
            }
        ));
    }

    /// <summary>
    /// Open the save slot selection screen (from the multiplayer connect menu) and execute the given callback when
    /// a save is selected.
    /// </summary>
    /// <param name="callback">The action to execute when save slot selection is finished. The boolean parameter
    /// indicates whether a save slot is selected (true) or the back button was pressed (false). Can be null, in which
    /// case no callback is executed.</param>
    public void OpenSaveSlotSelection(Action<bool> callback = null) {
        // A second press while the screen is opening would otherwise run the hosting twice
        if (!_saveSlotSelection.Open(callback)) {
            Logger.Debug("Save slot selection already open, ignoring");
            return;
        }

        On.GameManager.StartNewGame += OnStartNewGame;
        On.GameManager.ContinueGame += OnContinueGame;

        UM.StartCoroutine(GoToSaveMenu());
    }

    /// <summary>
    /// Ends the open save slot selection, if any: removes its hooks, gives the back button its own triggers back and
    /// runs its callback.
    /// </summary>
    /// <param name="saveSelected">Whether a save was selected.</param>
    private void EndSaveSlotSelection(bool saveSelected) {
        if (!_saveSlotSelection.IsOpen) {
            return;
        }

        On.GameManager.StartNewGame -= OnStartNewGame;
        On.GameManager.ContinueGame -= OnContinueGame;

        if (_overriddenBackTrigger) {
            _overriddenBackTrigger.triggers = _originalBackTriggers;
        }
        _overriddenBackTrigger = null;
        _originalBackTriggers = null;

        _saveSlotSelection.End(saveSelected);
    }

    /// <summary>
    /// Callback method for when a new game is started. This is used to check when to start a hosted server from
    /// the save menu.
    /// </summary>
    private void OnStartNewGame(On.GameManager.orig_StartNewGame orig, GameManager self, bool permaDeathMode, bool bossRushMode) {
        if (HandOverToHosting(true, () => orig(self, permaDeathMode, bossRushMode))) {
            return;
        }

        orig(self, permaDeathMode, bossRushMode);
        EndSaveSlotSelection(true);
    }

    /// <summary>
    /// Callback method for when a save file is continued. This is used to check when to start a hosted server from
    /// the save menu.
    /// </summary>
    private void OnContinueGame(On.GameManager.orig_ContinueGame orig, GameManager self) {
        if (HandOverToHosting(false, () => orig(self))) {
            return;
        }

        orig(self);
        EndSaveSlotSelection(true);
    }

    /// <summary>
    /// Hands the chosen save to hosting instead of loading it, when the selection was opened to host.
    /// </summary>
    /// <param name="newGame">Whether the chosen save is a new game.</param>
    /// <param name="loadSave">Loads the chosen save.</param>
    /// <returns>Whether the save was handed over; if not, the game loads it as usual.</returns>
    private bool HandOverToHosting(bool newGame, Action loadSave) {
        if (_pendingHost is not { } host) {
            return false;
        }

        _pendingHost = null;
        EndSaveSlotSelection(true);
        HostRequestedEvent?.Invoke(new HostingRequest(host.Port, host.Username, newGame, loadSave));
        return true;
    }

    /// <summary>
    /// Brings the player back to the multiplayer menu after hosting ended, leaving the game first if it had
    /// loaded, and shows the reason.
    /// </summary>
    /// <param name="feedbackKey">The text that tells why hosting ended.</param>
    /// <param name="fromGame">Whether the game had loaded.</param>
    public void ReturnToMultiplayerMenu(string feedbackKey, bool fromGame) {
        // The reason is shown once the menu is up, so it stays on screen for its full time.
        IEnumerator ShowReasonInMenu() {
            yield return GoToMultiplayerMenu();
            _connectInterface.ShowHostingFailure(feedbackKey);
        }

        void ShowReason() {
            UM.StartCoroutine(ShowReasonInMenu());
        }

        if (!fromGame) {
            ShowReason();
            return;
        }

        IH.StopUIInput();
        UM.StartCoroutine(GM.ReturnToMainMenu(
            GameManager.ReturnToMainMenuSaveModes.DontSave,
            _ => {
                IH.StartUIInput();
                ShowReason();
            }
        ));
    }

    /// <summary>
    /// Try to add the "Start Multiplayer" button and multiplayer menu screen to the main menu. Will not add the button
    /// or screen if they already exist.
    /// </summary>
    private void TryAddMultiplayerScreen() {
        var btnParent = UM.mainMenuButtons.gameObject;
        if (!btnParent) {
            return;
        }

        var startMultiBtn = btnParent.FindGameObjectInChildren("StartMultiplayerButton");
        if (startMultiBtn) {
            FixMultiplayerButtonNavigation(startMultiBtn);
            
            return;
        }

        var startGameBtn = UM.mainMenuButtons.startButton.gameObject;
        if (!startGameBtn) {
            return;
        }

        startMultiBtn = Object.Instantiate(startGameBtn, btnParent.transform);
        if (!startMultiBtn) {
            return;
        }

        startMultiBtn.name = "StartMultiplayerButton";
        startMultiBtn.transform.SetSiblingIndex(1);

        var autoLocalize = startMultiBtn.GetComponent<AutoLocalizeTextUI>();
        autoLocalize.textKey = "StartMultiplayerBtn";
        autoLocalize.RefreshTextFromLocalization();

        var eventTrigger = startMultiBtn.GetComponent<EventTrigger>();
        eventTrigger.triggers.Clear();
        
        ChangeBtnTriggers(eventTrigger, () => UM.StartCoroutine(GoToMultiplayerMenu()));
        
        // Fix navigation now and when the IH can accept input again
        FixMultiplayerButtonNavigation(startMultiBtn);
        
        UM.StartCoroutine(WaitForInput());
        IEnumerator WaitForInput() {
            yield return new WaitUntil(() => IH.acceptingInput);
            
            FixMultiplayerButtonNavigation(startMultiBtn);   
        }
        
        MenuButton backButton = null;
        _connectMenu = MenuUtils.CreateMenuBuilder("HKMP").AddControls(
            new SingleContentLayout(
                new AnchoredPosition(
                    new Vector2(0.5f, 0.5f), 
                    new Vector2(0.5f, 0.5f), 
                    new Vector2(0.0f, -151f)
                )
            ),
            c => {
                Action<MenuSelectable> returnAction = _ => {
                    UM.StartCoroutine(UM.HideCurrentMenu());
                    UM.UIGoToMainMenu();
                    
                    _connectGroup.SetActive(false);
                };
                c.AddMenuButton("BackButton", new MenuButtonConfig {
                    Label = Language.Language.Get("NAV_BACK", "MainMenu"),
                    CancelAction = returnAction,
                    SubmitAction = returnAction,
                    Proceed = true
                }, out backButton);
            }
        ).Build();
        QuietBackButton.Attach(backButton);

        // The title stands alone on this screen, without the ornament of the game's menus
        ((UnityEngine.Component) typeof(MenuScreen).GetField("topFleur").GetValue(_connectMenu)).gameObject.SetActive(false);

        // A shade behind both the form and the Back button keeps them readable on the brighter menu backgrounds
        var shade = new GameObject("Shade", typeof(RectTransform), typeof(Image));
        var shadeRect = (RectTransform) shade.transform;
        shadeRect.SetParent(_connectMenu.transform, false);
        shadeRect.SetAsFirstSibling();
        // The menu screen is narrower than wide windows, so the shade reaches far past it to cover any aspect ratio
        shadeRect.anchorMin = shadeRect.anchorMax = new Vector2(0.5f, 0.5f);
        shadeRect.sizeDelta = new Vector2(10000f, 10000f);
        var shadeImage = shade.GetComponent<Image>();
        shadeImage.color = new Color(0f, 0f, 0f, 0.4f);
        shadeImage.raycastTarget = false;
    }
    
    /// <summary>
    /// Fix the navigation for the multiplayer button that is added to the main menu.
    /// </summary>
    /// <param name="multiBtnObject">The game object for the multiplayer button.</param>
    private void FixMultiplayerButtonNavigation(GameObject multiBtnObject) {
        // Fix navigation for buttons
        var startMultiBtnMenuBtn = multiBtnObject.GetComponent<MenuButton>();
        if (startMultiBtnMenuBtn) {
            var nav = UM.mainMenuButtons.startButton.navigation;
            nav.selectOnDown = startMultiBtnMenuBtn;
            UM.mainMenuButtons.startButton.navigation = nav;

            nav = UM.mainMenuButtons.optionsButton.navigation;
            nav.selectOnUp = startMultiBtnMenuBtn;
            UM.mainMenuButtons.optionsButton.navigation = nav;

            nav = startMultiBtnMenuBtn.navigation;
            nav.selectOnUp = UM.mainMenuButtons.startButton;
            startMultiBtnMenuBtn.navigation = nav;
        }
    }

    /// <summary>
    /// Coroutine to go to the multiplayer menu of the main menu. 
    /// </summary>
    private IEnumerator GoToMultiplayerMenu() {
        IH.StopUIInput();

        if (UM.menuState == MainMenuState.MAIN_MENU) {
            UM.StartCoroutine(ReflectionHelper.CallMethod<UIManager, IEnumerator>(UM, "FadeOutSprite", UM.gameTitle));
            UM.subtitleFSM.SendEvent("FADE OUT");
            yield return UM.StartCoroutine(UM.FadeOutCanvasGroup(UM.mainMenuScreen));
        } else if (UM.menuState == MainMenuState.SAVE_PROFILES) {
            yield return UM.StartCoroutine(UM.HideSaveProfileMenu());
        }
        
        IH.StartUIInput();

        yield return UM.StartCoroutine(UM.ShowMenu(_connectMenu));

        UM.currentDynamicMenu = _connectMenu;
        UM.menuState = MainMenuState.DYNAMIC_MENU;

        foreach (var text in _connectMenu.GetComponentsInChildren<UnityEngine.UI.Text>(true)) {
            // The form draws the title above its backing, which would otherwise dim this one
            if (text.text == "HKMP") {
                text.text = "";
            }
        }

        _connectInterface.RefreshLanguage();
        _connectGroup.SetActive(true);
    }

    /// <summary>
    /// Coroutine to go to the saves menu from the multiplayer menu. Used whenever the user selects to host a server.
    /// </summary>
    private IEnumerator GoToSaveMenu() {
        _connectGroup.SetActive(false);

        yield return UM.HideCurrentMenu();
        yield return UM.GoToProfileMenu();
        
        var saveProfilesBackBtn = UM.saveProfileControls.gameObject.FindGameObjectInChildren("BackButton");
        if (!saveProfilesBackBtn) {
            Logger.Info("saveProfilesBackBtn is null");
            yield break;
        }

        // The selection may have ended while the screen was still opening
        if (!_saveSlotSelection.IsOpen) {
            yield break;
        }

        var eventTrigger = saveProfilesBackBtn.GetComponent<EventTrigger>();
        _originalBackTriggers = eventTrigger.triggers;
        _overriddenBackTrigger = eventTrigger;

        eventTrigger.triggers = [];
        ChangeBtnTriggers(eventTrigger, () => {
            EndSaveSlotSelection(false);

            UM.StartCoroutine(GoToMultiplayerMenu());
        });
    }

    /// <summary>
    /// Change the triggers on a button with the given event trigger.
    /// </summary>
    /// <param name="eventTrigger">The event trigger of the button to change.</param>
    /// <param name="action">The action that should be executed whenever the button is triggered.</param>
    private void ChangeBtnTriggers(EventTrigger eventTrigger, Action action) {
        var entry = new EventTrigger.Entry {
            eventID = EventTriggerType.Submit
        };
        entry.callback.AddListener(_ => action.Invoke());
        eventTrigger.triggers.Add(entry);
        
        var entry2 = new EventTrigger.Entry {
            eventID = EventTriggerType.PointerClick
        };
        entry2.callback.AddListener(_ => action.Invoke());
        eventTrigger.triggers.Add(entry2);
    }
    
    #region Internal UI manager methods

    /// <summary>
    /// Callback method for when the client successfully connects.
    /// </summary>
    public void OnSuccessfulConnect() {
        _connectInterface.OnSuccessfulConnect();
    }

    /// <summary>
    /// Callback method for when the client fails to connect.
    /// </summary>
    /// <param name="result">The result of the failed connection.</param>
    /// <param name="addonFeedbackKey">The specific addon mismatch message, if one was identified.</param>
    /// <param name="addonFeedbackArguments">Arguments to insert into the addon mismatch message.</param>
    public void OnFailedConnect(
        ConnectionFailedResult result,
        string addonFeedbackKey = null,
        string[] addonFeedbackArguments = null
    ) {
        _connectInterface.OnFailedConnect(result, addonFeedbackKey, addonFeedbackArguments);
    }

    /// <summary>
    /// Callback method for when the client disconnects.
    /// </summary>
    public void OnClientDisconnect() {
        _connectInterface.OnClientDisconnect();
    }

    #endregion

    #region IUiManager methods

    /// <inheritdoc />
    public void DisableTeamSelection() {
    }

    /// <inheritdoc />
    public void EnableTeamSelection() {
    }

    /// <inheritdoc />
    public void DisableSkinSelection() {
        // SettingsInterface.OnAddonSetSkinSelection(false);
    }

    /// <inheritdoc />
    public void EnableSkinSelection() {
        // SettingsInterface.OnAddonSetSkinSelection(true);
    }

    #endregion
}
