using _2DOF;
using BubbleRide.Gameplay;
using UnityEngine;

public class CarTelemetryHandler : MonoBehaviour
{
    private const float Gravity = 9.81f;

    [SerializeField] private Rigidbody rigidbody;

    private SendingData _sendingData;
    private bool _hasPreviousSample;
    private Vector3 _previousPosition;
    private Vector3 _previousVelocity;
    private Vector3 _tilt;
    private readonly MotionPlatformDebugMenu _debugMenu = new();

    private void Awake()
    {
        _sendingData = new SendingData();
    }

    public void OnEnable()
    {
        if (rigidbody == null)
        {
            Debug.LogWarning("Telemetry disabled: assign the vehicle Rigidbody.", this);
            enabled = false;
            return;
        }

        ResetSample();
        _sendingData.SendingStart();
    }

    public void OnDisable()
    {
        _sendingData?.SendingStop();
    }

    private void Update()
    {
        if (_sendingData.Error != null)
        {
            Debug.LogWarning("Telemetry stopped: " + _sendingData.Error.Message, this);
            enabled = false;
            return;
        }

        _debugMenu.HandleInput();
        if (Time.timeScale == 0f) ResetSample();
    }

    private void OnGUI()
    {
        _debugMenu.Draw();
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 position = rigidbody.position;
        Vector3 velocity = rigidbody.linearVelocity;
        Quaternion worldToVehicle = Quaternion.Inverse(rigidbody.rotation);
        Vector3 localVelocity = worldToVehicle * velocity;
        if (!_hasPreviousSample || MissionGeometry.Discontinuous(_previousPosition, position, velocity, dt))
        {
            _tilt = Vector3.zero;
        }
        else
        {
            // Differentiate world velocity first so a turn produces a lateral cue.
            Vector3 localAcceleration = worldToVehicle * ((velocity - _previousVelocity) / dt);
            var target = new Vector3(
                -CueAngle(localAcceleration.z) * _debugMenu.PitchGain.Value,
                0f,
                CueAngle(localAcceleration.x) * _debugMenu.RollGain.Value);
            target = Vector3.ClampMagnitude(target, _debugMenu.TiltLimit.Value);
            float blend = 1f - Mathf.Exp(-dt / _debugMenu.ResponseTime.Value);
            Vector3 nextTilt = Vector3.Lerp(_tilt, target, blend);
            float maxSpeed = _debugMenu.MaxTiltSpeed.Value;
            _tilt = maxSpeed > 0f ? Vector3.MoveTowards(_tilt, nextTilt, maxSpeed * dt) : nextTilt;
            _tilt = Vector3.ClampMagnitude(_tilt, _debugMenu.TiltLimit.Value);
        }

        _hasPreviousSample = true;
        _previousPosition = position;
        _previousVelocity = velocity;
        // Publish pitch and roll cues without a persistent command from absolute heading.
        _sendingData.ObjectTelemetryData.SetSample(_tilt, localVelocity);
    }

    public void ResetSample()
    {
        _hasPreviousSample = false;
        _tilt = Vector3.zero;
        _sendingData.ObjectTelemetryData.Reset();
    }

    private float CueAngle(float acceleration)
    {
        if (Mathf.Abs(acceleration) < _debugMenu.DeadZone.Value) return 0f;
        return Mathf.Atan2(acceleration, Gravity) * Mathf.Rad2Deg;
    }
}
