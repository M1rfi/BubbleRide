using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace BubbleRide.Gameplay
{
    public enum BubbleMenuScreen { Driving, Main, Pause, Complete, Settings }
    [Serializable] public sealed class BubbleMenuMissionCard
    {
        public BubbleMissionDefinition mission;
        public Image photo, icon;
        public TMP_Text title, status;
    }
    // Menus observe the same versioned completion records as the mission HUD.
    public sealed class BubbleGameMenus : MonoBehaviour
    {
        public const string CityScenePath = "Assets/Scenes/_BubbleCityGame.unity";
        public bool standaloneMenu;
        private static bool enteringFromMenu;
        public BubbleMissionRunner runner;
        public BubbleHudView hud;
        public BubbleOperatorPause legacyPause;
        public GameObject main, pause, complete, settings;
        public Button enterButton, resumeButton, freeButton, settingsBack;
        public TMP_Text mainProgress, pauseProgress, completeProgress, volumeLabel;
        public Slider volume, effectsSlider;
        public TMP_Text effectsLabel;
        public BubbleMenuMissionCard[] pauseCards, completeCards;
        public MonoBehaviour[] drivingInputs;
        public BubbleMenuScreen Screen { get; private set; } = BubbleMenuScreen.Driving;
        public BubbleMenuScreen MusicScreen => Screen == BubbleMenuScreen.Settings ? returnScreen : Screen;
        public event Action<BubbleMenuScreen, BubbleMenuScreen> ScreenChanged;
        public int Total => runner == null ? 0 : runner.missions.Where(m=>m!=null).Select(m=>m.stableId).Distinct().Count();
        public int Completed => runner == null ? 0 : runner.missions.Where(m=>m!=null).GroupBy(m=>m.stableId).Count(g=>IsCompleted(g.First()));
        public static bool IsCompleted(BubbleMissionDefinition m) => m != null && PlayerPrefs.GetInt(m.RecordKey+".complete",0)==1;
        BubbleMenuScreen returnScreen;
        bool ownsFreeze, oldCursorVisible, legacyEnabled, wasAll;
        bool[] inputsEnabled;
        float oldTimeScale, finishAt=-1;
        CursorLockMode oldCursor;
        const string LegacyVolumeKey="BubbleRide.Settings.Volume";
        public const string MusicVolumeKey="BubbleRide.Settings.MusicVolume";
        public const string EffectsVolumeKey="BubbleRide.Settings.EffectsVolume";
        readonly Dictionary<MonoBehaviour,bool> simulatorStates=new Dictionary<MonoBehaviour,bool>();
        float nextSimulatorScan;
        [Header("G29 menu (HID button numbers)")]
        [SerializeField, Min(1)] int wheelConfirmButton = 1;
        [SerializeField, Min(1)] int wheelBackButton = 3;
        [SerializeField, Min(1)] int wheelPauseButton = 10;
        InputDevice menuWheel;
        float nextWheelScan, repeatAt;
        Vector2 lastDirection;
        bool waitForNavigationRelease;
        InputActionMap menuActions, wheelActions;
        InputAction moveAction, submitAction, backAction, wheelMove, wheelSubmit, wheelBack, wheelPause;
        InputAction gamepadBackAction, gamepadPauseAction;

        void OnEnable()
        {
            menuActions = new InputActionMap("Menu");
            moveAction = menuActions.AddAction("Navigate", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
            moveAction.AddBinding("<Gamepad>/dpad");
            moveAction.AddBinding("<Gamepad>/leftStick");
            submitAction = menuActions.AddAction("Submit", InputActionType.Button, "<Keyboard>/enter");
            submitAction.AddBinding("<Keyboard>/numpadEnter");
            submitAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            submitAction.AddBinding("<Gamepad>/buttonSouth");
            backAction = menuActions.AddAction("Back", InputActionType.Button, "<Keyboard>/escape");
            backAction.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            gamepadBackAction = menuActions.AddAction("Gamepad Back", InputActionType.Button, "<Gamepad>/buttonEast");
            gamepadPauseAction = menuActions.AddAction("Gamepad Pause", InputActionType.Button, "<Gamepad>/start");
            menuActions.Enable();
        }

        void OnDisable()
        {
            if (Application.isPlaying) ReleaseFreeze();
            if (legacyPause != null) legacyPause.enabled = legacyEnabled;
            menuActions?.Dispose();
            wheelActions?.Dispose();
            wheelActions = null;
            wheelMove = wheelSubmit = wheelBack = wheelPause = null;
            lastDirection = Vector2.zero;
            waitForNavigationRelease = false;
            menuWheel = null;
            nextWheelScan = 0;
        }

        void Start()
        {
            ConfigureMenuText();
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = false;
                var module = EventSystem.current.GetComponent<InputSystemUIInputModule>();
                if (module != null)
                {
                    module.deselectOnBackgroundClick = false;
                    module.trackedDevicePosition = null;
                    module.trackedDeviceOrientation = null;
                }
            }
            BubbleMenuButtonFeedback.UseNavigation();
            // Existing scenes may still serialize the old full-screen menu photograph.
            var oldBackground=main.transform.Find("City");
            if(oldBackground!=null)oldBackground.gameObject.SetActive(false);
            if(legacyPause!=null){legacyEnabled=legacyPause.enabled;legacyPause.Resume();legacyPause.enabled=false;}
            AudioListener.volume=1;
            var legacyVolume=PlayerPrefs.GetFloat(LegacyVolumeKey,1);
            var music=Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey,legacyVolume));
            var effects=Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsVolumeKey,legacyVolume));
            if(volume!=null){volume.SetValueWithoutNotify(music);volume.onValueChanged.AddListener(SetVolume);}
            if(effectsSlider!=null){effectsSlider.SetValueWithoutNotify(effects);effectsSlider.onValueChanged.AddListener(SetEffectsVolume);}
            var audio=BubbleGameAudio.Instance;
            if(audio!=null){audio.SetMusicLevel(music);audio.SetEffectsLevel(effects);}
            RefreshVolumeLabels();
            InitializeVehicleRecovery();
            wasAll=Total>0&&Completed==Total;
            bool startDriving = !standaloneMenu && enteringFromMenu;
            enteringFromMenu = false;
            Show(startDriving ? BubbleMenuScreen.Driving : BubbleMenuScreen.Main);
        }

        void ConfigureMenuText()
        {
            foreach (var root in new[] { main, pause, complete, settings })
            {
                if (root == null) continue;
                foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                    BubbleHudView.FitText(label);
            }

            if (completeCards == null) return;
            foreach (var card in completeCards)
                BubbleHudView.FitText(card?.title, allowWrap: true);
        }

        void Update()
        {
            // The XR simulator may be spawned after Start. It must not aim simulated
            // controllers with desktop menu clicks while the game is paused.
            if(ownsFreeze&&Time.unscaledTime>=nextSimulatorScan)
            {
                nextSimulatorScan=Time.unscaledTime+.5f;
                SuspendSimulators();
            }
            bool all=Total>0&&Completed==Total;
            if(all&&!wasAll)finishAt=Time.unscaledTime+3;
            wasAll=all;
            if(finishAt>=0&&Time.unscaledTime>=finishAt&&Screen==BubbleMenuScreen.Driving){finishAt=-1;Show(BubbleMenuScreen.Complete);}
            RefreshWheelActions();
            bool gamepadBack = Screen != BubbleMenuScreen.Driving && gamepadBackAction.WasPressedThisFrame();
            bool gamepadPause = (Screen == BubbleMenuScreen.Driving || Screen == BubbleMenuScreen.Pause) &&
                gamepadPauseAction.WasPressedThisFrame();
            bool back = backAction.WasPressedThisFrame() || wheelPause?.WasPressedThisFrame() == true ||
                (Screen != BubbleMenuScreen.Driving && wheelBack?.WasPressedThisFrame() == true) || gamepadBack || gamepadPause;
            if (!back && Screen != BubbleMenuScreen.Driving) UpdateNavigation();
            if(back)
            {
                if(Screen==BubbleMenuScreen.Driving)Show(BubbleMenuScreen.Pause);
                else if(Screen==BubbleMenuScreen.Pause)Continue();
                else if(Screen==BubbleMenuScreen.Settings)Back();
                else if(gamepadBack&&Screen==BubbleMenuScreen.Complete)
                {
                    MainMenu();
                    BubbleGameAudio.Instance?.Play("S13",true);
                }
            }
        }
        void RefreshWheelActions()
        {
            if (menuWheel != null && menuWheel.added || Time.unscaledTime < nextWheelScan) return;
            nextWheelScan = Time.unscaledTime + 1;
            wheelActions?.Dispose();
            wheelActions = null;
            wheelMove = wheelSubmit = wheelBack = wheelPause = null;
            menuWheel = InputSystem.devices.FirstOrDefault(device =>
                BubbleVehicleInput.IsG29(device) && WheelHat(device) != null);
            if (menuWheel == null) return;

            wheelActions = new InputActionMap("G29 Menu") { devices = new[] { menuWheel } };
            wheelMove = wheelActions.AddAction("Navigate", InputActionType.Value, "*/" + WheelHat(menuWheel).name);
            wheelSubmit = wheelActions.AddAction("Submit", InputActionType.Button, BubbleVehicleInput.WheelButtonPath(menuWheel, wheelConfirmButton));
            wheelPause = wheelActions.AddAction("Pause", InputActionType.Button, BubbleVehicleInput.WheelButtonPath(menuWheel, wheelPauseButton));
            wheelBack = wheelActions.AddAction("Back", InputActionType.Button, BubbleVehicleInput.WheelButtonPath(menuWheel, wheelBackButton));
            wheelActions.Enable();
        }

        static Vector2Control WheelHat(InputDevice device) =>
            device.TryGetChildControl<Vector2Control>("hatSwitch") ??
            device.TryGetChildControl<Vector2Control>("hat") ??
            device.TryGetChildControl<Vector2Control>("dpad");

        Vector2 ReadNavigationDirection()
        {
            const float minimumMagnitudeSquared = .25f;
            var direction = moveAction?.ReadValue<Vector2>() ?? Vector2.zero;
            if (direction.sqrMagnitude <= minimumMagnitudeSquared && wheelMove != null)
                direction = wheelMove.ReadValue<Vector2>();
            // Repeat follows the chosen direction even when the analog stick moves slightly.
            if (direction.sqrMagnitude <= minimumMagnitudeSquared) return Vector2.zero;
            return Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
                ? new Vector2(Mathf.Sign(direction.x), 0)
                : new Vector2(0, Mathf.Sign(direction.y));
        }

        void UpdateNavigation()
        {
            var direction = ReadNavigationDirection();
            if (waitForNavigationRelease)
            {
                waitForNavigationRelease = direction != Vector2.zero;
                direction = Vector2.zero;
            }
            float now = Time.unscaledTime;
            bool moved = direction != Vector2.zero && (direction != lastDirection || now >= repeatAt);
            if (moved) repeatAt = now + (direction != lastDirection ? .35f : .12f);
            lastDirection = direction;
            bool submit = submitAction.WasPressedThisFrame() || wheelSubmit?.WasPressedThisFrame() == true;
            if (moved || submit) NavigateMenu(moved ? direction : Vector2.zero, submit);
        }

        public void NavigateMenu(Vector2 direction, bool submit)
        {
            var events = EventSystem.current;
            if (events == null || Screen == BubbleMenuScreen.Driving) return;
            BubbleMenuButtonFeedback.UseNavigation();
            if (events.currentSelectedGameObject == null)
                events.SetSelectedGameObject(FirstMenuButton()?.gameObject);
            if (events.currentSelectedGameObject == null) return;
            if (direction != Vector2.zero)
            {
                var move = Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
                    ? (direction.x > 0 ? MoveDirection.Right : MoveDirection.Left)
                    : (direction.y > 0 ? MoveDirection.Up : MoveDirection.Down);
                ExecuteEvents.Execute(events.currentSelectedGameObject, new AxisEventData(events) { moveDir = move, moveVector = direction }, ExecuteEvents.moveHandler);
            }
            if (submit && events.currentSelectedGameObject != null)
                ExecuteEvents.Execute(events.currentSelectedGameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
        }

        private Button FirstMenuButton() => Screen switch
        {
            BubbleMenuScreen.Main => enterButton,
            BubbleMenuScreen.Pause => resumeButton,
            BubbleMenuScreen.Complete => freeButton,
            BubbleMenuScreen.Settings => settingsBack,
            _ => null
        };

        void LateUpdate()
        {
            var parent=transform.parent as RectTransform;
            if(parent!=null)transform.localScale=Vector3.one*Mathf.Min(parent.rect.width/1920f,parent.rect.height/1080f);
        }
        public void EnterCity()
        {
            if (!standaloneMenu) { Show(BubbleMenuScreen.Driving); return; }
            if (enteringFromMenu) return;
            enteringFromMenu = true;
            ReleaseFreeze();
            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(CityScenePath);
        }
        public void Continue()=>Show(BubbleMenuScreen.Driving);
        public void MainMenu()=>Show(BubbleMenuScreen.Main);
        public void OpenSettings(){if(Screen==BubbleMenuScreen.Settings)return;returnScreen=Screen;Show(BubbleMenuScreen.Settings);}
        public void Back()=>Show(returnScreen);
        public void Quit()
        {
            PlayerPrefs.Save();
#if UNITY_EDITOR
            // Keep the editor session intact; display a clear explanation instead.
            if(mainProgress!=null){mainProgress.gameObject.SetActive(true);mainProgress.text="Выход доступен в собранной игре";}
#else
            Application.Quit();
#endif
        }
        public void SetVolume(float value)
        {
            PlayerPrefs.SetFloat(MusicVolumeKey,Mathf.Clamp01(value));
            if(BubbleGameAudio.Instance!=null)BubbleGameAudio.Instance.SetMusicLevel(value);
            RefreshVolumeLabels();
        }
        public void SetEffectsVolume(float value)
        {
            PlayerPrefs.SetFloat(EffectsVolumeKey,Mathf.Clamp01(value));
            if(BubbleGameAudio.Instance!=null)BubbleGameAudio.Instance.SetEffectsLevel(value);
            RefreshVolumeLabels();
        }
        void RefreshVolumeLabels()
        {
            if(volumeLabel!=null&&volume!=null)volumeLabel.text="Музыка: "+Mathf.RoundToInt(volume.value*100)+"%";
            if(effectsLabel!=null&&effectsSlider!=null)effectsLabel.text="Эффекты: "+Mathf.RoundToInt(effectsSlider.value*100)+"%";
        }
        public void Show(BubbleMenuScreen screen)
        {
            var previousScreen = Screen;
            bool modal=screen!=BubbleMenuScreen.Driving;
            if(modal&&!ownsFreeze)
            {
                oldTimeScale=Time.timeScale;oldCursor=Cursor.lockState;oldCursorVisible=Cursor.visible;
                inputsEnabled=drivingInputs.Select(i=>i!=null&&i.enabled).ToArray();
                foreach(var input in drivingInputs)if(input!=null)input.enabled=false;
                ownsFreeze=true;Time.timeScale=0;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            }
            Screen=screen;main.SetActive(screen==BubbleMenuScreen.Main);pause.SetActive(screen==BubbleMenuScreen.Pause);
            complete.SetActive(screen==BubbleMenuScreen.Complete);settings.SetActive(screen==BubbleMenuScreen.Settings);
            if(hud!=null)hud.safeArea.gameObject.SetActive(screen==BubbleMenuScreen.Driving||screen==BubbleMenuScreen.Pause||(screen==BubbleMenuScreen.Settings&&returnScreen==BubbleMenuScreen.Pause));
            RefreshProgress();
            if(modal)SuspendSimulators();
            if(!modal)ReleaseFreeze();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(FirstMenuButton()?.gameObject);
            if (previousScreen != screen)
            {
                lastDirection = Vector2.zero;
                waitForNavigationRelease = modal && ReadNavigationDirection() != Vector2.zero;
            }
            if(screen!=BubbleMenuScreen.Settings)PlayerPrefs.Save();
            if(previousScreen!=screen)ScreenChanged?.Invoke(previousScreen,screen);
        }

        void InitializeVehicleRecovery()
        {
            if (standaloneMenu || runner == null) return;
            var recovery = gameObject.AddComponent<BubbleVehicleRecovery>();
            if (!recovery.Initialize(this))
            {
                Destroy(recovery);
                return;
            }
            if (hud != null) hud.VehicleRecovery = recovery;
        }

        void SuspendSimulators()
        {
            foreach(var input in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                if(input.GetType().Name=="XRInteractionSimulator")
                {if(!simulatorStates.ContainsKey(input))simulatorStates.Add(input,input.enabled);input.enabled=false;}
        }
        public void RefreshProgress()
        {
            // Main menu has no completion counter. Keep the label for the Editor-only quit hint.
            if(mainProgress!=null){mainProgress.text="";mainProgress.gameObject.SetActive(false);}
            if(pauseProgress!=null)pauseProgress.text="Выполнено заданий: "+Completed+" из "+Total;
            if(completeProgress!=null)completeProgress.text=Completed+" из "+Total;
            RefreshCards(pauseCards);RefreshCards(completeCards);
        }
        void RefreshCards(BubbleMenuMissionCard[] cards)
        {
            if(cards==null)return;
            foreach(var card in cards)
            {
                if(card.mission==null)continue;
                var profile=hud.theme.Profile(card.mission.stableId);
                card.icon.sprite=profile?.icon;card.icon.enabled=card.icon.sprite!=null;
                card.title.text=card.mission.title;
                bool done=IsCompleted(card.mission);
                bool active=runner.Current==card.mission&&runner.State==MissionState.Active;
                card.status.text=done?"Выполнено":active?"В процессе":"Ещё не пройдено";
                card.status.color=done?new Color(.08f,.4f,.22f):new Color(.25f,.3f,.4f);
            }
        }
        void ReleaseFreeze()
        {
            if(!ownsFreeze)return;
            Time.timeScale=oldTimeScale;Cursor.lockState=oldCursor;Cursor.visible=oldCursorVisible;
            for(int i=0;i<drivingInputs.Length;i++)if(drivingInputs[i]!=null)drivingInputs[i].enabled=inputsEnabled[i];
            foreach(var pair in simulatorStates)if(pair.Key!=null)pair.Key.enabled=pair.Value;
            simulatorStates.Clear();nextSimulatorScan=0;
            ownsFreeze=false;
        }
    }
}
