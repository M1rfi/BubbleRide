using System;
using UnityEngine;

namespace BubbleRide.Gameplay
{
    [Serializable]
    public sealed class MissionPlacement
    {
        public string id;
        public MissionMarkerKind kind;
        public string caption;
        public string roadPath;
        public string landmarkPath;
        public string landmarkGlobalId;
        public string approachSide;
        public Vector3 position;
        public Quaternion rotation = Quaternion.identity;
        public float width = 8, radius = 4.5f;
        public float height = 4.5f;
    }

    [CreateAssetMenu(menuName = "Bubble Ride/Mission Placement")]
    public sealed class BubbleMissionPlacement : ScriptableObject
    {
        public string scenePath;
        public string vehiclePath;
        public string outerRoadPath;
        public int contentRevision;
        public int checkpointRulesRevision;
        public string squidwardPath;
        public string chumAvailability;
        public Vector2[] allowedContour = Array.Empty<Vector2>();
        public MissionPlacement[] placements = Array.Empty<MissionPlacement>();
        public Vector3[] introductionRoute = Array.Empty<Vector3>();
        public Vector3[] deliveryRoute = Array.Empty<Vector3>();
        public Vector3[] ringRoute = Array.Empty<Vector3>();
        public Vector3[] passengerRoute = Array.Empty<Vector3>();
        public Vector3[] sprintRoute = Array.Empty<Vector3>();
        // Explicit stunt apron / launch / flight / landing corridor; not general road routing.
        public Vector3[] sprintJumpRoute = Array.Empty<Vector3>();
    }
}
