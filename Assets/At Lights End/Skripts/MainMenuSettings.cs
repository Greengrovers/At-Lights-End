using System;
using UnityEngine;
using UnityEngine.UI;

namespace AtLightsEnd
{
    public sealed class MainMenuSettings : MonoBehaviour
    {
        private const string MusicVolumeKey = "AtLightsEnd.MusicVolume";
        private const string SfxVolumeKey = "AtLightsEnd.SfxVolume";
        private const string TypingKey = "AtLightsEnd.Typewriter";
        private const string AnimationKey = "AtLightsEnd.TextAnimations";
        internal static bool TypingEnabled => PlayerPrefs.GetInt(TypingKey, 1) != 0;
        internal static bool AnimationsEnabled => PlayerPrefs.GetInt(AnimationKey, 1) != 0;

        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private GameObject audioPanel, textPanel;
        [SerializeField] private Button textButton;
        [SerializeField] private RectTransform backButton;
        [SerializeField] private Toggle typingToggle, animationToggle;
        internal static float MusicVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));
        public static float SoundEffectsVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));
        internal event Action Closed;

        private void OnEnable()
        {
            ShowText(false);
            typingToggle.SetIsOnWithoutNotify(TypingEnabled);
            animationToggle.SetIsOnWithoutNotify(AnimationsEnabled);
            typingToggle.onValueChanged.AddListener(SetTyping);
            animationToggle.onValueChanged.AddListener(SetAnimations);
            textButton.onClick.AddListener(OpenText);
            musicSlider.SetValueWithoutNotify(MusicVolume);
            sfxSlider.SetValueWithoutNotify(SoundEffectsVolume);
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
            sfxSlider.onValueChanged.AddListener(SetSoundEffectsVolume);
        }

        private void OnDisable()
        {
            typingToggle.onValueChanged.RemoveListener(SetTyping);
            animationToggle.onValueChanged.RemoveListener(SetAnimations);
            textButton.onClick.RemoveListener(OpenText);
            musicSlider.onValueChanged.RemoveListener(SetMusicVolume);
            sfxSlider.onValueChanged.RemoveListener(SetSoundEffectsVolume);
            PlayerPrefs.Save();
        }

        private void ShowText(bool open)
        {
            audioPanel.SetActive(!open);
            textPanel.SetActive(open);
            textButton.gameObject.SetActive(!open);
            var position = backButton.anchoredPosition;
            position.x = open ? 0f : -((RectTransform)textButton.transform).anchoredPosition.x;
            backButton.anchoredPosition = position;
        }

        private void OpenText() { GameAudio.PlayClick(); ShowText(true); }
        private static void SetTyping(bool value) => SaveOption(TypingKey, value);
        private static void SetAnimations(bool value) => SaveOption(AnimationKey, value);
        private static void SaveOption(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            GameAudio.PlayClick();
        }

        private static void SetMusicVolume(float value)
        {
            PlayerPrefs.SetFloat(MusicVolumeKey, value);
            GameAudio.RefreshMusicVolume();
        }
        private static void SetSoundEffectsVolume(float value) => PlayerPrefs.SetFloat(SfxVolumeKey, value);

        public void OnBackButtonPressed()
        {
            GameAudio.PlayClick();
            if (textPanel.activeSelf) { ShowText(false); return; }
            gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
