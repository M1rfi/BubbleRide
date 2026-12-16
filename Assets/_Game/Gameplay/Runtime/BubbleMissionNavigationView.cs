using UnityEngine;
namespace BubbleRide.Gameplay
{
    // A short road-level trail shows the selected corridor, including junctions.
    public sealed class BubbleMissionNavigationView : MonoBehaviour
    {
        public BubbleMissionRunner runner;
        public Material material;
        readonly LineRenderer[] arrows=new LineRenderer[12];
        float nextUpdate;
        void Awake()
        {
            for(int i=0;i<arrows.Length;i++)
            {
                var go=new GameObject("RouteChevron");go.transform.SetParent(transform,false);
                var line=go.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=true;line.positionCount=3;
                line.widthMultiplier=.18f;line.numCapVertices=3;line.numCornerVertices=3;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                line.startColor=line.endColor=new Color(.35f,1,1,.9f);line.enabled=false;arrows[i]=line;
            }
        }
        void LateUpdate()
        {
            if(Time.unscaledTime<nextUpdate)return;nextUpdate=Time.unscaledTime+.08f;
            var path=runner.ActiveNavigationPath();float length=path.Length>1?MissionRouteGeometry.Length(path):0;
            float at=path.Length>1?MissionRouteGeometry.Project(path,runner.vehicle.Position):0;
            for(int i=0;i<arrows.Length;i++)
            {
                float d=at+3+i*4;var line=arrows[i];line.enabled=d<length&&path.Length>1;
                if(!line.enabled)continue;
                var p=MissionRouteGeometry.At(path,d);var f=MissionRouteGeometry.At(path,d+.6f)-MissionRouteGeometry.At(path,d-.6f);f.y=0;f.Normalize();
                var right=Vector3.Cross(Vector3.up,f);p.y+=.12f;
                line.SetPosition(0,p-f*.7f-right*.65f);line.SetPosition(1,p+f*.35f);line.SetPosition(2,p-f*.7f+right*.65f);
            }
        }
    }
}
