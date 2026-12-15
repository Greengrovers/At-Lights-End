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
        }

        private static void SetStartScene()
        {
            string path = AssetDatabase.GUIDToAssetPath(MenuSceneGuid);
            var menuScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            if (menuScene != null)
                EditorSceneManager.playModeStartScene = menuScene;
        }
    }
}
