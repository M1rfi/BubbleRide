using TMPro;
using UnityEngine;

namespace BubbleRide.Gameplay
{
    public sealed class BubbleMissionHud : MonoBehaviour
    {
        public BubbleMissionRunner runner;
        public TMP_Text title, objective, details, navigation;
        public UnityEngine.UI.Image holdFill;
        public RectTransform targetArrow;
        public RectTransform card,targetCard;
        public TMP_Text timer;
        public BubbleHudView paintedView;

        void LateUpdate()
        {
            if (runner == null) return;
            if (paintedView != null) { paintedView.Render(runner); return; }
            bool free=runner.State==MissionState.FreeDrive;
            float distance=runner.Target==null?float.MaxValue:Vector3.Distance(runner.Target.transform.position,runner.vehicle.Position);
            if(card!=null){card.sizeDelta=new Vector2(480,free?(distance<18?116:58):runner.State==MissionState.Result?220:166);objective.gameObject.SetActive(!free||distance<18);}
            title.text = runner.Current == null ? "СВОБОДНАЯ ПОЕЗДКА" : runner.Current.title;
            objective.text = runner.State == MissionState.Result ? runner.ResultText : runner.Objective;
            string detail = "";
            if (runner.State == MissionState.Countdown) detail = Mathf.CeilToInt(runner.CountdownRemaining).ToString();
            else if (runner.State == MissionState.Arming) detail = "Начать поездку · остановись на 1,2 с";
            else if (runner.State == MissionState.Active)
            {
                var stage = runner.Current.stages[runner.StageIndex];
                if (stage.kind == MissionStageKind.CollectTargets) detail = "Пузырьки " + runner.TargetIndex + "/" + stage.collectCount;
                if(stage.kind==MissionStageKind.StopAtZone)detail="Заедь в отмеченный круг";
            }
            if(timer!=null){bool timed=runner.State==MissionState.Active&&runner.TimerStarted&&runner.Current.timeLimit>0;timer.transform.parent.gameObject.SetActive(timed);timer.text=runner.Remaining.ToString("F1")+" с";}
            details.text = detail;
            // A plain Image has no sprite; resizing also works without a generated texture.
            var bar = holdFill.rectTransform;
            bar.sizeDelta = new Vector2(424 * runner.HoldProgress, bar.sizeDelta.y);
            holdFill.gameObject.SetActive(runner.HoldProgress > 0);
            bool navigate = runner.Target != null && runner.State != MissionState.Result;
            targetArrow.gameObject.SetActive(navigate);
            navigation.gameObject.SetActive(navigate);
            if(targetCard!=null)targetCard.gameObject.SetActive(navigate);
            if (navigate)
            {
                Vector3 delta = runner.NavigationPoint() - runner.vehicle.Position;
                Vector3 forward = Camera.main != null ? Camera.main.transform.forward : runner.vehicle.body.transform.forward;
                forward.y = 0; delta.y = 0;
                float angle = Vector3.SignedAngle(forward, delta, Vector3.up);
                targetArrow.localRotation = Quaternion.Euler(0, 0, -angle);
                navigation.text = runner.Target.caption + "\n" + distance.ToString("F0") + " м";
                PositionTargetCard();
                if (runner.State == MissionState.FreeDrive)
                {
                    foreach (var mission in runner.missions)
                    {
                        if (mission.stationId != runner.Target.stableId) continue;
                        float best = PlayerPrefs.GetFloat(mission.RecordKey + ".best", -1);
                        if (best >= 0) details.text = "Лучшее: " + best.ToString("F1") + " с";
                        else if (PlayerPrefs.GetInt(mission.RecordKey + ".complete", 0) == 1) details.text = "Уже выполнено · можно повторить";
                        break;
                    }
                }
            }
        }
        void PositionTargetCard()
        {
            var cam=Camera.main;if(cam==null||targetCard==null)return;var canvas=GetComponent<Canvas>();
            Vector3 screen=cam.WorldToScreenPoint(runner.NavigationPoint()+Vector3.up*2);Vector2 p=new Vector2(screen.x,screen.y);
            bool outside=screen.z<0||screen.x<0||screen.x>Screen.width||screen.y<0||screen.y>Screen.height;
            if(screen.z<0)p=new Vector2(Screen.width,Screen.height)-p;
            float px=Mathf.Min(190*canvas.scaleFactor,Screen.width*.23f),py=100*canvas.scaleFactor;
            if(outside){var d=p-new Vector2(Screen.width/2f,Screen.height/2f);float k=Mathf.Min((Screen.width/2f-px)/Mathf.Max(.001f,Mathf.Abs(d.x)),(Screen.height/2f-py)/Mathf.Max(.001f,Mathf.Abs(d.y)));p=new Vector2(Screen.width/2f,Screen.height/2f)+d*k;}
            p.x=Mathf.Clamp(p.x,px,Screen.width-px);p.y=Mathf.Clamp(p.y,py,Screen.height-py);if(!outside)p.y=Mathf.Max(p.y,Screen.height*.7f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform,p,null,out var local);targetCard.anchoredPosition=local;
        }
    }
}
