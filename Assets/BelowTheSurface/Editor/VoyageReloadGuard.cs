using UnityEditor;
using UnityEngine;

namespace BelowTheSurface.Editor
{
    // The live world owns native Steam callbacks and runtime-only rendering,
    // audio and UI graphs. Loading new assemblies mid-voyage drops those handles.
    [InitializeOnLoad]
    internal static class VoyageReloadGuard
    {
        static bool locked;
        static VoyageReloadGuard()
        {
            if (Application.isBatchMode) return;
            EditorApplication.playModeStateChanged += OnModeChanged;
            EditorApplication.quitting += Release;
        }

        static void OnModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode && !locked)
            {
                EditorApplication.LockReloadAssemblies();
                locked = true;
            }
            if (change == PlayModeStateChange.ExitingPlayMode || change == PlayModeStateChange.EnteredEditMode)
                Release();
        }

        static void Release()
        {
            if (!locked) return;
            locked = false;
            EditorApplication.UnlockReloadAssemblies();
        }
    }
}
