using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BubbleRide.Gameplay
{
    internal sealed class BubbleVehicleRecovery : MonoBehaviour
    {
        const float Clearance = .08f;
        const float MinimumUpright = .94f;
        const float NoticeDelay = 2f;
        const float RecoveryDelay = 3f;
        const float EscapeDistance = 1.5f;
        const float StallTravelSquared = .36f;
        const string ReturningNotice = "Возвращение на дорогу…";

        enum Stall { None, Overturned, Blocked }
        readonly List<Pose> recent = new(24);
        readonly HashSet<Collider> roadSurfaces = new();
        readonly Collider[] overlaps = new Collider[32];
        readonly RaycastHit[] groundHits = new RaycastHit[16];
        BubbleMissionRunner runner;
        BubbleGameMenus menus;
        BubbleVehicleReference vehicle;
        Rigidbody body;
        BoxCollider hull;
        WheelCollider[] wheels;
        CarTelemetryHandler telemetry;
        Vector3 hullOffset, hullExtents, vehicleOffset;
        Quaternion hullRotation;
        Vector3[] wheelOffsets;
        PhysicsScene physics;
        Pose? spawn;
        float nextSample;
        float stalledFor, retryAt;
        Vector3 stallOrigin;
        Stall stall;
        Coroutine transition;
        Camera coveredCamera;
        int viewMask;
        CameraClearFlags viewClear;
        Color viewBackground;
        float unavailableUntil;

        public string Notice => stalledFor >= NoticeDelay || transition != null ? ReturningNotice :
            Time.time < unavailableUntil ? "Нет свободной точки для возврата" : null;

        public bool Initialize(BubbleGameMenus gameMenus)
        {
            menus = gameMenus;
            runner = gameMenus.runner;
            vehicle = runner.vehicle;
            body = vehicle != null ? vehicle.body : null;
            if (body == null || vehicle.controller == null || runner.roadNetwork?.surfaces == null) return false;
            hull = body.GetComponentInChildren<BoxCollider>();
            wheels = body.GetComponentsInChildren<WheelCollider>();
            if (hull == null || wheels.Length != 4) return false;

            roadSurfaces.UnionWith(runner.roadNetwork.surfaces);
            physics = body.gameObject.scene.GetPhysicsScene();
            telemetry = body.GetComponent<CarTelemetryHandler>();
            var inverseRotation = Quaternion.Inverse(body.rotation);
            hullOffset = inverseRotation * (hull.transform.TransformPoint(hull.center) - body.position);
            hullRotation = inverseRotation * hull.transform.rotation;
            var scale = hull.transform.lossyScale;
            hullExtents = Vector3.Scale(hull.size * .5f,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            vehicleOffset = inverseRotation * (vehicle.Position - body.position);
            wheelOffsets = new Vector3[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
                wheelOffsets[i] = inverseRotation * (wheels[i].transform.TransformPoint(wheels[i].center) - body.position);

            var initial = new Pose(body.position, body.rotation);
            if (IsSafe(initial)) spawn = initial;
            menus.ScreenChanged += OnScreenChanged;
            return true;
        }

        void OnDisable() => CancelRecovery();

        void OnDestroy()
        {
            if (menus != null) menus.ScreenChanged -= OnScreenChanged;
        }

        void OnScreenChanged(BubbleMenuScreen previous, BubbleMenuScreen current)
        {
            if (current != BubbleMenuScreen.Driving) CancelRecovery();
        }

        void CancelRecovery()
        {
            if (transition != null) StopCoroutine(transition);
            transition = null;
            RestoreView();
            ClearStall();
            retryAt = unavailableUntil = 0;
        }

        void FixedUpdate()
        {
            if (body == null || hull == null || menus.Screen != BubbleMenuScreen.Driving || body.isKinematic) return;
            if (transition != null) return;
            if (Time.fixedTime >= nextSample) RememberRoadPose();
            if (Time.time < retryAt) return;

            var currentStall = DetectStall();
            if (currentStall == Stall.None)
            {
                ClearStall();
                return;
            }
            if (currentStall != stall || (currentStall == Stall.Blocked && MadeProgress()))
            {
                stall = currentStall;
                stallOrigin = body.position;
                stalledFor = 0;
            }
            stalledFor += Time.fixedDeltaTime;
            if (stalledFor < RecoveryDelay) return;

            Physics.SyncTransforms();
            bool needsDistance = stall == Stall.Blocked;
            if (!TryFindDestination(needsDistance, out var pose))
            {
                DelayRetry();
                return;
            }
            transition = StartCoroutine(RepositionBehindBlackout(pose, stall, needsDistance));
        }

        Stall DetectStall()
        {
            if ((body.rotation * Vector3.up).y < .5f)
                return Stall.Overturned;

            var input = vehicle.controller;
            // A deliberate stop, braking with the handbrake or normal off-road travel is not a stall.
            bool tryingToDrive = !input.HandbrakeInput &&
                Mathf.Max(input.ThrottleInput, input.BrakeReverseInput) > .35f &&
                body.linearVelocity.sqrMagnitude < 4f;
            return tryingToDrive ? Stall.Blocked : Stall.None;
        }

        // Wheel and collision jitter can produce a nonzero instantaneous speed without an escape.
        bool MadeProgress() => (body.position - stallOrigin).sqrMagnitude > StallTravelSquared;

        void ClearStall()
        {
            stall = Stall.None;
            stalledFor = 0;
        }

        void DelayRetry()
        {
            ClearStall();
            unavailableUntil = Time.time + 1.5f;
            retryAt = unavailableUntil;
        }

        void RememberRoadPose()
        {
            nextSample = Time.fixedTime + .2f;
из            var current = new Pose(body.position, body.rotation);
            if (recent.Count > 0 && (recent[recent.Count - 1].position - current.position).sqrMagnitude < 4f)
                return;
            foreach (var wheel in wheels)
                if (!wheel.GetGroundHit(out var hit) || !roadSurfaces.Contains(hit.collider)) return;
            if (!IsSafe(current)) return;
            if (recent.Count == recent.Capacity) recent.RemoveAt(0);
            recent.Add(current);
        }

        bool TryFindDestination(bool needsDistance, out Pose pose)
        {
            for (int i = recent.Count - 1; i >= 0; i--)
            {
                pose = recent[i];
                if (IsEligible(pose, needsDistance)) return true;
            }
            if (spawn.HasValue)
            {
                pose = spawn.Value;
                if (IsEligible(pose, needsDistance)) return true;
            }

            // A car can get stuck before it has driven far enough to record a second pose.
            var anchor = recent.Count > 0 ? recent[recent.Count - 1] : spawn;
            if (needsDistance && anchor.HasValue)
            {
                var last = anchor.Value;
                var forward = last.rotation * Vector3.forward * 3.5f;
                var lateral = last.rotation * Vector3.right * 3.5f;
                foreach (var offset in new[] { -forward, lateral, -lateral, forward })
                {
                    pose = new Pose(last.position + offset, last.rotation);
                    if (IsEligible(pose, true)) return true;
                }
            }
            pose = default;
            return false;
        }

        bool IsEligible(Pose pose, bool needsDistance) =>
            (!needsDistance || Vector3.ProjectOnPlane(pose.position - body.position, Vector3.up).sqrMagnitude >=
                EscapeDistance * EscapeDistance) && IsSafe(pose);

        IEnumerator RepositionBehindBlackout(Pose pose, Stall reason, bool needsDistance)
        {
            CoverView();
            try
            {
                yield return new WaitForSeconds(.12f);
                if (DetectStall() != reason || (reason == Stall.Blocked && MadeProgress())) yield break;
                Physics.SyncTransforms();
                if (!IsEligible(pose, needsDistance))
                {
                    DelayRetry();
                    yield break;
                }
                Reposition(pose);
                retryAt = Time.time + .5f;
                yield return new WaitForSeconds(.12f);
            }
            finally
            {
                RestoreView();
                ClearStall();
                transition = null;
            }
        }

        void CoverView()
        {
            coveredCamera = Camera.main;
            if (coveredCamera == null) return;
            viewMask = coveredCamera.cullingMask;
            viewClear = coveredCamera.clearFlags;
            viewBackground = coveredCamera.backgroundColor;
            coveredCamera.cullingMask = 0;
            coveredCamera.clearFlags = CameraClearFlags.SolidColor;
            coveredCamera.backgroundColor = Color.black;
        }

        void RestoreView()
        {
            if (coveredCamera == null) return;
            coveredCamera.cullingMask = viewMask;
            coveredCamera.clearFlags = viewClear;
            coveredCamera.backgroundColor = viewBackground;
            coveredCamera = null;
        }

        void Reposition(Pose pose)
        {
            vehicle.controller.SetInput(0, 0, 0, false);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            // Reset the immediate pose as well as the rigidbody pose so interpolation doesn't sweep the camera.
            body.transform.SetPositionAndRotation(pose.position, pose.rotation);
            body.position = pose.position;
            body.rotation = pose.rotation;
            Physics.SyncTransforms();
            telemetry?.ResetSample();
            runner.NotifyVehicleRepositioned(vehicle.Position);
        }

        bool IsSafe(Pose pose)
        {
            if ((pose.rotation * Vector3.up).y < MinimumUpright ||
                !runner.CanRecoverAt(pose.position + pose.rotation * vehicleOffset))
                return false;

            int count = physics.OverlapBox(pose.position + pose.rotation * hullOffset,
                hullExtents + Vector3.one * Clearance, overlaps, pose.rotation * hullRotation,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            if (count == overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (!vehicle.Owns(overlaps[i]) && !Physics.GetIgnoreLayerCollision(hull.gameObject.layer, overlaps[i].gameObject.layer))
                    return false;

            for (int i = 0; i < wheels.Length; i++)
            {
                var wheel = wheels[i];
                var origin = pose.position + pose.rotation * wheelOffsets[i] + Vector3.up * .15f;
                float reach = wheel.radius + wheel.suspensionDistance + .25f;
                int hits = physics.Raycast(origin, Vector3.down, groundHits, reach,
                    Physics.AllLayers, QueryTriggerInteraction.Ignore);
                if (hits == groundHits.Length) return false;
                var nearest = new RaycastHit();
                nearest.distance = float.PositiveInfinity;
                for (int j = 0; j < hits; j++)
                {
                    var hit = groundHits[j];
                    if (vehicle.Owns(hit.collider) ||
                        Physics.GetIgnoreLayerCollision(wheel.gameObject.layer, hit.collider.gameObject.layer)) continue;
                    if (hit.distance < nearest.distance) nearest = hit;
                }
                if (nearest.collider == null || nearest.distance < .15f ||
                    nearest.normal.y < MinimumUpright || !roadSurfaces.Contains(nearest.collider))
                    return false;
            }
            return true;
        }
    }
}
