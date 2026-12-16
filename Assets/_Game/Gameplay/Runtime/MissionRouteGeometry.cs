using System.Collections.Generic;
using UnityEngine;
namespace BubbleRide.Gameplay
{
    public static class MissionRouteGeometry
    {
        public static float Length(Vector3[] points){float n=0;for(int i=1;i<points.Length;i++)n+=Vector3.Distance(points[i-1],points[i]);return n;}
        public static float Project(Vector3[] points,Vector3 position,float minimum=0)
        {
            float best=float.PositiveInfinity,result=minimum,along=0;
            for(int i=1;i<points.Length;i++)
            {
                var a=points[i-1];var delta=points[i]-a;float length=delta.magnitude;
                if(length<.001f)continue;
                if(along+length>=minimum)
                {
                    var flat=delta;flat.y=0;var offset=position-a;offset.y=0;
                    float t=Mathf.Clamp(Vector3.Dot(offset,flat)/Mathf.Max(.0001f,flat.sqrMagnitude),Mathf.Clamp01((minimum-along)/length),1);
                    var error=a+delta*t-position;error.y=0;
                    if(error.sqrMagnitude<best-.001f){best=error.sqrMagnitude;result=along+t*length;}
                }
                along+=length;
            }
            return result;
        }
        public static Vector3 At(Vector3[] points,float distance)
        {
            for(int i=1;i<points.Length;i++){float length=Vector3.Distance(points[i-1],points[i]);if(distance<=length)return Vector3.Lerp(points[i-1],points[i],length<.001f?0:distance/length);distance-=length;}
            return points[points.Length-1];
        }
        public static Vector3[] Slice(Vector3[] points,float from,float to)
        {
            var result=new List<Vector3>{At(points,from)};float along=0;
            for(int i=1;i<points.Length;i++){along+=Vector3.Distance(points[i-1],points[i]);if(along>from+.01f&&along<to-.01f)result.Add(points[i]);}
            result.Add(At(points,to));return result.ToArray();
        }
    }
}
