using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public sealed class BubbleChaseCamera : MonoBehaviour
{
    [Header("Target")]
    [SerializeField]
    private Transform target;

    [SerializeField]
    private BubbleVehicleController vehicle;

    [Header("Follow")]
    [SerializeField]
    private float normalDistance = 7.5f;

    [SerializeField]
    private float highSpeedDistance = 9.5f;

    [SerializeField]
    private float height = 3.2f;

    [SerializeField]
    private float lookHeight = 1.2f;

    [SerializeField]
    private float lookAheadAtSpeed = 1.8f;

    [SerializeField]
    private float steeringLookOffset = 1.0f;

    [Header("Smoothing")]
    [SerializeField]
    private float positionSmooth = 8f;

    [SerializeField]
    private float rotationSmooth = 10f;

    [Header("Speed Effects")]
    [SerializeField]
    private float speedForMaxEffect = 20f;

    [SerializeField]
    private float normalFov = 60f;

    [SerializeField]
    private float highSpeedFov = 69f;

    [SerializeField]
    private float fovSmooth = 5f;

    [Header("Mouse Orbit")]
    [SerializeField]
    private float mouseSensitivity = 0.18f;

    [SerializeField]
    private float recenterDelay = 1f;

    [SerializeField]
    private float recenterSpeed = 4f;

    [SerializeField]
    private bool requireRightMouseButton = true;

    [Header("Collision")]
    [SerializeField]
    private float collisionRadius = 0.3f;

    [SerializeField]
    private float collisionPadding = 0.2f;

    [SerializeField]
    private LayerMask collisionMask = ~0;

    private Camera cameraComponent;
    private Rigidbody targetBody;

    private float orbitYaw;
    private float recenterTimer;

    private readonly RaycastHit[] collisionHits =
        new RaycastHit[16];

    private void Awake()
    {
        cameraComponent =
            GetComponent<Camera>();

        ResolveTarget();
    }

    private void Start()
    {
        if (target == null)
            return;

        orbitYaw =
            target.eulerAngles.y;

        SnapBehindTarget();

        if (cameraComponent != null)
        {
            cameraComponent.fieldOfView =
                normalFov;
        }
    }

    private void LateUpdate()
    {
        ResolveTarget();

        if (target == null)
            return;

        HandleMouseOrbit();
        HandleRecenter();
        UpdateCamera();
    }

    private void ResolveTarget()
    {
        if (vehicle != null)
        {
            target = vehicle.transform;

            if (targetBody == null)
            {
                targetBody =
                    vehicle.GetComponent<Rigidbody>();
            }

            return;
        }

        if (target != null)
        {
            if (vehicle == null)
            {
                vehicle =
                    target.GetComponent<BubbleVehicleController>();
            }

            if (targetBody == null)
            {
                targetBody =
                    target.GetComponent<Rigidbody>();
            }

            return;
        }

        vehicle =
            FindFirstObjectByType<BubbleVehicleController>();

        if (vehicle != null)
        {
            target = vehicle.transform;
            targetBody =
                vehicle.GetComponent<Rigidbody>();
        }
    }

    private void UpdateCamera()
    {
        float speed =
            GetSpeed();

        float speed01 =
            speedForMaxEffect > 0f
                ? Mathf.Clamp01(
                    speed /
                    speedForMaxEffect
                )
                : 0f;

        float distance =
            Mathf.Lerp(
                normalDistance,
                highSpeedDistance,
                speed01
            );

        float steering =
            vehicle != null
                ? vehicle.SteeringInput
                : 0f;

        Vector3 anchor =
            target.position +
            Vector3.up * lookHeight;

        // На скорости немного смотрим вперёд.
        anchor +=
            target.forward *
            lookAheadAtSpeed *
            speed01;

        // Камера слегка смотрит внутрь поворота.
        anchor +=
            target.right *
            steering *
            steeringLookOffset;

        Quaternion orbitRotation =
            Quaternion.Euler(
                0f,
                orbitYaw,
                0f
            );

        Vector3 desiredPosition =
            target.position +
            Vector3.up * height +
            orbitRotation *
            Vector3.back *
            distance;

        desiredPosition =
            ApplyCameraCollision(
                anchor,
                desiredPosition
            );

        float positionT =
            1f -
            Mathf.Exp(
                -positionSmooth *
                Time.deltaTime
            );

        transform.position =
            Vector3.Lerp(
                transform.position,
                desiredPosition,
                positionT
            );

        Vector3 lookDirection =
            anchor -
            transform.position;

        if (
            lookDirection.sqrMagnitude >
            0.001f
        )
        {
            Quaternion desiredRotation =
                Quaternion.LookRotation(
                    lookDirection,
                    Vector3.up
                );

            float rotationT =
                1f -
                Mathf.Exp(
                    -rotationSmooth *
                    Time.deltaTime
                );

            transform.rotation =
                Quaternion.Slerp(
                    transform.rotation,
                    desiredRotation,
                    rotationT
                );
        }

        if (cameraComponent != null)
        {
            float targetFov =
                Mathf.Lerp(
                    normalFov,
                    highSpeedFov,
                    speed01
                );

            float fovT =
                1f -
                Mathf.Exp(
                    -fovSmooth *
                    Time.deltaTime
                );

            cameraComponent.fieldOfView =
                Mathf.Lerp(
                    cameraComponent.fieldOfView,
                    targetFov,
                    fovT
                );
        }
    }

    private void HandleMouseOrbit()
    {
        Mouse mouse =
            Mouse.current;

        if (mouse == null)
            return;

        if (
            requireRightMouseButton &&
            !mouse.rightButton.isPressed
        )
        {
            return;
        }

        Vector2 mouseDelta =
            mouse.delta.ReadValue();

        if (
            Mathf.Abs(mouseDelta.x) <
            0.01f
        )
        {
            return;
        }

        orbitYaw +=
            mouseDelta.x *
            mouseSensitivity;

        recenterTimer =
            recenterDelay;
    }

    private void HandleRecenter()
    {
        if (recenterTimer > 0f)
        {
            recenterTimer -=
                Time.deltaTime;

            return;
        }

        float targetYaw =
            target.eulerAngles.y;

        float recenterT =
            1f -
            Mathf.Exp(
                -recenterSpeed *
                Time.deltaTime
            );

        orbitYaw =
            Mathf.LerpAngle(
                orbitYaw,
                targetYaw,
                recenterT
            );
    }

    private Vector3 ApplyCameraCollision(
        Vector3 anchor,
        Vector3 desiredPosition)
    {
        Vector3 direction =
            desiredPosition -
            anchor;

        float distance =
            direction.magnitude;

        if (distance < 0.001f)
            return desiredPosition;

        direction /= distance;

        int hitCount =
            Physics.SphereCastNonAlloc(
                anchor,
                collisionRadius,
                direction,
                collisionHits,
                distance,
                collisionMask,
                QueryTriggerInteraction.Ignore
            );

        float closestDistance =
            distance;

        bool foundObstacle =
            false;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit =
                collisionHits[i];

            if (hit.collider == null)
                continue;

            Transform hitTransform =
                hit.collider.transform;

            if (IsPartOfTarget(hitTransform))
                continue;

            if (hit.distance < closestDistance)
            {
                closestDistance =
                    hit.distance;

                foundObstacle =
                    true;
            }
        }

        if (!foundObstacle)
            return desiredPosition;

        return anchor +
            direction *
            Mathf.Max(
                0.5f,
                closestDistance -
                collisionPadding
            );
    }

    private bool IsPartOfTarget(
        Transform other)
    {
        if (
            target == null ||
            other == null
        )
        {
            return false;
        }

        return
            other == target ||
            other.IsChildOf(target);
    }

    private float GetSpeed()
    {
        if (vehicle != null)
            return vehicle.CurrentSpeed;

        if (targetBody != null)
        {
            Vector3 velocity =
                targetBody.linearVelocity;

            velocity.y = 0f;

            return velocity.magnitude;
        }

        return 0f;
    }

    private void SnapBehindTarget()
    {
        Quaternion rotation =
            Quaternion.Euler(
                0f,
                orbitYaw,
                0f
            );

        transform.position =
            target.position +
            Vector3.up * height +
            rotation *
            Vector3.back *
            normalDistance;

        Vector3 anchor =
            target.position +
            Vector3.up * lookHeight;

        transform.rotation =
            Quaternion.LookRotation(
                anchor -
                transform.position,
                Vector3.up
            );
    }

    public void SetTarget(
        BubbleVehicleController newVehicle)
    {
        vehicle = newVehicle;

        target =
            newVehicle != null
                ? newVehicle.transform
                : null;

        targetBody =
            newVehicle != null
                ? newVehicle.GetComponent<Rigidbody>()
                : null;

        if (target != null)
        {
            orbitYaw =
                target.eulerAngles.y;

            SnapBehindTarget();
        }
    }
}