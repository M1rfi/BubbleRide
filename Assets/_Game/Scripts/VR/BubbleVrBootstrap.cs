using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;
using BubbleRide.Gameplay;

/// Starts the camera only when an XR display is running.
[DefaultExecutionOrder(-1000)]
public sealed class BubbleVrBootstrap : MonoBehaviour
{
    public const string HarborScenePath = "Assets/Scenes/_BubbleVrHarbor.unity";
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Transform cockpitPoint;
    [SerializeField] private XROrigin xrOrigin;
    [SerializeField] private Canvas[] vrCanvases;
    [SerializeField] private float hudDistance = 1.35f;
    [SerializeField] private float hudScale = 0.001f;

    private bool xrActive;
    [SerializeField, Min(0f)] private float harborMenuLeftOffset = .5f;
    private bool interfacePlaced;
    private float xrWarningAt;
    private BubbleGameMenus menus;
    private XRDisplaySubsystem display;
    private Scene harborScene;
    private Transform harborViewpoint;
    private AsyncOperation harborLoad;
    private bool harborRequested, inHarbor;
    private float drivingFarClip;
    private RectTransform mainPage;
    private Vector2 mainPagePosition;
    private Vector2 mainPageCenterOffset;
    private GameObject settingsDim;
    private CanvasGroup startupMenu;
    private bool waitingForMenuFrame;
    private int cameraLayers;
    private CameraClearFlags cameraClear;
    private Color cameraBackground;
    private static readonly int MenuClock = Shader.PropertyToID("_BubbleMenuClock");

    private void Update()
    {
        if (inHarbor) Shader.SetGlobalFloat(MenuClock, Time.unscaledTime);
        TryStartXR();
    }

    private void LateUpdate()
    {
        if (!xrActive || !display.running) return;
        if (menus == null || !menus.standaloneMenu) UpdateHarbor();
        var viewpoint = inHarbor ? harborViewpoint : cockpitPoint;
        xrOrigin.transform.SetPositionAndRotation(viewpoint.position, viewpoint.rotation);
        if (!interfacePlaced) PlaceInterface();
        RevealFirstMenuFrame();
    }

    private void RevealFirstMenuFrame()
    {
        if (!waitingForMenuFrame) return;
        if (!inHarbor && menus.MusicScreen == BubbleMenuScreen.Main)
        {
            if (!harborRequested || harborLoad != null) return;
            Debug.LogError("The main menu backdrop could not be loaded. Check the scene list in Build Profiles.", this);
        }
        waitingForMenuFrame = false;
        targetCamera.cullingMask = cameraLayers;
        targetCamera.clearFlags = cameraClear;
        targetCamera.backgroundColor = cameraBackground;
        startupMenu.enabled = false;
        Destroy(startupMenu);
    }

    private void UpdateHarbor()
    {
        bool wantsHarbor = menus != null && menus.MusicScreen == BubbleMenuScreen.Main;
        if (wantsHarbor && !harborRequested)
        {
            harborRequested = true;
            if (SceneUtility.GetBuildIndexByScenePath(HarborScenePath) >= 0)
                harborLoad = SceneManager.LoadSceneAsync(HarborScenePath, LoadSceneMode.Additive);
        }
        if (harborLoad != null && harborLoad.isDone)
        {
            harborLoad = null;
            harborScene = SceneManager.GetSceneByPath(HarborScenePath);
            foreach (var root in harborScene.GetRootGameObjects())
            {
                harborViewpoint = root.transform.Find("XR Viewpoint");
                if (harborViewpoint == null) continue;
                root.SetActive(false);
                break;
            }
        }

        bool showHarbor = wantsHarbor && harborViewpoint != null;
        if (showHarbor == inHarbor) return;
        inHarbor = showHarbor;
        if (harborViewpoint != null) harborViewpoint.parent.gameObject.SetActive(inHarbor);
        interfacePlaced = false;
        targetCamera.farClipPlane = inHarbor ? 400f : drivingFarClip;
        UpdateMenuLayout();
    }

    private void UpdateMenuLayout()
    {
        bool spatialMenu = inHarbor || (menus != null && menus.standaloneMenu);
        if (settingsDim != null) settingsDim.SetActive(!spatialMenu);
        if (mainPage != null)
            mainPage.anchoredPosition = mainPagePosition + (spatialMenu ? mainPageCenterOffset : Vector2.zero);
    }

    private void Awake()
    {
        if (targetCamera == null) targetCamera = GetComponent<Camera>();
        targetCamera.enabled = false;
        foreach (var canvas in vrCanvases)
            if (canvas != null) canvas.enabled = false;
        DisableDesktopCameras();
    }

    private void Start()
    {
        menus = FindFirstObjectByType<BubbleGameMenus>();
        drivingFarClip = targetCamera.farClipPlane;
        if (menus != null)
        {
            mainPage = (RectTransform)menus.main.transform;
            mainPagePosition = mainPage.anchoredPosition;
            if (mainPage.Find("Cover") is RectTransform cover)
                mainPageCenterOffset = mainPage.rect.center -
                    (Vector2)mainPage.InverseTransformPoint(cover.TransformPoint(cover.rect.center));
            settingsDim = menus.settings.transform.Find("Dim")?.gameObject;
        }
        if (menus != null && !menus.standaloneMenu)
        {
            // The additive scene may need multiple frames to load. Reveal only after the
            // XR origin has moved to the menu viewpoint.
            cameraLayers = targetCamera.cullingMask;
            cameraClear = targetCamera.clearFlags;
            cameraBackground = targetCamera.backgroundColor;
            targetCamera.cullingMask = 0;
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = new Color(.012f, .028f, .06f, 1f);
            startupMenu = menus.gameObject.AddComponent<CanvasGroup>();
            startupMenu.alpha = 0;
            startupMenu.interactable = startupMenu.blocksRaycasts = false;
            waitingForMenuFrame = true;
        }
        if (menus != null) menus.enabled = false;
        xrWarningAt = Time.realtimeSinceStartup + 5f;
        TryStartXR();
    }

