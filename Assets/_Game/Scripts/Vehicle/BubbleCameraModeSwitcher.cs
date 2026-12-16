using UnityEngine;
using UnityEngine.InputSystem;

public sealed class BubbleCameraModeSwitcher : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private BubbleChaseCamera chaseCamera;
    [SerializeField] private Transform cockpitPoint;

    [Header("Cockpit")]
    [SerializeField] private float cockpitFov = 72f;
    [SerializeField] private float cockpitNearClip = 0.04f;

    [Header("Start Mode")]
    [SerializeField] private bool startInCockpit = true;

    private bool cockpitMode;
    private float originalNearClip;
    private readonly InputAction switchCamera = new InputAction("SwitchCamera", InputActionType.Button, "<Keyboard>/c");

    private void OnEnable() => switchCamera.Enable();
    private void OnDisable() => switchCamera.Disable();
    private void OnDestroy() => switchCamera.Dispose();

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = GetComponent<Camera>();

        if (chaseCamera == null)
            chaseCamera = GetComponent<BubbleChaseCamera>();

        if (targetCamera != null)
            originalNearClip = targetCamera.nearClipPlane;
    }

    private void Start()
    {
        SetCockpitMode(startInCockpit);
    }

    private void Update()
    {
        if (switchCamera.WasPressedThisFrame())
            SetCockpitMode(!cockpitMode);
    }

    private void LateUpdate()
    {
        if (!cockpitMode || cockpitPoint == null)
            return;

        transform.SetPositionAndRotation(
            cockpitPoint.position,
            cockpitPoint.rotation
        );
    }

    public void SetCockpitMode(bool enabled)
    {
        cockpitMode = enabled;

        if (chaseCamera != null)
            chaseCamera.enabled = !cockpitMode;

        if (targetCamera != null)
        {
            if (cockpitMode)
            {
                targetCamera.fieldOfView = cockpitFov;
                targetCamera.nearClipPlane = cockpitNearClip;
            }
            else
            {
                targetCamera.nearClipPlane = originalNearClip;
            }
        }

        if (cockpitMode && cockpitPoint != null)
        {
            transform.SetPositionAndRotation(
                cockpitPoint.position,
                cockpitPoint.rotation
            );
        }
    }
}
