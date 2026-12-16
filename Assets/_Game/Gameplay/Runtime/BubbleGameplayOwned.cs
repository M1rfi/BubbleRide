using UnityEngine;

namespace BubbleRide.Gameplay
{
    // Ownership is explicit; a name alone never grants the builder permission to replace an object.
    public sealed class BubbleGameplayOwned : MonoBehaviour
    {
        public const string BuilderId = "bubble-ride-missions-v1";
        public string owner = BuilderId;
        public string stableId;
        public bool preservePlacement;
        [HideInInspector] public Vector3 lastBuiltPosition;
        [HideInInspector] public Quaternion lastBuiltRotation = Quaternion.identity;
    }
}