    private void TryStartXR()
    {
        if (xrActive)
        {
            targetCamera.enabled = display.running;
            return;
        }
        // XR Plug-in Management can start the display after the scene has loaded.
        display = XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRDisplaySubsystem>();
        if (display != null && display.running)
        {
            ConfigureCockpit();
        }
        else if (Time.realtimeSinceStartup >= xrWarningAt)
        {
            xrWarningAt = float.PositiveInfinity;
            Debug.LogError("Bubble Ride requires OpenXR. Connect the headset and start its OpenXR runtime.", this);
        }
    }

    private void ConfigureCockpit()
    {
        if (targetCamera == null || cockpitPoint == null || xrOrigin == null ||
            xrOrigin.CameraFloorOffsetObject == null)
        {
            if (enabled) Debug.LogError("VR cockpit references are incomplete.", this);
            enabled = false;
            return;
        }
        var driver = PrepareHeadTracking(targetCamera);
        targetCamera.stereoTargetEye = StereoTargetEyeMask.Both;

        DisableDesktopCameras();
        xrOrigin.transform.SetPositionAndRotation(cockpitPoint.position, cockpitPoint.rotation);
        targetCamera.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        xrOrigin.gameObject.SetActive(true);
        driver.enabled = true;
        xrActive = true;
        if (menus != null)
        {
            menus.ScreenChanged += OnScreenChanged;
            menus.enabled = true;
        }
        PlaceInterface();
        targetCamera.enabled = true;
    }

    public static TrackedPoseDriver PrepareHeadTracking(Camera targetCamera)
    {
        var driver = targetCamera.GetComponent<TrackedPoseDriver>();
        if (driver == null) driver = targetCamera.gameObject.AddComponent<TrackedPoseDriver>();
        if (driver.positionInput.action == null || driver.positionInput.action.bindings.Count == 0)
            driver.positionInput = new InputActionProperty(new InputAction("Head position", binding: "<XRHMD>/centerEyePosition"));
        if (driver.rotationInput.action == null || driver.rotationInput.action.bindings.Count == 0)
            driver.rotationInput = new InputActionProperty(new InputAction("Head rotation", binding: "<XRHMD>/centerEyeRotation"));
        driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
        driver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;
        return driver;
    }

    private void OnScreenChanged(BubbleMenuScreen previous, BubbleMenuScreen current)
    {
        // A menu opened before XR was ready may have captured the desktop camera as enabled.
        if (current == BubbleMenuScreen.Driving) DisableDesktopCameras();
    }

    private void DisableDesktopCameras()
    {
        var switcher = GetComponent<BubbleCameraModeSwitcher>();
        if (switcher != null) switcher.enabled = false;
        var chase = GetComponent<BubbleChaseCamera>();
        if (chase != null) chase.enabled = false;
    }

    private void PlaceInterface()
    {
        bool harbor = inHarbor || (menus != null && menus.standaloneMenu);
        var anchor = inHarbor ? harborViewpoint : cockpitPoint;
        var offset = harbor ? new Vector3(-harborMenuLeftOffset, 0f, 1.7f)
                            : new Vector3(0f, -.18f, hudDistance);
        UpdateMenuLayout();
        foreach (var canvas in vrCanvases)
        {
            if (canvas == null) continue;
            ConfigureCanvas(canvas, targetCamera, anchor, offset, hudScale);
            if (harbor)
            {
                var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(anchor.forward, Vector3.up));
                canvas.transform.SetPositionAndRotation(anchor.position + rotation * offset, rotation);
            }
            canvas.enabled = true;
            if (waitingForMenuFrame) cameraLayers |= 1 << canvas.gameObject.layer;
            else targetCamera.cullingMask |= 1 << canvas.gameObject.layer;
        }
        interfacePlaced = true;
    }

    private void OnDestroy()
    {
        if (menus != null) menus.ScreenChanged -= OnScreenChanged;
        if (harborScene.isLoaded) SceneManager.UnloadSceneAsync(harborScene);
        else if (harborLoad != null) harborLoad.completed += _ =>
        {
            var scene = SceneManager.GetSceneByPath(HarborScenePath);
            if (scene.isLoaded) SceneManager.UnloadSceneAsync(scene);
        };
    }

    public static void PrepareSceneCanvas(Canvas canvas, Camera camera, float distance)
    {
        var parent = canvas.transform.parent;
        ConfigureCanvas(canvas, camera, camera.transform, new Vector3(0f, 0f, distance), .001f);
        canvas.transform.SetParent(parent, true);
    }

    private static void ConfigureCanvas(Canvas canvas, Camera camera, Transform anchor, Vector3 offset, float scale)
    {
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
        var panel = (RectTransform)canvas.transform;
        panel.SetParent(anchor, false);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.sizeDelta = new Vector2(1920, 1080);
        panel.SetLocalPositionAndRotation(offset, Quaternion.identity);
        // Imported vehicle anchors can inherit scale from their prefab.
        var anchorScale = anchor.lossyScale;
        panel.localScale = new Vector3(scale / anchorScale.x, scale / anchorScale.y, scale / anchorScale.z);
        panel.position = anchor.position + anchor.rotation * offset;
    }
}
