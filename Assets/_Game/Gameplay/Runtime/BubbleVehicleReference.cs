using UnityEngine;

namespace BubbleRide.Gameplay
{
    public sealed class BubbleVehicleReference : MonoBehaviour
    {
        public Rigidbody body;
        public BubbleVehicleController controller;
        public Vector3 referenceOffset;
        public Vector3 vehicleSize;
        public Vector3 Position => body.transform.TransformPoint(referenceOffset);
        public float Speed => body.linearVelocity.magnitude;
        public bool Owns(Collider collider) => collider != null &&
            (collider.attachedRigidbody == body || collider.transform.IsChildOf(body.transform));
    }
}
