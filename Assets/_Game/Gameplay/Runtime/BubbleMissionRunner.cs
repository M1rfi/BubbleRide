using System;
using System.Collections.Generic;
using UnityEngine;

namespace BubbleRide.Gameplay
{
    [Serializable] public sealed class MissionNavigationRoute { public string missionId, targetId; public Vector3[] points; }
    public enum MissionResultReason { None, Success, Timeout, Cancelled }
    public struct MissionResultSnapshot
    {
        public MissionResultReason reason;
        public float elapsed, best;
        public bool timed, newRecord;
        public string medal;
        public int medalRank;
    }
    public sealed class BubbleMissionRunner : MonoBehaviour
    {
        public BubbleVehicleReference vehicle;
        public BubbleMissionDefinition[] missions = Array.Empty<BubbleMissionDefinition>();
        public BubbleMissionMarker[] markers = Array.Empty<BubbleMissionMarker>();
        public string cancellationId;
        public bool unlockAll = true;
        public MissionNavigationRoute[] navigationRoutes = Array.Empty<MissionNavigationRoute>();
        public MissionRoadNetwork roadNetwork = new MissionRoadNetwork();
        public float startSpeed = 2;
        public float stopSpeed = 0.8f;
        public float armingSeconds = 1.2f;
        public float countdownSeconds = 3;

        public MissionState State { get; private set; }
        public BubbleMissionDefinition Current { get; private set; }
        public BubbleMissionMarker Target { get; private set; }
        public string Objective { get; private set; } = "Подъедь к станции и остановись";
        public string ResultText { get; private set; }
        public float HoldProgress { get; private set; }
        public int StageIndex { get; private set; }
        public int TargetIndex { get; private set; }
        public bool TimerStarted { get; private set; }
        public bool Success { get; private set; }
        public int ResetCount { get; private set; }
        public MissionResultSnapshot Result { get; private set; }
        public event Action<MissionResultSnapshot> MissionFinished;
        public event Action<MissionSoundCue> SoundCue;
        public int CheckpointsPassed { get; private set; }
        public float CheckpointFlashUntil { get; private set; }
        public float CancellationProgress => Mathf.Clamp01(cancelHold / 2f);
        public bool InsideTarget => Target != null && vehicle != null && Target.Contains(vehicle.Position, VehicleInset);
        public bool WaitingForStationExit => Target != null && needsExit.Contains(Target.stableId);
        public MissionStage CurrentStage => Current != null && StageIndex < Current.stages.Length ? Current.stages[StageIndex] : null;
        public float Elapsed => TimerStarted ? (float)((State == MissionState.Result ? resultAt : sampledAt) - startedAt) : 0;
        public float Remaining => Current == null || Current.timeLimit <= 0 ? 0 : Mathf.Max(0, Current.timeLimit - Elapsed);
        public float CountdownRemaining => Mathf.Max(0, countdownSeconds - preparation);

        readonly Dictionary<string, BubbleMissionMarker> lookup = new Dictionary<string, BubbleMissionMarker>();
        readonly HashSet<string> needsExit = new HashSet<string>();
        readonly HashSet<string> collected = new HashSet<string>();
        Vector3 previous;
        bool hasPrevious;
        float hold, preparation, cancelHold;
        double startedAt, resultAt, sampledAt;
        float sampledSpeed;

        void Awake()
        {
            // Each launch is a fresh visit. Keep settings, but discard the previous run's results
            // before marker visibility, menu counts and HUD records are first evaluated.
            if (Application.isPlaying)
            {
                foreach (var mission in missions)
                {
                    if (mission == null) continue;
                    PlayerPrefs.DeleteKey(mission.RecordKey + ".complete");
                    PlayerPrefs.DeleteKey(mission.RecordKey + ".medal");
                    PlayerPrefs.DeleteKey(mission.RecordKey + ".best");
                }
                PlayerPrefs.Save();
            }
            foreach (var marker in markers)
                if (marker != null && !lookup.TryAdd(marker.stableId, marker))
                    Debug.LogError("Duplicate mission marker: " + marker.stableId, this);
            if (vehicle == null || vehicle.body == null) { Debug.LogError("Mission vehicle is not configured", this); enabled = false; return; }
            RefreshViews();
        }

#if BUBBLERIDE_BHAPTICS && ENABLE_INPUT_SYSTEM
        void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current?.f8Key.wasPressedThisFrame == true)
                BubbleSuitHaptics.Play("suit_test", .4f);
        }
