using System.Collections.Generic;
using UnityEngine;

// Builds an invisible collision fence just outside the outer road ring.
// Add to a separate empty GameObject with Position (0,0,0), Rotation (0,0,0), Scale (1,1,1).
public class BubbleRoadOffsetBoundary : MonoBehaviour
{
    [Header("1. Outer road only (not the whole road network)")]
    public Transform outerRoad;

    [Header("2. Distance from the outside edge of that road")]
    [Min(0f)] public float offset = 4f;

    [Header("3. Wall")]
    [Min(0.5f)] public float segmentLength = 5f;
    [Min(0.1f)] public float thickness = 1.5f;
    [Min(0.5f)] public float height = 8f;

    [Header("4. Optional opening for the road entrance")]
    public bool leaveEntranceGap = true;
    [Min(1f)] public float entranceWidth = 10f;
    [Tooltip("Optional: place an empty object near the entrance. If empty, the opening is on the -Z (south) side.")]
    public Transform entranceMarker;

    private const string GeneratedName = "GENERATED_ROAD_OFFSET_BOUNDARY";

    [ContextMenu("Generate Boundary")]
    public void GenerateBoundary()
    {
        if (outerRoad == null)
        {
            Debug.LogWarning("BubbleRoadOffsetBoundary: assign Outer Road first.", this);
            return;
        }

        var roadPoints = new List<Vector2>();
        float bottomY = float.PositiveInfinity;

        foreach (MeshFilter filter in outerRoad.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh mesh = filter.sharedMesh;
            if (mesh == null) continue;

            Matrix4x4 matrix = filter.transform.localToWorldMatrix;
            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector3 world = matrix.MultiplyPoint3x4(vertex);
                roadPoints.Add(new Vector2(world.x, world.z));
                if (world.y < bottomY) bottomY = world.y;
            }
        }

        if (roadPoints.Count < 3)
        {
            Debug.LogWarning("BubbleRoadOffsetBoundary: no road meshes found under Outer Road. Select the parent of the OUTER road pieces.", this);
            return;
        }

        List<Vector2> hull = BuildConvexHull(roadPoints);
        if (hull.Count < 3)
        {
            Debug.LogWarning("BubbleRoadOffsetBoundary: cannot build an outline from this road.", this);
            return;
        }

        List<Vector2> outline = ExpandHull(hull, offset);
        List<Vector2> ring = Subdivide(outline, segmentLength);

        float[] starts = new float[ring.Count];
        float[] lengths = new float[ring.Count];
        float perimeter = 0f;
        for (int i = 0; i < ring.Count; i++)
        {
            starts[i] = perimeter;
            lengths[i] = Vector2.Distance(ring[i], ring[(i + 1) % ring.Count]);
            perimeter += lengths[i];
        }

        // Find the part of the boundary nearest to the entrance marker,
        // or to the negative-Z edge if no marker was assigned.
        float gapCenter = 0f;
        float bestScore = float.PositiveInfinity;
        Vector2 entrance = entranceMarker != null
            ? new Vector2(entranceMarker.position.x, entranceMarker.position.z)
            : Vector2.zero;

        for (int i = 0; i < ring.Count; i++)
        {
            Vector2 a = ring[i];
            Vector2 b = ring[(i + 1) % ring.Count];
            Vector2 middle = (a + b) * 0.5f;
            float score = entranceMarker != null
                ? (middle - entrance).sqrMagnitude
                : middle.y; // XZ plane: smallest Z is the south side.

            if (score < bestScore)
            {
                bestScore = score;
                gapCenter = starts[i] + lengths[i] * 0.5f;
            }
        }

        ClearBoundary();

        GameObject root = new GameObject(GeneratedName);
        root.transform.SetParent(transform, false);
        root.layer = gameObject.layer;

        int built = 0;
        for (int i = 0; i < ring.Count; i++)
        {
            float middleDistance = starts[i] + lengths[i] * 0.5f;
            float distanceToGap = Mathf.Abs(middleDistance - gapCenter);
            distanceToGap = Mathf.Min(distanceToGap, perimeter - distanceToGap);
            if (leaveEntranceGap && distanceToGap < entranceWidth * 0.5f) continue;

            Vector2 a = ring[i];
            Vector2 b = ring[(i + 1) % ring.Count];
            Vector2 direction = b - a;
            if (direction.sqrMagnitude < 0.00001f) continue;

            GameObject wall = new GameObject("Wall_" + (++built).ToString("00"));
            wall.layer = gameObject.layer;
            wall.transform.SetParent(root.transform, false);
            wall.transform.position = new Vector3((a.x + b.x) * 0.5f,
                                                   bottomY + height * 0.5f,
                                                   (a.y + b.y) * 0.5f);
            wall.transform.rotation = Quaternion.Euler(0f,
                Mathf.Atan2(-direction.y, direction.x) * Mathf.Rad2Deg, 0f);

            BoxCollider box = wall.AddComponent<BoxCollider>();
            box.size = new Vector3(direction.magnitude + 0.15f, height, thickness);
            box.isTrigger = false;
        }

