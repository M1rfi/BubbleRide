using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.HID;
using LogitechWheel = LogitechG29.Runtime.LogitechG29;

public sealed class BubbleVehicleInput : MonoBehaviour
{
    public bool WheelActive { get; private set; }
    public float WheelSteering { get; private set; }
    private InputDevice g29Device;
    private float nextWheelScan;
    private bool waitForGamepadSouthRelease, waitForGamepadStickRelease;
    [SerializeField] private BubbleVehicleController vehicle;
    [SerializeField, Range(0, 19)] private int g29HornButtonIndex = 2;

    private InputActionMap wheelActions;
    private AxisControl wheelSteer, wheelGas, wheelBrake;
    private InputAction wheelHandbrake, wheelSpecial, wheelHorn;

    private InputAction throttleAction;
    private InputAction brakeReverseAction;
    private InputAction steeringAction;
    private InputAction handbrakeAction;
    private InputAction specialAction;
    private InputAction hornAction;

    public bool SpecialPressedThisFrame
    {
        get;
        private set;
    }

    public event Action SpecialPressed;
    public event Action HornPressed;

    private void Awake()
    {
        if (vehicle == null)
        {
            vehicle =
                GetComponent<BubbleVehicleController>();
        }

        CreateActions();
    }

    private void CreateActions()
    {
        throttleAction = new InputAction("Throttle", InputActionType.Value);
        throttleAction.AddBinding("<Keyboard>/w");
        throttleAction.AddBinding("<Keyboard>/upArrow");
        throttleAction.AddBinding("<Gamepad>/rightTrigger");
        throttleAction.AddBinding("<XRController>{RightHand}/{Trigger}");

        brakeReverseAction = new InputAction("BrakeReverse", InputActionType.Value);
        brakeReverseAction.AddBinding("<Keyboard>/s");
        brakeReverseAction.AddBinding("<Keyboard>/downArrow");
        brakeReverseAction.AddBinding("<Gamepad>/leftTrigger");
        brakeReverseAction.AddBinding("<XRController>{LeftHand}/{Trigger}");

        steeringAction = new InputAction("Steering", InputActionType.Value);
        steeringAction.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
        steeringAction.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
        steeringAction.AddBinding("<Gamepad>/leftStick/x");
        steeringAction.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}/x");

        handbrakeAction = new InputAction("Handbrake", InputActionType.Button);
        handbrakeAction.AddBinding("<Keyboard>/space");
        handbrakeAction.AddBinding("<Gamepad>/buttonSouth");
        handbrakeAction.AddBinding("<XRController>{RightHand}/{GripButton}");

        specialAction = new InputAction("Special", InputActionType.Button);
        specialAction.AddBinding("<Keyboard>/leftShift");
        specialAction.AddBinding("<Keyboard>/rightShift");
        specialAction.AddBinding("<Gamepad>/rightShoulder");
        specialAction.AddBinding("<XRController>{RightHand}/{PrimaryButton}");

