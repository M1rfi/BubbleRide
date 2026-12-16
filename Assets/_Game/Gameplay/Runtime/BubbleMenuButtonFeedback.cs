using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BubbleRide.Gameplay
{
    // Swap the painted art instead of multiplying a blue texture by a tint.
    public sealed class BubbleMenuButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Button button;
        public Image background;
        public TMP_Text label;
        public Sprite blue, gold;
        public Color normalText = Color.white;
        public Color highlightedText = new Color(.025f, .07f, .22f);
        static bool navigationMode;
        public static void UseNavigation() => navigationMode = true;
        bool hovered;
        bool wasHighlighted;
        void OnEnable() { hovered = wasHighlighted = false; if(button!=null)button.onClick.AddListener(ClickSound); Refresh(); }
        void OnDisable() { hovered = wasHighlighted = false; if(button!=null)button.onClick.RemoveListener(ClickSound); }
        void ClickSound()
        {
            var menus=GetComponentInParent<BubbleGameMenus>();
            if(menus!=null&&(button==menus.settingsBack||button==menus.resumeButton))return;
            BubbleGameAudio.Instance?.Play("S11",true);
        }
        public void OnPointerEnter(PointerEventData data) { navigationMode = false; hovered = true; Refresh(); }
        public void OnPointerExit(PointerEventData data) { hovered = false; Refresh(); }
        public void OnSelect(BaseEventData data) => Refresh();
        public void OnDeselect(BaseEventData data) => Refresh();
        void LateUpdate() => Refresh();
        public void Refresh()
        {
            if (button == null || background == null || label == null) return;
            bool active = button.IsInteractable();
            bool focused = navigationMode && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
            bool yellow = active && (hovered || focused);
            if(yellow&&!wasHighlighted)BubbleGameAudio.Instance?.Play("S12",true);
            wasHighlighted=yellow;
            background.sprite = yellow ? gold : blue;
            background.color = active ? Color.white : new Color(.65f, .65f, .65f, 1);
            label.color = yellow ? highlightedText : normalText;
        }
    }
}
