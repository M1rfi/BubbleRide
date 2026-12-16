using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public sealed class BubbleVehicleController : MonoBehaviour
{
    [Header("Acceleration")]
    [SerializeField] private float motorTorque = 1900f;
    [SerializeField] private float maxForwardSpeed = 24f;
    [SerializeField] private float maxReverseSpeed = 8f;

    [Header("Steering")]
    [SerializeField] private float maxSteeringAngle = 40f;
    [SerializeField] private float steeringSpeed = 320f;
    [SerializeField] private float highSpeedSteeringFactor = 0.70f;
    [SerializeField] private float steeringFalloffSpeed = 24f;

    [Header("Arcade Turn Assist")]
    [SerializeField] private float turnAssist = 2.2f;
    [SerializeField] private float turnAssistMinSpeed = 2f;
    [SerializeField] private float turnAssistMaxSpeed = 20f;

    [Header("Braking")]
    [SerializeField] private float brakeTorque = 3000f;
    [SerializeField] private float handbrakeTorque = 5000f;
    [SerializeField] private float coastBrakeTorque = 40f;
    [SerializeField] private float reverseEngageSpeed = 0.5f;

    [Header("Stability")]
    [SerializeField]
    private Vector3 centerOfMassOffset =
        new Vector3(0f, -0.30f, 0f);

    [SerializeField] private float antiRollForce = 4500f;

    [Header("Wheel Colliders")]
    [SerializeField] private WheelCollider frontLeftWheel;
    [SerializeField] private WheelCollider frontRightWheel;
    [SerializeField] private WheelCollider rearLeftWheel;
    [SerializeField] private WheelCollider rearRightWheel;

    [Header("Wheel Visuals")]
    [SerializeField] private Transform frontLeftWheelVisual;
    [SerializeField] private Transform frontRightWheelVisual;
    [SerializeField] private Transform rearLeftWheelVisual;
    [SerializeField] private Transform rearRightWheelVisual;

    private Rigidbody vehicleBody;

    private float throttleInput;
    private float brakeReverseInput;
    private float steeringInput;
    private bool handbrakeInput;

    private float currentSteeringAngle;

    private Quaternion frontLeftWheelOffset;
    private Quaternion frontRightWheelOffset;
    private Quaternion rearLeftWheelOffset;
    private Quaternion rearRightWheelOffset;

    public float CurrentSpeed
    {
        get
        {
            if (vehicleBody == null)
                return 0f;

            Vector3 velocity = vehicleBody.linearVelocity;
            velocity.y = 0f;

            return velocity.magnitude;
        }
    }

    public float CurrentSpeedKmh => CurrentSpeed * 3.6f;

    public float ForwardSpeed
    {
        get
        {
            if (vehicleBody == null)
                return 0f;

            return Vector3.Dot(
                vehicleBody.linearVelocity,
                transform.forward
            );
        }
    }

    public float ThrottleInput => throttleInput;
    public float BrakeReverseInput => brakeReverseInput;
    public float SteeringInput => steeringInput;
    public bool HandbrakeInput => handbrakeInput;

    public bool IsGrounded =>
        (frontLeftWheel != null && frontLeftWheel.isGrounded) ||
        (frontRightWheel != null && frontRightWheel.isGrounded) ||
        (rearLeftWheel != null && rearLeftWheel.isGrounded) ||
        (rearRightWheel != null && rearRightWheel.isGrounded);

    private bool WheelsReady =>
        frontLeftWheel != null &&
        frontRightWheel != null &&
        rearLeftWheel != null &&
        rearRightWheel != null;

    private void Awake()
    {
        vehicleBody = GetComponent<Rigidbody>();
        vehicleBody.centerOfMass = centerOfMassOffset;

        CaptureWheelOffset(
            frontLeftWheel,
            frontLeftWheelVisual,
            out frontLeftWheelOffset
        );

        CaptureWheelOffset(
            frontRightWheel,
            frontRightWheelVisual,
            out frontRightWheelOffset
        );

        CaptureWheelOffset(
            rearLeftWheel,
            rearLeftWheelVisual,
            out rearLeftWheelOffset
        );

        CaptureWheelOffset(
            rearRightWheel,
            rearRightWheelVisual,
            out rearRightWheelOffset
        );

        if (!WheelsReady)
        {
            Debug.LogError(
                "BubbleVehicleController: назначь все 4 WheelCollider.",
                this
            );
        }
    }

    public void SetInput(
        float throttle,
        float brakeReverse,
        float steering,
        bool handbrake)
    {
        throttleInput = Mathf.Clamp01(throttle);
        brakeReverseInput = Mathf.Clamp01(brakeReverse);
        steeringInput = Mathf.Clamp(steering, -1f, 1f);
        handbrakeInput = handbrake;
    }

    private void Update()
    {
        UpdateWheelVisuals();
    }

    private void FixedUpdate()
    {
        if (!WheelsReady)
            return;

        ApplyDriveAndBrakes();
        ApplySteering();
        ApplyTurnAssist();

        ApplyAntiRoll(
            frontLeftWheel,
            frontRightWheel
        );

        ApplyAntiRoll(
            rearLeftWheel,
            rearRightWheel
        );
    }

    private void ApplyDriveAndBrakes()
    {
        float forwardSpeed = ForwardSpeed;

        // S/brake wins if the player overlaps W and S while changing direction.
        // Use the same resolved request for braking and motor torque.
        float driveInput = brakeReverseInput > 0.01f ? -brakeReverseInput : throttleInput;

        bool brakingForward =
            driveInput < 0f &&
            forwardSpeed > reverseEngageSpeed;

        bool brakingReverse =
            driveInput > 0f &&
            forwardSpeed < -reverseEngageSpeed;

        bool directionBraking =
            brakingForward || brakingReverse;

        float motor = 0f;

        if (!handbrakeInput && !directionBraking)
        {
            if (
                driveInput > 0f &&
                forwardSpeed < maxForwardSpeed
            )
            {
                motor =
                    driveInput *
                    motorTorque;
            }
            else if (
                driveInput < 0f &&
                forwardSpeed > -maxReverseSpeed
            )
            {
                motor =
                    driveInput *
                    motorTorque;
            }
        }

        // AWD — привод на все 4 колеса
        frontLeftWheel.motorTorque = motor;
        frontRightWheel.motorTorque = motor;
        rearLeftWheel.motorTorque = motor;
        rearRightWheel.motorTorque = motor;

        float serviceBrake = 0f;

        if (directionBraking)
        {
            float brakeStrength = Mathf.Abs(driveInput);

            serviceBrake =
                brakeTorque *
                brakeStrength;
        }
        else if (
            Mathf.Abs(driveInput) < 0.01f &&
            Mathf.Abs(forwardSpeed) > 0.3f
        )
        {
            serviceBrake =
                coastBrakeTorque;
        }

        frontLeftWheel.brakeTorque = serviceBrake;
        frontRightWheel.brakeTorque = serviceBrake;
        rearLeftWheel.brakeTorque = serviceBrake;
        rearRightWheel.brakeTorque = serviceBrake;

        // Ручник только на заднюю ось
        if (handbrakeInput)
        {
            rearLeftWheel.brakeTorque =
                Mathf.Max(
                    rearLeftWheel.brakeTorque,
                    handbrakeTorque
                );

            rearRightWheel.brakeTorque =
                Mathf.Max(
                    rearRightWheel.brakeTorque,
                    handbrakeTorque
                );
        }
    }

    private void ApplySteering()
    {
        float speed =
            Mathf.Abs(ForwardSpeed);

        float speedT =
            steeringFalloffSpeed > 0f
                ? Mathf.Clamp01(
                    speed /
                    steeringFalloffSpeed
                )
                : 1f;

        float steeringLimit =
            Mathf.Lerp(
                maxSteeringAngle,
                maxSteeringAngle *
                highSpeedSteeringFactor,
                speedT
            );

        float targetAngle =
            steeringInput *
            steeringLimit;

        currentSteeringAngle =
            Mathf.MoveTowards(
                currentSteeringAngle,
                targetAngle,
                steeringSpeed *
                Time.fixedDeltaTime
            );

        frontLeftWheel.steerAngle =
            currentSteeringAngle;

        frontRightWheel.steerAngle =
            currentSteeringAngle;
    }

    private void ApplyTurnAssist()
    {
        if (!IsGrounded)
            return;

        float forwardSpeed = ForwardSpeed;
        float speed = Mathf.Abs(forwardSpeed);

        if (speed < turnAssistMinSpeed)
            return;

        if (Mathf.Abs(steeringInput) < 0.01f)
            return;

        float speedFactor =
            Mathf.InverseLerp(
                turnAssistMinSpeed,
                turnAssistMaxSpeed,
                speed
            );

        // При движении назад направление поворота инвертируется
        float direction =
            forwardSpeed >= 0f ? 1f : -1f;

        // На небольшой скорости помощь заметная,
        // а на высокой уменьшается, чтобы зад не срывало.
        float assistStrength =
            Mathf.Lerp(
                0.75f,
                0.35f,
                speedFactor
            );

        float yawAcceleration =
            steeringInput *
            turnAssist *
            direction *
            assistStrength;

        vehicleBody.AddTorque(
            Vector3.up * yawAcceleration,
            ForceMode.Acceleration
        );
    }

    private void ApplyAntiRoll(
        WheelCollider left,
        WheelCollider right)
    {
        if (
            antiRollForce <= 0f ||
            left == null ||
            right == null
        )
        {
            return;
        }

        float leftTravel =
            GetSuspensionTravel(left);

        float rightTravel =
            GetSuspensionTravel(right);

        float force =
            (leftTravel - rightTravel) *
            antiRollForce;

        if (left.isGrounded)
        {
            vehicleBody.AddForceAtPosition(
                left.transform.up * -force,
                left.transform.position
            );
        }

        if (right.isGrounded)
        {
            vehicleBody.AddForceAtPosition(
                right.transform.up * force,
                right.transform.position
            );
        }
    }

    private static float GetSuspensionTravel(
        WheelCollider wheel)
    {
        if (wheel == null)
            return 1f;

        if (!wheel.isGrounded)
            return 1f;

        if (wheel.suspensionDistance <= 0.001f)
            return 0f;

        wheel.GetGroundHit(
            out WheelHit hit
        );

        return (
            -wheel.transform
                .InverseTransformPoint(
                    hit.point
                ).y
            - wheel.radius
        ) / wheel.suspensionDistance;
    }

    private void UpdateWheelVisuals()
    {
        UpdateWheelVisual(
            frontLeftWheel,
            frontLeftWheelVisual,
            frontLeftWheelOffset
        );

        UpdateWheelVisual(
            frontRightWheel,
            frontRightWheelVisual,
            frontRightWheelOffset
        );

        UpdateWheelVisual(
            rearLeftWheel,
            rearLeftWheelVisual,
            rearLeftWheelOffset
        );

        UpdateWheelVisual(
            rearRightWheel,
            rearRightWheelVisual,
            rearRightWheelOffset
        );
    }

    private static void UpdateWheelVisual(
        WheelCollider wheel,
        Transform visual,
        Quaternion offset)
    {
        if (
            wheel == null ||
            visual == null
        )
        {
            return;
        }

        wheel.GetWorldPose(
            out Vector3 position,
            out Quaternion rotation
        );

        visual.SetPositionAndRotation(
            position,
            rotation * offset
        );
    }

    private static void CaptureWheelOffset(
        WheelCollider wheel,
        Transform visual,
        out Quaternion offset)
    {
        offset = Quaternion.identity;

        if (
            wheel != null &&
            visual != null
        )
        {
            offset =
                Quaternion.Inverse(
                    wheel.transform.rotation
                ) *
                visual.rotation;
        }
    }
}
