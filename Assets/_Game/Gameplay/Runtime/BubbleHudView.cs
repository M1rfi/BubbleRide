using System;
using TMPro;
using UnityEngine;
namespace BubbleRide.Gameplay
{
    // The view observes the existing runner. Preview supplies presentation data only.
    public sealed class BubbleHudView : MonoBehaviour
    {
        public BubbleMissionRunner runner;
        public BubbleHudTheme theme;
        public RectTransform safeArea,missionCard,freeCard,timerCard,navigationCard,resultCard,detailsCard;
        public TMP_Text heading,instruction,details,freeText,timerLabel,timerValue,navigationText,resultHeading,resultBody,notice;
        public UnityEngine.UI.Image missionIcon,resultIcon,direction,progress;
        public BubbleOperatorPause operatorPause;
        [HideInInspector] public int layoutRevision;
        public bool IsPresentationPreview { get; private set; }
        internal BubbleVehicleRecovery VehicleRecovery { get; set; }
        int lastRecovery;
        float recoveryUntil;
        Rect lastSafe;
        Vector2Int lastScreen;
        bool textFitConfigured;
        string navigationInline;
        float navigationWidth;
#if UNITY_EDITOR
        public HudPresentation preview;
        public void SetPreview(HudPresentation data){preview=data;IsPresentationPreview=true;}
        public void ClearPreview(){IsPresentationPreview=false;}
#endif
        public void Render(BubbleMissionRunner source)
        {
            if(theme==null||source==null)return;
            runner=source;ApplySafeArea();
            if(lastRecovery!=runner.ResetCount){lastRecovery=runner.ResetCount;recoveryUntil=Time.unscaledTime+2.5f;}
            var data=Capture(source,theme);
#if UNITY_EDITOR
            if(IsPresentationPreview)data=preview;
#endif
            Present(data);
        }
        public static HudPresentation Capture(BubbleMissionRunner r,BubbleHudTheme theme)
        {
            var mission=r.Current;
            if(mission==null&&r.Target!=null)mission=Array.Find(r.missions,m=>m.stationId==r.Target.stableId);
            var profile=mission==null?null:theme.Profile(mission.stableId);
            var data=new HudPresentation{state=r.State,title=mission!=null?mission.title:"Свободная поездка",icon=profile?.icon,
                instruction=r.Objective,targetCaption=r.Target!=null?r.Target.caption:"",distance=r.State==MissionState.Active?r.NavigationDistance:r.Target!=null?Vector3.Distance(r.Target.transform.position,r.vehicle.Position):0,
                hasTarget=r.Target!=null,navigationPoint=r.NavigationPoint(),hold=r.HoldProgress,remaining=r.Remaining,countdown=r.CountdownRemaining,
                timed=r.State==MissionState.Active&&r.TimerStarted&&mission!=null&&mission.timeLimit>0,cancel=r.CancellationProgress,
                result=r.Result,role=profile!=null?profile.role:BubbleHudRole.Generic};
            if(r.State==MissionState.FreeDrive)
            {
                data.near=data.hasTarget&&data.distance<20;
                data.instruction=r.WaitingForStationExit?"Выйди из круга для повтора":"Остановись в круге";
                data.details=profile?.landmark??"";
                if(mission!=null&&PlayerPrefs.HasKey(mission.RecordKey+".best"))data.details+=" · Рекорд "+FormatTime(PlayerPrefs.GetFloat(mission.RecordKey+".best"));
            }
            else if(r.State==MissionState.Arming){data.instruction="Оставайся в круге";data.details="Принимаем задание";}
            else if(r.State==MissionState.Countdown){data.instruction="Приготовься к поездке";data.details="";}
            else if(r.State==MissionState.Active)
            {
                var stage=r.CurrentStage;
                if(stage!=null)
                {
                    // Gate order/progress already lives beside the navigation arrow.
                    if(stage.kind==MissionStageKind.GateSequence)data.details="";
                    else if(stage.kind==MissionStageKind.CollectTargets)data.details="Собрано "+r.TargetIndex+" из "+stage.collectCount;
                    else data.details="Заедь в отмеченный круг";
                    if(data.role==BubbleHudRole.Introduction)data.instruction=stage.kind==MissionStageKind.StopAtZone?"Заедь к Красти Крабу":"Осмотрись в городе";
                    if(data.role==BubbleHudRole.Race)data.instruction=stage.startsTimer?"Пересеки стартовые ворота":"Проедь круг через ворота";
                    if(data.role==BubbleHudRole.Passenger&&r.Target!=null)
                    {
                        if(r.Target.stableId==profile.loadingTarget)data.instruction="Забери Сквидварда у дома";
                        else if(r.Target.stableId==profile.dropoffTarget)data.instruction="Заедь к Красти Крабу";
                    }
                    if(data.role==BubbleHudRole.Delivery)
                    {
                        if(r.Target!=null&&r.Target.stableId==profile.loadingTarget)data.instruction="Забираем заказ";
                        else if(r.Target!=null&&r.Target.stableId==profile.dropoffTarget)data.instruction="Доставь заказ в отмеченный круг";
                    }
                }
                if(data.cancel>0){data.instruction="Завершить задание?";data.details="Выехать — продолжить";data.hold=data.cancel;}
                else if(r.ReturningToGate){data.instruction="Вернись к непройденным воротам";data.details=r.Target.requireForward?"Пройди ворота по дорожным стрелкам":"Проедь через арку";}
            }
            return data;
        }
        public void Present(HudPresentation d)
        {
            if (!textFitConfigured) ConfigureTextFit();
            bool result=d.state==MissionState.Result,free=d.state==MissionState.FreeDrive;
            bool card=!result&&(!free||d.near);
            missionCard.gameObject.SetActive(card);freeCard.gameObject.SetActive(free&&!d.near);
            freeText.text="Свободная поездка";
            heading.text=d.title;instruction.text=d.instruction;missionIcon.sprite=d.icon;missionIcon.enabled=d.icon!=null;
            details.text=d.details??"";detailsCard.gameObject.SetActive(card&&(!string.IsNullOrEmpty(d.details)||d.hold>0));
            progress.transform.parent.gameObject.SetActive(card&&d.hold>0);
            progress.rectTransform.anchorMax=new Vector2(Mathf.Clamp01(d.hold),1);
            bool countdown=d.state==MissionState.Countdown;
            timerCard.gameObject.SetActive(countdown||d.timed);
            timerLabel.text=countdown?"СТАРТ":"ОСТАЛОСЬ";
            timerValue.text=countdown?Mathf.CeilToInt(d.countdown).ToString():FormatTime(d.remaining);
            timerValue.color=!countdown&&d.remaining<10?new Color(1,.58f,.25f):theme.heading;
            resultCard.gameObject.SetActive(result);
            if(result)
            {
                resultIcon.sprite=d.icon;resultIcon.enabled=d.icon!=null;
                if(d.result.reason==MissionResultReason.Cancelled){resultHeading.text="Задание отменено";resultBody.text="Продолжай свободную поездку";}
                else if(d.result.reason==MissionResultReason.Timeout){resultHeading.text="Время вышло";resultBody.text="Вернись к станции, чтобы повторить";}
                else
                {
                    resultHeading.text=d.role==BubbleHudRole.Introduction?"Первая смена пройдена!":d.role==BubbleHudRole.Delivery?"Заказ доставлен!":d.role==BubbleHudRole.Race?"Круг завершён!":d.role==BubbleHudRole.Passenger?"Сквидвард успел на смену!":d.role==BubbleHudRole.Sprint?"Спринт завершён!":"Задание выполнено!";
                    resultBody.text=d.result.timed?"Время "+FormatTime(d.result.elapsed)+" · "+d.result.medal:"Ты на месте. Можно начинать смену!";
                    if(d.result.timed&&d.result.best>=0)resultBody.text+="\n"+(d.result.newRecord?"Новый рекорд! ":"Рекорд ")+FormatTime(d.result.best);
                }
            }
            bool nav=d.hasTarget&&!result&&d.cancel<=0&&d.state!=MissionState.Countdown;
            navigationCard.gameObject.SetActive(nav);
            if(nav){PresentNavigationText(d.targetCaption,d.distance);PositionNavigation(d.navigationPoint);}
            var recoveryNotice = VehicleRecovery != null ? VehicleRecovery.Notice : null;
            if (!result && recoveryNotice != null)
            {
                notice.transform.parent.gameObject.SetActive(true);
                notice.text = recoveryNotice;
                return;
            }
            if(runner!=null&&runner.State==MissionState.Active&&Time.unscaledTime<runner.CheckpointFlashUntil){notice.transform.parent.gameObject.SetActive(true);notice.text="Чекпойнт пройден!";return;}
            notice.transform.parent.gameObject.SetActive(Time.unscaledTime<recoveryUntil&&!result&&d.cancel<=0);
            notice.text="Положение восстановлено · следуй к цели";
        }

