using UnityEngine;

public class BubbleWorldBoundary : MonoBehaviour
{
    [Header("Auto Fit")]
    [Tooltip("Drag the ground object (or its parent) here.")]
    public Transform areaTarget;

    [Tooltip("Positive = outside the ground; negative = move the boundary inside the ground (e.g. -1).")]
    public float padding = 0f;

    [Header("Boundary Size")]
    [Min(1f)] public float width = 120f;
    [Min(1f)] public float depth = 120f;

    [Header("Walls")]
    [Min(0.1f)] public float wallThickness = 2f;
    [Min(0.5f)] public float wallHeight = 8f;

    [Header("Boundary Center")]
    public Vector3 centerOffset = Vector3.zero;

    [Header("Physics")]
    public bool isTrigger = false;

    private const string GeneratedRootName = "GENERATED_BOUNDARY_WALLS";

    [ContextMenu("Fit To Target And Generate")]
    public void FitToTargetAndGenerate()
    {
        if (areaTarget == null)
        {
            Debug.LogWarning("BubbleWorldBoundary: assign Area Target first.", this);
            return;
        }

        if (!TryGetTargetBounds(areaTarget, out Bounds bounds))
        {
            Debug.LogWarning("BubbleWorldBoundary: Area Target has no Renderer or Collider.", this);
            return;
        }

        // This boundary is intended for a horizontal, axis-aligned ground plane.
        Vector3 center = transform.InverseTransformPoint(bounds.center);
        Vector3 bottom = transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
        centerOffset = new Vector3(center.x, bottom.y, center.z);
        width = Mathf.Max(1f, bounds.size.x + padding * 2f);
        depth = Mathf.Max(1f, bounds.size.z + padding * 2f);
        GenerateBoundary();
    }

    [ContextMenu("Generate Boundary")]
    public void GenerateBoundary()
    {
        ClearBoundary();

        GameObject root = new GameObject(GeneratedRootName);
        root.transform.SetParent(transform, false);
        root.transform.localPosition = centerOffset;
        root.transform.localRotation = Quaternion.identity;
        root.transform.localScale = Vector3.one;

        float hx = width * 0.5f;
        float hz = depth * 0.5f;
        float y = wallHeight * 0.5f;
        float t = wallThickness;

        CreateWall(root.transform, "Boundary_North", new Vector3(0f, y, hz + t * 0.5f), new Vector3(width + t * 2f, wallHeight, t));
        CreateWall(root.transform, "Boundary_South", new Vector3(0f, y, -hz - t * 0.5f), new Vector3(width + t * 2f, wallHeight, t));
        CreateWall(root.transform, "Boundary_East", new Vector3(hx + t * 0.5f, y, 0f), new Vector3(t, wallHeight, depth));
        CreateWall(root.transform, "Boundary_West", new Vector3(-hx - t * 0.5f, y, 0f), new Vector3(t, wallHeight, depth));

        Debug.Log($"BubbleWorldBoundary: walls generated: {width:F1} x {depth:F1}", this);
    }

    [ContextMenu("Clear Boundary")]
    public void ClearBoundary()
    {
        Transform previous = transform.Find(GeneratedRootName);
        if (previous == null) return;

        if (Application.isPlaying) Destroy(previous.gameObject);
        else DestroyImmediate(previous.gameObject);
    }

    private void CreateWall(Transform parent, string name, Vector3 localPosition, Vector3 size)
    {
        GameObject wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.localPosition = localPosition;
        BoxCollider collider = wall.AddComponent<BoxCollider>();
        collider.size = size;
        collider.isTrigger = isTrigger;
    }

    private bool TryGetTargetBounds(Transform target, out Bounds bounds)
    {
        Transform generatedRoot = transform.Find(GeneratedRootName);
        bool found = false;
        bounds = new Bounds(target.position, Vector3.zero);

        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>(true))
        {
            if (generatedRoot != null && renderer.transform.IsChildOf(generatedRoot)) continue;
            if (!found) { bounds = renderer.bounds; found = true; }
            else bounds.Encapsulate(renderer.bounds);
        }
        if (found) return true;

        foreach (Collider collider in target.GetComponentsInChildren<Collider>(true))
        {
            if (generatedRoot != null && collider.transform.IsChildOf(generatedRoot)) continue;
            if (!collider.enabled || !collider.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = collider.bounds; found = true; }
            else bounds.Encapsulate(collider.bounds);
        }
        return found;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 center = centerOffset + new Vector3(0f, wallHeight * 0.5f, 0f);
        Gizmos.DrawWireCube(center, new Vector3(width, wallHeight, depth));
    }
}
