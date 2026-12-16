using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-1100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class BubbleMenuPreviewCamera : MonoBehaviour
{
    public GameObject standaloneContent;

    private void Awake()
    {
        // The city can still load this scene additively when returning to its menu.
        if (standaloneContent != null && !SceneManager.GetSceneByPath("Assets/Scenes/_BubbleCityGame.unity").isLoaded) return;
        GetComponent<Camera>().enabled = false;
        if (standaloneContent != null) standaloneContent.SetActive(false);
        var listener = GetComponent<AudioListener>();
        if (listener != null) listener.enabled = false;
        var bridge = GetComponent<BubbleVrBootstrap>();
        if (bridge != null) bridge.enabled = false;
    }
}
