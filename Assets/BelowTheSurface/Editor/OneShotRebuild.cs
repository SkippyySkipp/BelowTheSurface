#if UNITY_EDITOR
using UnityEditor;

namespace BelowTheSurface.Editor
{
    [InitializeOnLoad]
    internal static class OneShotRebuild
    {
        private const string SessionKey = "BTS_ResearchVesselRebuild_20261214";

        static OneShotRebuild()
        {
            EditorApplication.delayCall += Run;
        }

        private static void Run()
        {
            EditorApplication.delayCall -= Run;
            if (SessionState.GetBool(SessionKey, false))
                return;
            SessionState.SetBool(SessionKey, true);
            BelowTheSurfaceContentBuilder.BuildAll();
        }
    }
}
#endif