        hornAction = new InputAction("Horn", InputActionType.Button);
        hornAction.AddBinding("<Keyboard>/h");
        hornAction.AddBinding("<Gamepad>/leftStickPress");
        hornAction.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
    }

    private void OnEnable()
    {
        // A and the left stick also operate menus. Require a fresh driving input after resuming.
        waitForGamepadSouthRelease = Gamepad.all.Any(pad => pad.buttonSouth.isPressed);
        waitForGamepadStickRelease = Gamepad.all.Any(pad => pad.leftStick.ReadValue().sqrMagnitude > .01f);
        throttleAction?.Enable();
        brakeReverseAction?.Enable();
        steeringAction?.Enable();
        handbrakeAction?.Enable();
        specialAction?.Enable();
        hornAction?.Enable();
        wheelActions?.Enable();
    }

    private void OnDisable()
    {
        throttleAction?.Disable();
        brakeReverseAction?.Disable();
        steeringAction?.Disable();
        handbrakeAction?.Disable();
        specialAction?.Disable();
        hornAction?.Disable();
        wheelActions?.Disable();
        WheelActive = false;
        WheelSteering = 0f;

        SpecialPressedThisFrame = false;

        if (vehicle != null)
        {
            vehicle.SetInput(
                0f,
                0f,
                0f,
                false
            );
        }
    }

    private void Update()
    {
        if (vehicle == null)
            return;

        float throttle =
            Mathf.Clamp01(
                throttleAction.ReadValue<float>()
            );

        float brakeReverse =
            Mathf.Clamp01(
                brakeReverseAction.ReadValue<float>()
            );

        float steering =
            Mathf.Clamp(
                steeringAction.ReadValue<float>(),
                -1f,
                1f
            );

        bool handbrake =
            handbrakeAction.IsPressed();

        if (waitForGamepadSouthRelease)
        {
            waitForGamepadSouthRelease = Gamepad.all.Any(pad => pad.buttonSouth.isPressed);
            if (waitForGamepadSouthRelease && handbrakeAction.activeControl?.device is Gamepad)
                handbrake = false;
        }
        if (waitForGamepadStickRelease)
        {
            waitForGamepadStickRelease = Gamepad.all.Any(pad => pad.leftStick.ReadValue().sqrMagnitude > .01f);
            if (waitForGamepadStickRelease && steeringAction.activeControl?.device is Gamepad)
                steering = 0;
        }

        SpecialPressedThisFrame =
            specialAction.WasPressedThisFrame();
        bool hornPressed = hornAction.WasPressedThisFrame();

        if (Time.unscaledTime >= nextWheelScan)
        {
            nextWheelScan = Time.unscaledTime + 1;
            FindWheel();
        }

        WheelActive = g29Device != null && g29Device.added && g29Device.enabled && g29Device.lastUpdateTime > 0;
        WheelSteering = 0f;
        if (WheelActive)
        {
            WheelSteering = Mathf.Clamp(wheelSteer.ReadValue(), -1, 1);
            if (Mathf.Abs(WheelSteering) > Mathf.Abs(steering)) steering = WheelSteering;
            throttle = Mathf.Max(throttle, ReadPedal(wheelGas));
            brakeReverse = Mathf.Max(brakeReverse, ReadPedal(wheelBrake));
            handbrake |= wheelHandbrake.IsPressed();
            SpecialPressedThisFrame |= wheelSpecial.WasPressedThisFrame();
            hornPressed |= wheelHorn.WasPressedThisFrame();
        }

        vehicle.SetInput(
            throttle,
            brakeReverse,
            steering,
            handbrake
        );

        if (SpecialPressedThisFrame)
        {
            SpecialPressed?.Invoke();
        }
        if (hornPressed) HornPressed?.Invoke();
    }

    private float ReadPedal(AxisControl pedal)
    {
        float travel = 1f - pedal.ReadValue();
        return Mathf.Clamp01(g29Device is LogitechWheel ? travel : travel * .5f);
    }

    private void FindWheel()
    {
        if (g29Device != null && g29Device.added) return;
        wheelActions?.Dispose();
        wheelActions = null;
        g29Device = null;
        foreach (var device in InputSystem.devices)
        {
            if (!IsG29(device)) continue;
            var logitech = device as LogitechWheel;
            var steer = logitech?.Steering ?? device.TryGetChildControl<AxisControl>("stick/x")
                ?? device.TryGetChildControl<AxisControl>("x");
            var gas = logitech?.Throttle ?? device.TryGetChildControl<AxisControl>("z");
            var brake = logitech?.Brake ?? device.TryGetChildControl<AxisControl>("rz")
                ?? device.TryGetChildControl<AxisControl>("rx");
            if (steer == null || gas == null || brake == null) continue;

            g29Device = device;
            wheelSteer = steer;
            wheelGas = gas;
            wheelBrake = brake;
            wheelActions = new InputActionMap("G29 Driving") { devices = new[] { device } };
            wheelHandbrake = wheelActions.AddAction("Handbrake", InputActionType.Button, WheelButtonPath(device, 1));
            wheelSpecial = wheelActions.AddAction("Special", InputActionType.Button, WheelButtonPath(device, 2));
            wheelHorn = wheelActions.AddAction("Horn", InputActionType.Button, WheelButtonPath(device, g29HornButtonIndex + 1));
            wheelActions.Enable();
            Debug.Log($"[BubbleRide] G29 driving input bound to {device.layout} ({steer.name}, {gas.name}, {brake.name}).");
            break;
        }
    }

    // Match the numbered HID buttons to the named controls in report bit order.
    private static readonly string[] LogitechButtonNames =
    {
        "southButton", "westButton", "eastButton", "northButton",
        "rightShiftButton", "leftShiftButton", "rightBumperButton", "leftBumperButton",
        "shareButton", "optionsButton", "rightStickButton", "leftStickButton",
        "shifter1", "shifter2", "shifter3", "shifter4", "shifter5", "shifter6", "shifter7",
        "plusButton", "minusButton", "rightTurnButton", "leftTurnButton", "returnButton", "homeButton"
    };

    public static string WheelButtonPath(InputDevice device, int number)
    {
        if (device is not LogitechWheel) return "*/button" + number;
        return number >= 1 && number <= LogitechButtonNames.Length ? "*/" + LogitechButtonNames[number - 1] : null;
    }

    public static bool IsG29(InputDevice device)
    {
        if (device is LogitechWheel) return true;
        if (device.description.interfaceName != "HID" || string.IsNullOrEmpty(device.description.capabilities)) return false;
        var descriptor = HID.HIDDeviceDescriptor.FromJson(device.description.capabilities);
        return descriptor.vendorId == 0x046d && descriptor.productId == 0xc24f;
    }

    private void OnDestroy()
    {
        throttleAction?.Dispose();
        brakeReverseAction?.Dispose();
        steeringAction?.Dispose();
        handbrakeAction?.Dispose();
        specialAction?.Dispose();
        hornAction?.Dispose();
        wheelActions?.Dispose();
    }
}
