using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
namespace BubbleRide.Gameplay
{
    public sealed class BubbleOperatorPause : MonoBehaviour
    {
        public GameObject overlay;
        public UnityEngine.UI.Button resumeButton;
        public bool IsPaused { get; private set; }
        float previousScale;
        bool previousCursorVisible;
        CursorLockMode previousCursorLock;
        readonly InputAction pauseAction = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
        void OnEnable(){pauseAction.Enable();if(resumeButton!=null)resumeButton.onClick.AddListener(Resume);}
        void Update(){if(pauseAction.WasPressedThisFrame())Toggle();}
        public void Toggle(){if(IsPaused)Resume();else Pause();}
        public void Pause()
        {
            if(IsPaused)return;
            previousScale=Time.timeScale;previousCursorVisible=Cursor.visible;previousCursorLock=Cursor.lockState;
            IsPaused=true;Time.timeScale=0;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            if(overlay!=null)overlay.SetActive(true);
            if(resumeButton!=null&&EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }
        public void Resume()
        {
            if(!IsPaused)return;
            IsPaused=false;Time.timeScale=previousScale;Cursor.lockState=previousCursorLock;Cursor.visible=previousCursorVisible;
            if(overlay!=null)overlay.SetActive(false);
            if(EventSystem.current!=null&&resumeButton!=null&&EventSystem.current.currentSelectedGameObject==resumeButton.gameObject)EventSystem.current.SetSelectedGameObject(null);
        }
        void OnDisable(){pauseAction.Disable();Resume();if(resumeButton!=null)resumeButton.onClick.RemoveListener(Resume);}
        void OnDestroy() => pauseAction.Dispose();
    }
}