        Debug.Log($"BubbleRoadOffsetBoundary: generated {built} simple walls, offset {offset:F1} m.", this);
    }

    [ContextMenu("Clear Boundary")]
    public void ClearBoundary()
    {
        Transform old = transform.Find(GeneratedName);
        if (old == null) return;
        if (Application.isPlaying) Destroy(old.gameObject);
        else DestroyImmediate(old.gameObject);
    }

    // Monotone-chain convex hull: good for the approximately round/convex outer ring.
    private static List<Vector2> BuildConvexHull(List<Vector2> points)
    {
        points.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        var unique = new List<Vector2>();
        foreach (Vector2 p in points)
            if (unique.Count == 0 || (p - unique[unique.Count - 1]).sqrMagnitude > 0.000001f)
                unique.Add(p);

        if (unique.Count < 3) return unique;
        var lower = new List<Vector2>();
        foreach (Vector2 p in unique)
        {
            while (lower.Count >= 2 && Cross(lower[lower.Count - 2], lower[lower.Count - 1], p) <= 0f)
                lower.RemoveAt(lower.Count - 1);
            lower.Add(p);
        }

        var upper = new List<Vector2>();
        for (int i = unique.Count - 1; i >= 0; i--)
        {
            Vector2 p = unique[i];
            while (upper.Count >= 2 && Cross(upper[upper.Count - 2], upper[upper.Count - 1], p) <= 0f)
                upper.RemoveAt(upper.Count - 1);
            upper.Add(p);
        }

        lower.RemoveAt(lower.Count - 1);
        upper.RemoveAt(upper.Count - 1);
        lower.AddRange(upper);
        return lower; // Counter-clockwise.
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 c)
    {
        Vector2 ab = b - a;
        Vector2 ac = c - a;
        return ab.x * ac.y - ab.y * ac.x;
    }

    private static List<Vector2> ExpandHull(List<Vector2> hull, float distance)
    {
        var expanded = new List<Vector2>(hull.Count);
        for (int i = 0; i < hull.Count; i++)
        {
            Vector2 p0 = hull[(i - 1 + hull.Count) % hull.Count];
            Vector2 p1 = hull[i];
            Vector2 p2 = hull[(i + 1) % hull.Count];
            Vector2 e0 = (p1 - p0).normalized;
            Vector2 e1 = (p2 - p1).normalized;
            Vector2 n0 = new Vector2(e0.y, -e0.x);
            Vector2 n1 = new Vector2(e1.y, -e1.x);
            Vector2 bisector = (n0 + n1).normalized;
            float factor = Mathf.Max(0.25f, Vector2.Dot(bisector, n1));
            expanded.Add(p1 + bisector * (distance / factor));
        }
        return expanded;
    }

    // Resample by total perimeter, so a dense imported mesh will not create
    // hundreds of tiny colliders.
    private static List<Vector2> Subdivide(List<Vector2> polygon, float maxLength)
    {
        int count = polygon.Count;
        var distances = new float[count];
        float perimeter = 0f;
        for (int i = 0; i < count; i++)
        {
            distances[i] = Vector2.Distance(polygon[i], polygon[(i + 1) % count]);
            perimeter += distances[i];
        }

        int pieces = Mathf.Clamp(Mathf.CeilToInt(perimeter / maxLength), 12, 256);
        float step = perimeter / pieces;
        var result = new List<Vector2>(pieces);
        float walked = 0f;
        int edge = 0;

        for (int i = 0; i < pieces; i++)
        {
            float target = step * i;
            while (edge < count - 1 && walked + distances[edge] < target)
            {
                walked += distances[edge];
                edge++;
            }

            float t = distances[edge] > 0.00001f
                ? Mathf.Clamp01((target - walked) / distances[edge]) : 0f;
            result.Add(Vector2.Lerp(polygon[edge], polygon[(edge + 1) % count], t));
        }
        return result;
    }

    // Select the generator GameObject to see the invisible wall in Scene View.
    private void OnDrawGizmosSelected()
    {
        Transform root = transform.Find(GeneratedName);
        if (root == null) return;

        Gizmos.color = Color.green;
        Matrix4x4 before = Gizmos.matrix;
        foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>())
        {
            Gizmos.matrix = box.transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
        }
        Gizmos.matrix = before;
    }
}
