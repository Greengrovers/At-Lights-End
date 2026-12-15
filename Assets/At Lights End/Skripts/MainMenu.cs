using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AtLightsEnd
{
    public sealed class MainMenu : MonoBehaviour
    {
        internal const string ScenePath = "Assets/At Lights End/Scenes/Main Menu.unity";
        [SerializeField] private string nextSceneName = "Assets/At Lights End/Scenes/Shool Day.unity";
        [SerializeField] private GameObject startPanel;
        [SerializeField] private MainMenuSettings settingsPrefab;
        [SerializeField] private GameObject creditsOverlayPanel;

        private MainMenuSettings settings;
        private bool quitting;

        private void Awake() => GameAudio.StopMusic();

        public void OnStartButtonPressed()
        {
            GameAudio.PlayClick();
            if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                Debug.LogError("The opening scene is missing from the build scene list: " + nextSceneName, this);
                return;
            }

            PlayerSession.ResetRun();
            SceneManager.LoadScene(nextSceneName, LoadSceneMode.Single);
        }

        public void OnCreditButtonPressed()
        {
            GameAudio.PlayClick();
            startPanel.SetActive(false);
            creditsOverlayPanel.SetActive(true);
        }

        public void OnCreditsBackButtonPressed()
        {
            GameAudio.PlayClick();
            creditsOverlayPanel.SetActive(false);
            ShowStartPanel();
        }

        public void OnSettingsButtonPressed()
        {
            GameAudio.PlayClick();
            if (settings == null)
            {
                settings = Instantiate(settingsPrefab);
                settings.Closed += ShowStartPanel;
            }
            startPanel.SetActive(false);
            settings.gameObject.SetActive(true);
        }

        private void ShowStartPanel() => startPanel.SetActive(true);

        public void OnQuitButtonPressed()
        {
            if (quitting) return;
            quitting = true;
            GameAudio.PlayClick();
            StartCoroutine(QuitAfterClick());
        }

        private IEnumerator QuitAfterClick()
        {
            yield return new WaitForSecondsRealtime(0.2f);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
