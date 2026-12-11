using System;
using UnityEngine;

namespace ProjectLC
{
    // Editor Play Mode ignores vSync and ran uncapped (~270 fps on a 165 Hz display). The extra frames are
    // never shown, but they left the incremental GC no idle time, so collections landed as ~20 ms hitches.
    // Capping to the display refresh rate keeps every visible frame and lets the GC use the idle time.
    // Builds whose quality level enables vSync are untouched: vSync already paces them and overrides this.
    // All motion is time-based (unscaled/realtime), so presentation speed does not depend on the frame rate.
    static class FramePacing
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.targetFrameRate > 0) return;
            if (!Application.isEditor && QualitySettings.vSyncCount > 0) return;
            int refresh = (int)Math.Round(Screen.currentResolution.refreshRateRatio.value);
            if (refresh <= 0) return;
            Application.targetFrameRate = refresh;
#if UNITY_EDITOR
            // Domain reload is skipped on entering Play Mode, so restore explicitly when it ends.
            UnityEditor.EditorApplication.playModeStateChanged -= Restore;
            UnityEditor.EditorApplication.playModeStateChanged += Restore;
#endif
        }

#if UNITY_EDITOR
        // Leave the Editor uncapped again, exactly as it was before Play Mode. The Editor re-applies the
        // Play Mode value after ExitingPlayMode, so the reset must happen once Edit Mode is entered.
        static void Restore(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.EnteredEditMode) return;
            UnityEditor.EditorApplication.playModeStateChanged -= Restore;
            Application.targetFrameRate = -1;
        }
#endif
    }
}
