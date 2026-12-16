#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace BubbleRide.Gameplay
{
    // Audit-only physical driver; never attached to the saved scene and absent from a Player build.
    public sealed class BubbleFullAuditProbe : MonoBehaviour
    {
        public string status="Idle",missionId="",targetId="";
        public float cruiseSpeed=8,seconds,speed,distance,maxSpeed,airborne,peakHeight;
        public int stationRepositions;
        public readonly List<string> events=new List<string>();
        public readonly List<object> results=new List<object>();
        readonly string[] order={"first-shift","cafe-order","squidward-late","big-bubble","bubble-sprint"};
        BubbleMissionRunner r;BubbleGameMenus menus;BubbleVehicleInput input;
        int missionIndex=-1;float started,nextMissionAt;string previousTarget;MissionState previousState;
        float stalled,reverseUntil;int recoveryAttempts;bool wasInputEnabled;
        const string Folder="Artifacts/FullAudit-20261101";
        public void Begin(BubbleMissionRunner runner)
        {
            r=runner;menus=FindFirstObjectByType<BubbleGameMenus>();input=r.vehicle.body.GetComponent<BubbleVehicleInput>();
            wasInputEnabled=input.enabled;menus.EnterCity();input.enabled=false;
            Directory.CreateDirectory(Folder);status="Between missions";nextMissionAt=Time.time+.5f;
        }
        void StartMission()
        {
            missionIndex++;if(missionIndex>=order.Length){status="All attempts finished";Save();return;}
            missionId=order[missionIndex];var definition=Array.Find(r.missions,m=>m.stableId==missionId);
            if(!r.MissionAvailable(definition)){status="Unexpected unavailable mission: "+missionId;Save();return;}
            var station=r.Find(definition.stationId);var first=definition.stages[0];
            string outbound=first.kind==MissionStageKind.StopAtZone&&first.targetIds[0]==definition.stationId?definition.stages[1].targetIds[0]:first.targetIds[0];
            var route=Array.Find(r.navigationRoutes,n=>n.missionId==missionId&&n.targetId==outbound);
            Vector3 direction=station.transform.forward;
            if(route!=null&&route.points.Length>1)direction=route.points[1]-route.points[0];direction.y=0;
            if(direction.sqrMagnitude<.01f)direction=station.transform.forward;
            var rotation=Quaternion.LookRotation(direction);
            r.vehicle.body.rotation=rotation;r.vehicle.body.position=station.transform.position+Vector3.up*.45f-rotation*r.vehicle.referenceOffset;
            r.vehicle.body.linearVelocity=r.vehicle.body.angularVelocity=Vector3.zero;r.NotifyRecovery();stationRepositions++;
            started=Time.time;maxSpeed=airborne=peakHeight=stalled=reverseUntil=0;recoveryAttempts=0;previousTarget="";status="Driving";
            events.Add(missionId+" start at station (reposition, not a driven transfer)");Save();
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder+"/"+missionId+"-start.png"));
        }
        void FixedUpdate()
        {
            if(r==null)return;
            speed=r.vehicle.Speed;maxSpeed=Mathf.Max(maxSpeed,speed);seconds=Time.time-started;
            targetId=r.Target==null?"":r.Target.stableId;
            if(status=="Between missions")
            {r.vehicle.controller.SetInput(0,0,0,true);if(Time.time>=nextMissionAt&&r.State==MissionState.FreeDrive)StartMission();return;}
            if(status!="Driving"){r.vehicle.controller.SetInput(0,0,0,true);return;}
            if(targetId!=previousTarget||r.State!=previousState)
            {events.Add(missionId+" t="+seconds.ToString("F2")+" "+r.State+" "+targetId);previousTarget=targetId;previousState=r.State;Save();}
            if(r.State==MissionState.Result)
            {
                results.Add(new{missionId,outcome=r.Result.reason.ToString(),r.Success,r.Result.elapsed,r.Result.medalRank,seconds,maxSpeed,airborne,peakHeight,recoveryAttempts,position=r.vehicle.Position.ToString(),completed=menus.Completed});
                ScreenCapture.CaptureScreenshot(Path.GetFullPath(Folder+"/"+missionId+"-result.png"));
                status="Between missions";nextMissionAt=Time.time+4.5f;Save();return;
            }
            if(seconds>240){status="Driver timeout";Save();return;}
            if(r.State!=MissionState.Active){r.vehicle.controller.SetInput(0,0,0,true);return;}
            Vector3 position=r.vehicle.Position,goal=r.NavigationPoint();distance=Vector3.Distance(position,r.Target.transform.position);
            if(r.CurrentStage.kind==MissionStageKind.StopAtZone&&distance<10)goal=r.Target.transform.position;
            Vector3 delta=goal-position;delta.y=0;
            float angle=Vector3.SignedAngle(r.vehicle.body.transform.forward,delta,Vector3.up);
            float steering=Mathf.Clamp(Mathf.Rad2Deg*Mathf.Atan2(5.6f*Mathf.Sin(angle*Mathf.Deg2Rad),Mathf.Max(2,delta.magnitude))/38,-1,1);
            float desired=Mathf.Lerp(cruiseSpeed,2.8f,Mathf.Clamp01(Mathf.Abs(angle)/55));
            bool jump=missionId=="bubble-sprint"&&position.x>59&&position.x<71&&position.z> -95&&position.z< -28;
            if(jump&&Mathf.Abs(angle)<25)desired=20;
            if(jump){peakHeight=Mathf.Max(peakHeight,position.y);if(!r.vehicle.controller.IsGrounded)airborne+=Time.fixedDeltaTime;}
            if(speed<.25f&&distance>2)stalled+=Time.fixedDeltaTime;else stalled=0;
            if(stalled>4&&recoveryAttempts<3){reverseUntil=Time.time+1.2f;stalled=0;recoveryAttempts++;events.Add(missionId+" driver reversing to unstick");}
            if(Time.time<reverseUntil){r.vehicle.controller.SetInput(0,.45f,-steering,false);return;}
            r.vehicle.controller.SetInput(Mathf.Clamp01((desired-speed)*.6f),speed>desired+.3f?.55f:0,steering,false);
        }
        void Save()=>File.WriteAllText(Folder+"/PhysicalCycle.json",Newtonsoft.Json.JsonConvert.SerializeObject(new{status,missionId,targetId,seconds,speed,distance,stationRepositions,results,events},Newtonsoft.Json.Formatting.Indented));
        void OnDestroy(){if(input!=null)input.enabled=wasInputEnabled;}
    }
}
#endif