        void ConfigureTextFit()
        {
            textFitConfigured = true;
            FitText(details);
            FitText(freeText);
            FitText(timerLabel);
            FitText(timerValue);
            FitText(navigationText, minimumScale: .75f);
            FitText(resultHeading, allowWrap: true);
            FitText(resultBody, allowWrap: true);
            FitText(notice);
        }

        internal static void FitText(TMP_Text label, bool allowWrap = false, float minimumScale = .72f)
        {
            if (label == null) return;
            if (!label.enableAutoSizing)
            {
                label.fontSizeMax = label.fontSize;
                label.fontSizeMin = Mathf.Floor(label.fontSize * minimumScale);
                label.enableAutoSizing = true;
            }
            label.textWrappingMode = allowWrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        void PresentNavigationText(string caption, float distance)
        {
            const string separator = " · ";
            string range = distance.ToString("F0") + "\u00a0м";
            string inline = string.IsNullOrEmpty(caption) ? range : caption + separator + range;
            var margin = navigationText.margin;
            float width = navigationText.rectTransform.rect.width - margin.x - margin.z;
            if (inline == navigationInline && width == navigationWidth) return;

            navigationInline = inline;
            navigationWidth = width;
            float minimumScale = navigationText.fontSizeMin / navigationText.fontSizeMax;
            bool Fits(string line) => navigationText.GetPreferredValues(line).x * minimumScale <= width;

            if (string.IsNullOrEmpty(caption) || Fits(inline))
            {
                navigationText.text = inline;
                return;
            }

            // A long caption can already contain a title and a separate instruction.
            int split = caption.LastIndexOf(separator, StringComparison.Ordinal);
            if (split > 0 && !Fits(caption))
            {
                string title = caption.Substring(0, split);
                string instructionAndRange = caption.Substring(split + separator.Length) + separator + range;
                if (Fits(title) && Fits(instructionAndRange))
                {
                    navigationText.text = title + "\n" + instructionAndRange;
                    return;
                }
            }

            navigationText.text = caption + "\n" + range;
        }
        void ApplySafeArea()
        {
            var rect=Screen.safeArea;var screen=new Vector2Int(Screen.width,Screen.height);
            if(rect==lastSafe&&screen==lastScreen)return;lastSafe=rect;lastScreen=screen;
            safeArea.anchorMin=new Vector2(rect.xMin/Screen.width,rect.yMin/Screen.height);safeArea.anchorMax=new Vector2(rect.xMax/Screen.width,rect.yMax/Screen.height);
            safeArea.offsetMin=safeArea.offsetMax=Vector2.zero;
        }
        void PositionNavigation(Vector3 point)
        {
            var cam=Camera.main;if(cam==null)return;
            navigationCard.anchorMin=navigationCard.anchorMax=new Vector2(.5f,.82f);navigationCard.anchoredPosition=Vector2.zero;
            // The larger task card must not collide with navigation in a narrower Game view.
            if(missionCard.gameObject.activeSelf&&safeArea.rect.width>0)
            {
                float width=safeArea.rect.width,half=navigationCard.rect.width*.5f;
                float minimum=missionCard.anchoredPosition.x+missionCard.rect.width+16+half;
                if(width*.5f<minimum)
                {
                    if(minimum+half<=width-24)navigationCard.anchoredPosition=new Vector2(minimum-width*.5f,0);
                    else
                    {
                        float below=-missionCard.anchoredPosition.y+missionCard.rect.height+16+navigationCard.rect.height*.5f;
                        navigationCard.anchoredPosition=new Vector2(0,safeArea.rect.height*.18f-below);
                    }
                }
            }
            Vector3 delta=point-runner.vehicle.Position;delta.y=0;Vector3 forward=runner.vehicle.body.transform.forward;forward.y=0;
            float angle=-Vector3.SignedAngle(forward,delta,Vector3.up);
            direction.rectTransform.localRotation=Quaternion.Euler(0,0,Mathf.LerpAngle(direction.rectTransform.localEulerAngles.z,angle,1-Mathf.Exp(-10*Time.unscaledDeltaTime)));
        }
        public static string FormatTime(float seconds)
        {
            seconds=Mathf.Max(0,seconds);
            if(seconds<10)return (seconds>0?Mathf.Max(.1f,seconds):0).ToString("F1",System.Globalization.CultureInfo.InvariantCulture);
            int whole=Mathf.CeilToInt(seconds);return (whole/60)+":"+(whole%60).ToString("00");
        }
    }
    [Serializable] public struct HudPresentation
    {
        public MissionState state;public BubbleHudRole role;public string title,instruction,details,targetCaption;
        public Sprite icon;public float distance,hold,cancel,remaining,countdown;public bool hasTarget,near,timed;
        public Vector3 navigationPoint;public MissionResultSnapshot result;
    }
}
