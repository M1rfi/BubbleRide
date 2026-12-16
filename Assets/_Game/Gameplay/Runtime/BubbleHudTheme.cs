using System;
using TMPro;
using UnityEngine;
namespace BubbleRide.Gameplay
{
    public enum BubbleHudRole { Generic, Introduction, Delivery, Race, Passenger, Sprint }
    [Serializable] public sealed class BubbleHudProfile
    {
        public string missionId;
        public BubbleHudRole role;
        public Sprite icon;
        public string landmark;
        public string loadingTarget, dropoffTarget;
    }
    [CreateAssetMenu(menuName="Bubble Ride/HUD Theme")]
    public sealed class BubbleHudTheme : ScriptableObject
    {
        public Sprite missionPanel,resultPanel,timerBubble,button,direction;
        public TMP_FontAsset font;
        public Color heading = new Color(1,.86f,.08f);
        public Color body = new Color(1,.98f,.91f);
        public float headingSize=38,bodySize=28,detailSize=24;
        public Vector2 missionSize=new Vector2(560,215.5f);
        public BubbleHudProfile[] profiles=Array.Empty<BubbleHudProfile>();
        public BubbleHudProfile Profile(string id) => Array.Find(profiles,p=>p.missionId==id);
    }
}
