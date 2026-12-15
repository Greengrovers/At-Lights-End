using System;
using UnityEngine;
using UnityEngine.UI;

namespace AtLightsEnd
{
    public sealed class MainMenuSettings : MonoBehaviour
    {
        private const string MusicVolumeKey = "AtLightsEnd.MusicVolume";
        private const string SfxVolumeKey = "AtLightsEnd.SfxVolume";

        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        internal static float MusicVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, 1f));
        public static float SoundEffectsVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, 1f));
        internal event Action Closed;

        private void OnEnable()
        {
            musicSlider.SetValueWithoutNotify(MusicVolume);
            sfxSlider.SetValueWithoutNotify(SoundEffectsVolume);
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
            sfxSlider.onValueChanged.AddListener(SetSoundEffectsVolume);
        }

        private void OnDisable()
        {
            musicSlider.onValueChanged.RemoveListener(SetMusicVolume);
            sfxSlider.onValueChanged.RemoveListener(SetSoundEffectsVolume);
            PlayerPrefs.Save();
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
            gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
