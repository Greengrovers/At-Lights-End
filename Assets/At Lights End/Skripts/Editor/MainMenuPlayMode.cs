using UnityEditor;
using UnityEditor.SceneManagement;

namespace AtLightsEnd.Editor
{
    internal static class MainMenuPlayMode
    {
        private const string MenuSceneGuid = "0af24444472194c469f96b4f247ade7d";

        [InitializeOnLoadMethod]
        private static void ConfigurePlayModeStart()
        {
            EditorApplication.delayCall += SetStartScene;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode && state != PlayModeStateChange.EnteredEditMode) return;
                SessionState.EraseInt(GameSceneContext.BoardTestKey);
                SetStartScene();
            };
        }

        internal static void StartBoard(int night)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || night < 1 || night > 3) return;
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(AssetDatabase.GUIDToAssetPath("bb9d06349224fb442a71e64dd8f60d53"));
            if (!scene) { UnityEngine.Debug.LogError("Prototype Nacht fehlt."); return; }
            SessionState.SetInt(GameSceneContext.BoardTestKey,night);
            EditorSceneManager.playModeStartScene=scene;
            EditorApplication.EnterPlaymode();
        }

        private static void SetStartScene()
        {
            if (SessionState.GetInt(GameSceneContext.BoardTestKey,0)!=0 && EditorApplication.isPlayingOrWillChangePlaymode) return;
            string path = AssetDatabase.GUIDToAssetPath(MenuSceneGuid);
            var menuScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (menuScene != null)
                EditorSceneManager.playModeStartScene = menuScene;
        }
    }
}
