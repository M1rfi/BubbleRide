using System;
using UnityEngine;

namespace BubbleRide.Gameplay
{
    public enum MissionStageKind { GateSequence, StopAtZone, CollectTargets }
    public enum MissionState { FreeDrive, Arming, Countdown, Active, Result }

    [Serializable]
    public sealed class MissionStage
    {
        public MissionStageKind kind;
        public string instruction;
        public string[] targetIds = Array.Empty<string>();
        // Legacy serialized value retained for old assets/builders; zone arrivals no longer wait.
        [HideInInspector] public float stopSeconds = 1.3f;
        [Min(0)] public int collectCount = 1;
        public bool startsTimer;
    }

    [CreateAssetMenu(menuName = "Bubble Ride/Mission")]
    public sealed class BubbleMissionDefinition : ScriptableObject
    {
        public string stableId;
        public int rulesVersion = 1;
        public string title;
        public string successMessage = "Выполнено!";
        public string stationId;
        public bool introductory;
        public bool balanceProvisional = true;
        [Min(0)] public float timeLimit;
        [Min(0)] public float goldSeconds;
        [Min(0)] public float silverSeconds;
        public MissionStage[] stages = Array.Empty<MissionStage>();
        public string RecordKey => "BubbleRide.Missions." + stableId + ".v" + rulesVersion;
    }
}
