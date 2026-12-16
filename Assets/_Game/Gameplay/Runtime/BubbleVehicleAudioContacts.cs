using UnityEngine;

namespace BubbleRide.Gameplay
{
    public sealed class BubbleVehicleAudioContacts : MonoBehaviour
    {
        public BubbleGameAudio audioController;
        public BubbleVehicleController vehicle;
        public Rigidbody body;
        float nextImpact, airborne, warmup;
        bool wasGrounded, jumpPlayed;
        Vector3 previous;
        void OnEnable() { warmup = .6f; previous = transform.position; airborne = 0; wasGrounded = true; jumpPlayed = false; }
        void FixedUpdate()
        {
            if (vehicle == null || body == null || audioController == null) return;
            bool grounded = vehicle.IsGrounded;
            bool teleported = Vector3.Distance(previous, body.position) > 8;
            previous = body.position;
            if (warmup > 0 || teleported)
            { warmup = teleported ? .4f : warmup - Time.fixedDeltaTime; wasGrounded = grounded; airborne = 0; jumpPlayed = false; return; }
            if (grounded) { airborne = 0; jumpPlayed = false; }
            else
            {
                if (wasGrounded) { airborne = 0; jumpPlayed = false; }
                airborne += Time.fixedDeltaTime;
                if (!jumpPlayed && airborne >= .08f && body.linearVelocity.y > 1 && vehicle.CurrentSpeed > 5)
                { jumpPlayed = true; audioController.Play("S31", false, .7f); }
            }
            wasGrounded = grounded;
        }
        void OnCollisionEnter(Collision collision)
        {
            if (Time.timeScale <= 0 || Time.time < nextImpact) return;
            bool side = false;
            for (int i = 0; i < collision.contactCount; i++)
                if (Mathf.Abs(Vector3.Dot(collision.GetContact(i).normal, Vector3.up)) < .65f) { side = true; break; }
            float speed = collision.relativeVelocity.magnitude;
            if (!side || speed < 1.6f) return;
            nextImpact = Time.time + .65f;
            float impact = Mathf.InverseLerp(1.6f, 12, speed);
            if (audioController != null)
                audioController.Play(speed >= 6.5f ? "S30" : "S28", false, Mathf.Lerp(.3f, .85f, impact));
            BubbleSuitHaptics.Play("vehicle_impact", Mathf.Lerp(.18f, .6f, impact));
        }
    }
}
