using UnityEngine;

#if BUBBLERIDE_BHAPTICS
using Bhaptics.SDK2;
#endif

namespace BubbleRide.Gameplay
{
    internal static class BubbleSuitHaptics
    {
#if BUBBLERIDE_BHAPTICS
        static bool reportedError;
#endif

        [System.Diagnostics.Conditional("BUBBLERIDE_BHAPTICS")]
        public static void Play(string eventId, float intensity)
        {
#if BUBBLERIDE_BHAPTICS
            if (!Application.isPlaying || Time.timeScale <= 0f) return;

            bool isTest = eventId == "suit_test";
            try
            {
                // Reuse a request ID so repeated calls for the same event replace each other.
                int requestId = BhapticsLibrary.PlayParam(eventId, intensity, requestId: 1616);
                if (isTest && requestId == -1)
                    Debug.LogWarning("[BubbleRide bHaptics] suit_test failed. Check the linked app, [bhaptics] prefab and Player.");
                else if (isTest)
                    Debug.Log("[BubbleRide bHaptics] suit_test requested. Confirm that the vest vibrates.");
            }
            catch (System.Exception error)
            {
                if (!reportedError || isTest)
                    Debug.LogWarning($"[BubbleRide bHaptics] {eventId}: {error.Message}");
                reportedError = true;
            }
#endif
        }
    }
}
