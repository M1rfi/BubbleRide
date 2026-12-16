using UnityEngine;

// Uses the same normalized steering signal as the car, including the G29 input path.
public sealed class BubbleSteeringWheelVisual : MonoBehaviour
{
    public BubbleVehicleController vehicle;
    public Transform wheel;
    public Vector3 localAxis = new Vector3(0, -.224f, .975f);
    [Min(1)] public float degreesAtFullInput = 450;
    [Min(.01f)] public float responseSeconds = .06f;
    public float CurrentAngle { get; private set; }
    Quaternion neutral;
    float angularVelocity;
    BubbleVehicleInput input;

    void Awake()
    {
        if (vehicle == null) vehicle = GetComponent<BubbleVehicleController>();
        if (vehicle != null) input = vehicle.GetComponent<BubbleVehicleInput>();
        if (wheel != null) neutral = wheel.localRotation;
    }

    void LateUpdate()
    {
        if (vehicle == null || wheel == null || Time.deltaTime <= 0) return;
        // Keep a continuous angle: LerpAngle would wrap a 450-degree turn to 90 degrees.
        if (input != null && input.WheelActive)
        {
            CurrentAngle = input.WheelSteering * degreesAtFullInput;
            angularVelocity = 0;
        }
        else
        {
            CurrentAngle = Mathf.SmoothDamp(CurrentAngle, vehicle.SteeringInput * degreesAtFullInput,
                ref angularVelocity, responseSeconds, Mathf.Infinity, Time.deltaTime);
        }
        wheel.localRotation = neutral * Quaternion.AngleAxis(CurrentAngle, localAxis.normalized);
    }
}
