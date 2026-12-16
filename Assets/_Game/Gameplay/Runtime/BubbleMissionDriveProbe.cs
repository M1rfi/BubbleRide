#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
namespace BubbleRide.Gameplay
{
    // Opt-in Editor playtest. Not included in builds or attached to the saved scene.
    public sealed class BubbleMissionDriveProbe : MonoBehaviour
    {
        public string outcome="Running";
        public string target;
        public float seconds,speed,distance;
        public float cruiseSpeed=8;
        public float airborneSeconds, peakHeight;
        public bool capturedJump;
        BubbleMissionRunner runner;
        BubbleVehicleInput input;
        BubbleMissionDefinition definition;
        BubbleHudTheme theme;
        BubbleHudView view;
        float started;
        public void Begin(BubbleMissionRunner source,string missionId)
        {
            runner=source;started=Time.time;input=runner.vehicle.controller.GetComponent<BubbleVehicleInput>();input.enabled=false;
            definition=Instantiate(Array.Find(runner.missions,m=>m.stableId==missionId));
            definition.stableId="__checkpoint_probe_"+missionId;runner.missions=new[]{definition};
            foreach(var n in runner.navigationRoutes)if(n.missionId==missionId)n.missionId=definition.stableId;
            view=runner.GetComponentInChildren<BubbleMissionHud>().paintedView;theme=Instantiate(view.theme);view.theme=theme;
            foreach(var p in theme.profiles)if(p.missionId==missionId)p.missionId=definition.stableId;
            var station=runner.Find(definition.stationId);
            var route=Array.Find(runner.navigationRoutes,n=>n.missionId==definition.stableId&&n.targetId==definition.stages[0].targetIds[0]);
            Vector3 direction=route.points.Length>1?route.points[1]-route.points[0]:station.transform.forward;direction.y=0;
            if(direction.sqrMagnitude<.01f)direction=station.transform.forward;
            var rotation=Quaternion.LookRotation(direction);
            runner.vehicle.body.rotation=rotation;runner.vehicle.body.position=station.transform.position+Vector3.up*.3f-rotation*runner.vehicle.referenceOffset;
            runner.vehicle.body.linearVelocity=runner.vehicle.body.angularVelocity=Vector3.zero;runner.NotifyRecovery();
        }
        void FixedUpdate()
        {
            if(runner==null)return;
            seconds=Time.time-started;speed=runner.vehicle.Speed;target=runner.Target==null?"":runner.Target.stableId;
            if(outcome!="Running"){runner.vehicle.controller.SetInput(0,1,0,true);return;}
            if(runner.State==MissionState.Result){outcome=runner.Success?"Success":"Failed: "+runner.Result.reason;return;}
            if(seconds>180){outcome="Probe timeout";return;}
            if(runner.State!=MissionState.Active){runner.vehicle.controller.SetInput(0,1,0,true);return;}
            Vector3 goal=runner.NavigationPoint(),position=runner.vehicle.Position;
            distance=Vector3.Distance(position,runner.Target.transform.position);
            bool stop=runner.CurrentStage.kind==MissionStageKind.StopAtZone;
            if(stop&&distance<10)goal=runner.Target.transform.position;
            Vector3 delta=goal-position;delta.y=0;float angle=Vector3.SignedAngle(runner.vehicle.body.transform.forward,delta,Vector3.up);
            float steering=Mathf.Clamp(Mathf.Rad2Deg*Mathf.Atan2(5.6f*Mathf.Sin(angle*Mathf.Deg2Rad),Mathf.Max(2,delta.magnitude))/38,-1,1);
            float desired=Mathf.Lerp(cruiseSpeed,3,Mathf.Clamp01(Mathf.Abs(angle)/55));
            bool jump=definition.stableId.Contains("bubble-sprint")&&position.x>59&&position.x<71&&position.z> -95&&position.z< -28;
            if(jump&&Mathf.Abs(angle)<25)desired=20;
            if(jump)
            {
                peakHeight=Mathf.Max(peakHeight,position.y);
                if(position.z> -67&&position.z< -41&&!runner.vehicle.body.GetComponentsInChildren<WheelCollider>().Any(w=>w.isGrounded))
                {
                    airborneSeconds+=Time.fixedDeltaTime;
                    if(!capturedJump){capturedJump=true;ScreenCapture.CaptureScreenshot("Artifacts/MenuZonesJump-20261024/JumpPlaytest.png");}
                }
            }
            if(stop&&distance<15)desired=Mathf.Min(desired,Mathf.Max(0,(distance-.6f)*.65f));
            bool parked=stop&&distance<1.15f;
            runner.vehicle.controller.SetInput(parked?0:Mathf.Clamp01((desired-speed)*.6f),speed>desired+.25f||parked?.65f:0,steering,parked);
        }
        void OnDestroy()
        {
            if(input!=null)input.enabled=true;
            if(definition!=null){foreach(var suffix in new[]{".complete",".best",".medal"})PlayerPrefs.DeleteKey(definition.RecordKey+suffix);Destroy(definition);}
            if(theme!=null)Destroy(theme);
        }
    }
}
#endif
