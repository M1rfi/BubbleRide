using UnityEngine;

namespace BubbleRide.Gameplay
{
    public enum MissionMarkerKind { Gate, Finish, Station, Stop, Cancel, Collectible }

    public sealed class BubbleMissionMarker : MonoBehaviour
    {
        public string stableId;
        public MissionMarkerKind kind;
        public string caption;
        public string roadBinding;
        public float width = 8;
        public float height = 5;
        public float radius = 4;
        public Transform visual;
        public GameObject captionObject;
        public ParticleSystem pulse;
        public bool requireForward = true;

        public bool Contains(Vector3 position, float inset = 0)
        {
            Vector3 p = transform.InverseTransformPoint(position);
            float r = Mathf.Max(0, radius - inset);
            return p.x * p.x + p.z * p.z <= r * r && p.y >= -0.5f && p.y <= height;
        }

        public bool Crossed(Vector3 previous, Vector3 current, out float fraction, float vehicleMargin = 0)
        {
            var a=transform.InverseTransformPoint(previous);var b=transform.InverseTransformPoint(current);
            if(MissionGeometry.CrossGate(a,b,width+vehicleMargin*2,height,out fraction))return true;
            if(!requireForward)return MissionGeometry.CrossGate(new Vector3(-a.x,a.y,-a.z),new Vector3(-b.x,b.y,-b.z),width+vehicleMargin*2,height,out fraction);
            return false;
        }

        public bool Entered(Vector3 previous, Vector3 current, out float fraction, float inset = 0) =>
            MissionGeometry.EnterZone(transform.InverseTransformPoint(previous), transform.InverseTransformPoint(current), Mathf.Max(0, radius - inset), height, out fraction);

        public void SetVisible(bool visible, bool showCaption = false)
        {
            if (visual != null) visual.gameObject.SetActive(visible);
            if (captionObject != null) captionObject.SetActive(visible && showCaption);
        }

        public void Celebrate() { if (pulse != null) pulse.Play(); }

        void LateUpdate()
        {
            if (captionObject != null && captionObject.activeInHierarchy && Camera.main != null)
            {
                captionObject.transform.rotation = Camera.main.transform.rotation;
                float distance=Vector3.Distance(Camera.main.transform.position,transform.position);
                captionObject.transform.localScale=Vector3.one*Mathf.Clamp(distance/18,.8f,2);
                var text=captionObject.GetComponent<TMPro.TMP_Text>();if(text!=null)text.enabled=distance<45;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.matrix = transform.localToWorldMatrix;
            if (kind == MissionMarkerKind.Gate || kind == MissionMarkerKind.Finish)
                Gizmos.DrawWireCube(new Vector3(0, height / 2, 0), new Vector3(width, height, 0.2f));
            else Gizmos.DrawWireSphere(Vector3.zero, radius);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * 4);
        }
    }

    public static class MissionGeometry
    {
        // Clip a movement segment against the same finite cylinder used by Contains.
        // Fast passes with both frame endpoints outside must still count at their entry time.
        public static bool EnterZone(Vector3 a, Vector3 b, float radius, float height, out float fraction)
        {
            fraction = 0;
            var d = b - a;
            float enter = 0, exit = 1;
            float horizontal = d.x * d.x + d.z * d.z;
            float outside = a.x * a.x + a.z * a.z - radius * radius;
            if (horizontal < .00000001f) { if (outside > 0) return false; }
            else
            {
                float dot = a.x * d.x + a.z * d.z;
                float discriminant = dot * dot - horizontal * outside;
                if (discriminant < 0) return false;
                float root = Mathf.Sqrt(discriminant);
                enter = Mathf.Max(enter, (-dot - root) / horizontal);
                exit = Mathf.Min(exit, (-dot + root) / horizontal);
            }
            if (Mathf.Abs(d.y) < .00000001f) { if (a.y < -.5f || a.y > height) return false; }
            else
            {
                float bottom = (-.5f - a.y) / d.y, top = (height - a.y) / d.y;
                enter = Mathf.Max(enter, Mathf.Min(bottom, top));
                exit = Mathf.Min(exit, Mathf.Max(bottom, top));
            }
            if (enter > exit) return false;
            fraction = Mathf.Clamp01(enter); return true;
        }
        // Only frontward plane crossings whose approach passes through the aperture count.
        public static bool CrossGate(Vector3 a, Vector3 b, float width, float height, out float fraction)
        {
            fraction = 0;
            Vector3 movement = b - a;
            if (a.z > 0 || b.z < 0 || movement.z < 0.001f) return false;
            fraction = -a.z / movement.z;
            Vector3 point = Vector3.Lerp(a, b, fraction);
            return Mathf.Abs(point.x) <= width * 0.5f && point.y >= -0.65f && point.y <= height;
        }

        public static bool BeforeDeadline(double completedAt, double startedAt, float limit) =>
            limit <= 0 || completedAt - startedAt <= limit + 0.000001;

        public static bool Discontinuous(Vector3 a, Vector3 b, Vector3 velocity, float dt) =>
            Vector3.Distance(a, b) > Mathf.Max(2.5f, velocity.magnitude * dt * 2 + 0.75f);
    }
}