#endif

        void FixedUpdate()
        {
            Sample(vehicle.Position, vehicle.body.linearVelocity, Time.fixedTimeAsDouble, Time.fixedDeltaTime);
        }

        // Sampling is independent of collision callbacks and may be exercised by Editor checks.
        void Sample(Vector3 position, Vector3 velocity, double now, float dt)
        {
            sampledAt = now; sampledSpeed = velocity.magnitude;
            bool reset = hasPrevious && MissionGeometry.Discontinuous(previous, position, velocity, dt);
            if (reset) NotifyRecovery();
            foreach (var mission in missions)
            {
                var station = Find(mission.stationId);
                if (station != null && !station.Contains(position)) needsExit.Remove(mission.stationId);
            }

            if (reset) { previous = position; hasPrevious = true; return; }

            if (State == MissionState.Result)
            {
                if (now - resultAt >= 4) { State = MissionState.FreeDrive; Current = null; Target = null; Objective = "Подъедь к станции и остановись"; RefreshViews(); }
            }
            else if (State == MissionState.FreeDrive)
            {
                FindStation(position);
            }
            else if (State == MissionState.Arming || State == MissionState.Countdown)
            {
                var station = Find(Current.stationId);
                if (State == MissionState.Arming && !station.Contains(position)) AbortPreparation();
                else if (State == MissionState.Arming)
                {
                    hold = sampledSpeed <= startSpeed ? hold + dt : 0;
                    HoldProgress = Mathf.Clamp01(hold / armingSeconds);
                    if (hold >= armingSeconds) { State = MissionState.Countdown; preparation = 0; HoldProgress = 0; Objective = "Приготовься к поездке"; SoundCue?.Invoke(MissionSoundCue.Countdown); }
                }
                else
                {
                    int priorCount = Mathf.CeilToInt(countdownSeconds - preparation);
                    preparation += dt;
                    int nextCount = Mathf.CeilToInt(countdownSeconds - preparation);
                    if (nextCount > 0 && nextCount < priorCount) SoundCue?.Invoke(MissionSoundCue.Countdown);
                    if (preparation >= countdownSeconds)
                    {
                        State = MissionState.Active; StageIndex = TargetIndex = 0; hold = 0;
                        needsExit.Add(Current.stationId); TimerStarted = false; collected.Clear();
                        SetTarget(); RefreshViews();
                        SoundCue?.Invoke(MissionSoundCue.Start);
                        BubbleSuitHaptics.Play("mission_start", .4f);
                        // Pickup at the acceptance station is already covered by the initial hold.
                        // Do not ask the player to stop again after the countdown.
                        if (CurrentStage.kind == MissionStageKind.StopAtZone && Target.stableId == Current.stationId)
                            CompleteTarget(now);
                    }
                }
            }
            else if (State == MissionState.Active)
            {
                var cancel = Find(cancellationId);
                cancelHold = cancel != null && cancel.Contains(position, VehicleInset) && sampledSpeed <= stopSpeed ? cancelHold + dt : 0;
                if (cancelHold >= 2) Finish(false, "Задание отменено", now, MissionResultReason.Cancelled);
                else
                {
                    EvaluateStage(position, now, dt);
                    if (State == MissionState.Active && TimerStarted && !MissionGeometry.BeforeDeadline(now, startedAt, Current.timeLimit))
                        Finish(false, "Время вышло", now, MissionResultReason.Timeout);
                }
            }

            previous = position; hasPrevious = true;
        }

        float VehicleInset => Mathf.Max(vehicle.vehicleSize.x, vehicle.vehicleSize.z) * 0.5f;

        void FindStation(Vector3 position)
        {
            Target = null;
            float closest = float.PositiveInfinity;
            foreach (var mission in missions)
            {
                if (!MissionAvailable(mission)) continue;
                var station = Find(mission.stationId);
                if (station == null) continue;
                float distance = Vector3.Distance(position, station.transform.position);
                if (distance < closest) { closest = distance; Target = station; }
                if (!needsExit.Contains(mission.stationId) && station.Contains(position, VehicleInset) && sampledSpeed <= startSpeed)
                {
                    Current = mission; State = MissionState.Arming; hold = 0; preparation = 0;
                    Objective = "Остановись, чтобы начать поездку"; Target = station; RefreshViews(); SoundCue?.Invoke(MissionSoundCue.Station); return;
                }
            }
        }

        bool IntroCompleted()
        {
            foreach (var mission in missions) if (mission.introductory && PlayerPrefs.GetInt(mission.RecordKey + ".complete", 0) == 1) return true;
            return false;
        }

        public bool MissionAvailable(BubbleMissionDefinition mission) => mission != null &&
            PlayerPrefs.GetInt(mission.RecordKey + ".complete", 0) != 1 &&
            (unlockAll || mission.introductory || IntroCompleted());

        void EvaluateStage(Vector3 position, double now, float dt)
        {
            var stage = Current.stages[StageIndex];
            if (stage.kind == MissionStageKind.GateSequence)
            {
                float lastFraction=-1;
                for(int crossed=0;hasPrevious&&State==MissionState.Active&&CurrentStage.kind==MissionStageKind.GateSequence&&crossed<16;crossed++)
                {
                    if(!Target.Crossed(previous,position,out float fraction,Mathf.Min(.65f,vehicle.vehicleSize.x*.25f))||fraction<lastFraction)break;
                    lastFraction=fraction;var reached=Target;
                    CompleteTarget(now-dt+dt*fraction);
                    if(State==MissionState.Active&&Target==reached)break;
                    CheckpointsPassed++;CheckpointFlashUntil=Time.unscaledTime+1.25f;
                }
            }
            else if (stage.kind == MissionStageKind.StopAtZone)
            {
                hold = 0; HoldProgress = 0;
                if (hasPrevious && Target.Entered(previous, position, out float fraction, VehicleInset))
                    CompleteTarget(now - dt + dt * fraction);
                else if (!hasPrevious && Target.Contains(position, VehicleInset)) CompleteTarget(now);
            }
            else
            {
                foreach (string id in stage.targetIds)
                {
                    var marker = Find(id);
                    if (marker != null && !collected.Contains(id) && marker.Contains(position))
                    {
                        collected.Add(id); marker.SetVisible(false); TargetIndex++;
                        SoundCue?.Invoke(MissionSoundCue.Stop);
                        if (TargetIndex >= stage.collectCount) { CompleteStage(now); break; }
                    }
                }
                if (State == MissionState.Active && stage == Current.stages[StageIndex])
                    foreach (string id in stage.targetIds) if (!collected.Contains(id)) { Target = Find(id); break; }
            }
        }

        void CompleteTarget(double at)
        {
            if (TimerStarted && !MissionGeometry.BeforeDeadline(at, startedAt, Current.timeLimit)) return;
            Target.Celebrate();
            var stage = Current.stages[StageIndex];
            SoundCue?.Invoke(stage.kind == MissionStageKind.GateSequence ? MissionSoundCue.Gate : MissionSoundCue.Stop);
            TargetIndex++; hold = 0; HoldProgress = 0;
            if (TargetIndex >= stage.targetIds.Length) CompleteStage(at);
            else { SetTarget(); RefreshViews(); }
            if (stage.kind == MissionStageKind.GateSequence && State == MissionState.Active)
                BubbleSuitHaptics.Play("checkpoint", .32f);
        }

        void CompleteStage(double at)
        {
            var stage = Current.stages[StageIndex];
            if (TimerStarted && !MissionGeometry.BeforeDeadline(at, startedAt, Current.timeLimit)) return;
            if (stage.startsTimer && !TimerStarted) { startedAt = at; TimerStarted = true; }
            StageIndex++; TargetIndex = 0; collected.Clear(); hold = 0; HoldProgress = 0;
            if (StageIndex >= Current.stages.Length) Finish(true, Current.successMessage, at);
            else { SetTarget(); RefreshViews(); }
        }

        void SetTarget()
        {
            var stage = Current.stages[StageIndex];
            Target = Find(stage.targetIds[TargetIndex]);
            Objective = stage.instruction;
        }

        void Finish(bool success, string reason, double at, MissionResultReason resultReason = MissionResultReason.Success)
        {
            if (State != MissionState.Active) return;
            State = MissionState.Result; Success = success; resultAt = at; HoldProgress = 0; cancelHold = 0;
            float elapsed = TimerStarted ? (float)(at - startedAt) : 0;
            ResultText = reason;
            var snapshot = new MissionResultSnapshot { reason = resultReason, elapsed = elapsed, timed = TimerStarted && !Current.introductory, best = -1, medal = "" };
            if (success)
            {
                string medal = !TimerStarted ? "Знакомство завершено" : elapsed <= Current.goldSeconds ? "Золото" : elapsed <= Current.silverSeconds ? "Серебро" : "Бронза";
                snapshot.medal = Current.introductory ? "" : medal;
                int rank = !TimerStarted ? 1 : elapsed <= Current.goldSeconds ? 3 : elapsed <= Current.silverSeconds ? 2 : 1;
                snapshot.medalRank = rank;
                string key = Current.RecordKey;
                PlayerPrefs.SetInt(key + ".complete", 1);
                PlayerPrefs.SetInt(key + ".medal", Mathf.Max(rank, PlayerPrefs.GetInt(key + ".medal", 0)));
                if (TimerStarted)
                {
                    float best = PlayerPrefs.GetFloat(key + ".best", float.MaxValue);
                    if (elapsed < best) { PlayerPrefs.SetFloat(key + ".best", elapsed); ResultText += "  Новый рекорд"; best = elapsed; snapshot.newRecord = true; }
                    snapshot.best = best;
                    ResultText += "\n" + medal + " · " + elapsed.ToString("F1") + " с · Лучшее: " + best.ToString("F1") + " с";
                }
                else ResultText += "\n" + medal;
                PlayerPrefs.Save();
            }
            Result = snapshot;
            needsExit.Add(Current.stationId);
            // A shared destination may also be another mission's start. Do not auto-accept it
            // as soon as the result disappears while the player is still parked there.
            foreach(var mission in missions)
            {
                var station=Find(mission.stationId);
                if(station!=null&&station.Contains(vehicle.Position))needsExit.Add(mission.stationId);
            }
            Target = null; RefreshViews();
            if (snapshot.reason == MissionResultReason.Success)
                BubbleSuitHaptics.Play("mission_success", .55f);
            MissionFinished?.Invoke(snapshot);
        }

        void AbortPreparation()
        {
            State = MissionState.FreeDrive; Current = null; hold = preparation = 0; HoldProgress = 0;
            Objective = "Подъедь к станции и остановись"; Target = null; RefreshViews();
        }

        // A recovery integration may explicitly call this. Teleports are also detected by the observer.
        public void NotifyRecovery()
        {
            hasPrevious = false; hold = cancelHold = 0; HoldProgress = 0; ResetCount++;
            if (State == MissionState.Arming || State == MissionState.Countdown) AbortPreparation();
        }

        internal bool CanRecoverAt(Vector3 position)
        {
            foreach (var marker in markers)
            {
                if (marker == null) continue;
                if (marker.kind == MissionMarkerKind.Gate || marker.kind == MissionMarkerKind.Finish)
                {
                    var local = marker.transform.InverseTransformPoint(position);
                    if (Mathf.Abs(local.z) <= 2f && Mathf.Abs(local.x) <= marker.width * .5f + 1f)
                        return false;
                }
                else if (marker.Contains(position, -1f))
                    return false;
            }
            return true;
        }

        internal void NotifyVehicleRepositioned(Vector3 position)
        {
            NotifyRecovery();
            // Seed the next physics sample at the destination, never across the teleport.
            previous = position;
            hasPrevious = true;
            navigationTarget = null;
            recoveryGate = null;
            returningToGate = false;
        }

        public BubbleMissionMarker Find(string id) => id != null && lookup.TryGetValue(id, out var marker) ? marker : null;

        BubbleMissionMarker recoveryGate;
        bool returningToGate;
        public bool ReturningToGate
        {
            get
            {
                if(Target!=recoveryGate){recoveryGate=Target;returningToGate=false;}
                if(State!=MissionState.Active||Target==null||
                   (Target.kind!=MissionMarkerKind.Gate&&Target.kind!=MissionMarkerKind.Finish))return false;
                var local=Target.transform.InverseTransformPoint(vehicle.Position);
                if(local.z>2&&local.sqrMagnitude<900)returningToGate=true;
                if(local.z< -4)returningToGate=false;
                return returningToGate;
            }
        }

        public Vector3 NavigationPoint()
        {
            if(Target==null)return vehicle.Position;
            if(ReturningToGate)return Target.transform.position-Target.transform.forward*6;
            // The restaurant/home stops are shared by missions, but their approaches differ.
            var points=NavigationPath();
            if(points.Length<2)return Target.transform.position;
            float projected=MissionRouteGeometry.Project(points,vehicle.Position);
            var closest=MissionRouteGeometry.At(points,projected);
            if(Vector3.Distance(closest,vehicle.Position)>7)return closest;
            float ahead=Mathf.Clamp(4+vehicle.Speed*.45f,5,12);
            // Do not point across the inside of a sharp driveway/junction turn.
            float along=0;
            for(int i=1;i<points.Length-1;i++)
            {
                along+=Vector3.Distance(points[i-1],points[i]);
                if(along>projected+.8f&&along<projected+ahead&&Vector3.Angle(points[i]-points[i-1],points[i+1]-points[i])>25)
                {ahead=along-projected;break;}
            }
            return MissionRouteGeometry.At(points,projected+ahead);
        }

        BubbleMissionMarker navigationTarget;
        Vector3[] livePath=Array.Empty<Vector3>();
        float nextReplan;
        Vector3[] NavigationPath()
        {
            if(Target==null)return Array.Empty<Vector3>();
            bool drivingToStop=State!=MissionState.Active||CurrentStage.kind==MissionStageKind.StopAtZone;
            if(drivingToStop&&roadNetwork.points.Length>0)
            {
                bool changed=navigationTarget!=Target;
                bool lost=livePath.Length<2||Vector3.Distance(vehicle.Position,MissionRouteGeometry.At(livePath,MissionRouteGeometry.Project(livePath,vehicle.Position)))>7;
                if(changed||(lost&&Time.unscaledTime>=nextReplan))
                {
                    navigationTarget=Target;nextReplan=Time.unscaledTime+1;
                    livePath=roadNetwork.Route(vehicle.Position,Target.transform.position);
                }
                if(livePath.Length>1)return livePath;
            }
            else navigationTarget=null;
            var route=Array.Find(navigationRoutes,r=>r.targetId==Target.stableId&&
                r.missionId==(State==MissionState.FreeDrive||State==MissionState.Arming||State==MissionState.Countdown?"":Current?.stableId));
            return route?.points??Array.Empty<Vector3>();
        }

        public Vector3[] ActiveNavigationPath()
        {
            if(Target==null||State==MissionState.Result)return Array.Empty<Vector3>();
            if(ReturningToGate)return new[]{vehicle.Position,Target.transform.position-Target.transform.forward*6};
            return NavigationPath();
        }

        public float NavigationDistance
        {
            get
            {
                if(Target==null)return 0;
                var points=ActiveNavigationPath();
                return points.Length<2?Vector3.Distance(vehicle.Position,Target.transform.position):
                    Mathf.Max(0,MissionRouteGeometry.Length(points)-MissionRouteGeometry.Project(points,vehicle.Position));
            }
        }

        void RefreshViews()
        {
            foreach (var marker in markers)
            {
                if (marker == null) continue;
                bool station = marker.kind == MissionMarkerKind.Station && State == MissionState.FreeDrive &&
                    Array.Exists(missions,m=>m.stationId==marker.stableId&&MissionAvailable(m));
                bool preparing=(State==MissionState.Arming||State==MissionState.Countdown)&&marker==Target;
                bool cancel = marker.kind == MissionMarkerKind.Cancel && State == MissionState.Active;
                bool target = State == MissionState.Active && marker == Target;
                bool collect = State == MissionState.Active && Current.stages[StageIndex].kind == MissionStageKind.CollectTargets &&
                    Array.IndexOf(Current.stages[StageIndex].targetIds, marker.stableId) >= 0 && !collected.Contains(marker.stableId);
                marker.SetVisible(station || preparing || cancel || target || collect, station || preparing || target);
            }
        }
    }
}
