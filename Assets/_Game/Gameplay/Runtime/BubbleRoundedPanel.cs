using UnityEngine;
using UnityEngine.UI;
namespace BubbleRide.Gameplay
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class BubbleRoundedPanel : MaskableGraphic
    {
        public float radius=18;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var rect=rectTransform.rect;float r=Mathf.Min(radius,Mathf.Min(rect.width,rect.height)/2);
            vh.AddVert(rect.center,color,Vector2.zero);
            for(int c=0;c<4;c++)for(int i=0;i<=8;i++){float a=(c*90+i*90f/8)*Mathf.Deg2Rad;Vector2 p=new Vector2(c==0||c==3?rect.xMax-r:rect.xMin+r,c<2?rect.yMax-r:rect.yMin+r);vh.AddVert(p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,color,Vector2.zero);}
            for(int i=1;i<=36;i++)vh.AddTriangle(0,i,i==36?1:i+1);
        }
    }
}
