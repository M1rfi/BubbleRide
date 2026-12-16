using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BubbleRide.Gameplay
{
    // Baked from the existing road meshes. Forecourts are connected through asphalt,
    // rather than joining a parking marker to whichever road vertex is closest.
    [Serializable]
    public sealed class MissionRoadNetwork
    {
        [Serializable] public struct Link { public int a, b; public Link(int a, int b) { this.a = a; this.b = b; } }
        public Vector3[] points = Array.Empty<Vector3>();
        public Link[] links = Array.Empty<Link>();
        public Collider[] surfaces = Array.Empty<Collider>();
        [NonSerialized] List<int>[] neighbours;

        public bool OnRoad(Vector3 point)
        {
            var ray = new Ray(point + Vector3.up * 10, Vector3.down);
            foreach (var surface in surfaces)
                if (surface != null && surface.Raycast(ray, out _, 20)) return true;
            return false;
        }

        public bool RoadSegment(Vector3 a, Vector3 b)
        {
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / .5f));
            for (int i = 0; i <= samples; i++)
                if (!OnRoad(Vector3.Lerp(a, b, (float)i / samples))) return false;
            return true;
        }

        public static MissionRoadNetwork Bake(IEnumerable<MeshFilter> source)
        {
            var meshes = source.Where(m => m.sharedMesh != null && m.GetComponent<Collider>() != null &&
                m.name != "TUNNEL_APPROACH" && m.name != "DOCK_APPROACH").ToArray();
            var network = new MissionRoadNetwork { surfaces = meshes.Select(m => m.GetComponent<Collider>()).ToArray() };
            var nodes = new List<Vector3>(); var edges = new List<Link>(); var courts = new HashSet<int>();
            foreach (var filter in meshes)
            {
                var mesh = filter.sharedMesh; var v = mesh.vertices; var t = mesh.triangles;
                bool ribbon = v.Length % 2 == 0 && t.Length >= 6 && t[0] == 0 && t[1] == 2 && t[2] == 1;
                int first = nodes.Count;
                if (ribbon)
                {
                    for (int i = 0; i < v.Length; i += 2) nodes.Add(filter.transform.TransformPoint((v[i] + v[i + 1]) / 2));
                    for (int i = first + 1; i < nodes.Count; i++) edges.Add(new Link(i - 1, i));
                    if (t.Length == v.Length * 3) edges.Add(new Link(nodes.Count - 1, first));
                }
                else { courts.Add(nodes.Count); nodes.Add(filter.transform.TransformPoint(v[0])); }
            }
            for (int i = 0; i < nodes.Count; i++) for (int j = i + 1; j < nodes.Count; j++)
            {
                float limit = courts.Contains(i) || courts.Contains(j) ? 25 : 3;
                if ((nodes[i] - nodes[j]).sqrMagnitude < limit * limit && network.RoadSegment(nodes[i], nodes[j]))
                    edges.Add(new Link(i, j));
            }
            network.points = nodes.ToArray(); network.links = edges.ToArray();
            return network;
        }

        public Vector3[] Route(Vector3 start, Vector3 end)
        {
            if (points.Length == 0) return Array.Empty<Vector3>();
            // An off-road driver is first guided back to the nearest road node.
            // The road trail itself begins on asphalt, rather than drawing across the lawn.
            if (!OnRoad(start)) start=points.OrderBy(p=>(p-start).sqrMagnitude).First();
            if ((start-end).sqrMagnitude < 144 && RoadSegment(start,end)) return new[]{start,end};
            if (neighbours == null)
            {
                neighbours = points.Select(_ => new List<int>()).ToArray();
                foreach (var link in links) { neighbours[link.a].Add(link.b); neighbours[link.b].Add(link.a); }
            }
            // Only visible asphalt connections qualify, even when a nearer road is across grass.
            int[] Attach(Vector3 p) => Enumerable.Range(0, points.Length)
                .OrderBy(i => (points[i] - p).sqrMagnitude).Take(48)
                .Where(i => RoadSegment(p, points[i])).Take(8).ToArray();
            var starts = Attach(start); var ends = Attach(end);
            if (starts.Length == 0 || ends.Length == 0) return Array.Empty<Vector3>();
            var distances = Enumerable.Repeat(float.PositiveInfinity, points.Length).ToArray();
            var previous = Enumerable.Repeat(-1, points.Length).ToArray();
            var queue = new SortedSet<(float cost, int node)>();
            foreach (int node in starts) { distances[node] = Vector3.Distance(start, points[node]); queue.Add((distances[node], node)); }
            while (queue.Count > 0)
            {
                var item = queue.Min; queue.Remove(item);
                if (item.cost > distances[item.node]) continue;
                foreach (int next in neighbours[item.node])
                {
                    float cost = item.cost + Vector3.Distance(points[item.node], points[next]);
                    if (cost >= distances[next]) continue;
                    distances[next] = cost; previous[next] = item.node; queue.Add((cost, next));
                }
            }
            int last = ends.OrderBy(i => distances[i] + Vector3.Distance(points[i], end)).First();
            if (float.IsInfinity(distances[last])) return Array.Empty<Vector3>();
            var path = new List<Vector3> { end };
            for (int at = last; at >= 0; at = previous[at]) path.Add(points[at]);
            path.Add(start); path.Reverse();
            return path.ToArray();
        }
    }
}
