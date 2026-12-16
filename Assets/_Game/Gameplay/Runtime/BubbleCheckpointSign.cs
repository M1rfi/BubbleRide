using UnityEngine;
namespace BubbleRide.Gameplay
{
    public sealed class BubbleCheckpointSign : MonoBehaviour
    {
        Vector3 basePosition;
        Vector3 baseScale;
        SpriteRenderer sprite;
        Color baseColor;
        float worldHeight;
        void Awake()
        {
            basePosition=transform.localPosition;baseScale=transform.localScale;
            sprite=GetComponent<SpriteRenderer>();
            if(sprite!=null){baseColor=sprite.color;worldHeight=sprite.bounds.size.y;}
        }
        void LateUpdate()
        {
            if(Camera.main==null)return;
            transform.rotation=Camera.main.transform.rotation;
            transform.localPosition=basePosition+Vector3.up*(Mathf.Sin(Time.time*2)*.12f);
            if(sprite!=null)
            {
                float distance=Vector3.Distance(Camera.main.transform.position,transform.position);
                // Keep the sign within roughly a fifth of the camera's vertical view.
                float height=2*distance*Mathf.Tan(Camera.main.fieldOfView*Mathf.Deg2Rad*.5f)*.18f;
                transform.localScale=baseScale*Mathf.Min(1,height/Mathf.Max(.01f,worldHeight));
                var color=baseColor;color.a*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,11,distance));sprite.color=color;
            }
        }
    }
}
