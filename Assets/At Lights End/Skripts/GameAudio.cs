using UnityEngine;

namespace AtLightsEnd
{
    internal sealed class GameAudio : MonoBehaviour
    {
        private const float MusicLevel = 0.35f;
        private const float CrossfadeSeconds = 1.5f;
        private static GameAudio instance;
        private static AudioClip click;
        private static AudioClip openBag;

        private AudioSource dayMusic;
        private AudioSource nightMusic;
        private AudioSource effects;
        private float nightMix;
        private float targetNightMix;
        private bool musicStarted;
        private bool crossfading;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            instance = null;
            click = openBag = null;
        }

        internal static void PlayClick()
        {
            if (click == null) click = Resources.Load<AudioClip>("Game Audio/GlobalUiClick1");
            PlayEffect(click);
        }

        internal static void PlayBag()
        {
            if (openBag == null) openBag = Resources.Load<AudioClip>("Game Audio/freesound_community-open-bag-96178");
            PlayEffect(openBag);
        }

        internal static void PlaySceneMusic(bool night) => GetOrCreate().SetSceneMusic(night);

        private void SetSceneMusic(bool night)
        {
            var incoming = night ? nightMusic : dayMusic;
            if (incoming.clip == null)
            {
                incoming.clip = Resources.Load<AudioClip>(night
                    ? "Game Audio/leberch-dark-academia-609498"
                    : "Game Audio/leberch-cozy-ambience-603940");
                if (incoming.clip == null) return;
            }

            float requestedMix = night ? 1f : 0f;
            if (musicStarted && requestedMix != targetNightMix) crossfading = true;
            targetNightMix = requestedMix;
            if (!musicStarted) nightMix = targetNightMix;
            musicStarted = true;
            ApplyMusicVolume();
            if (!incoming.isPlaying) incoming.Play();
        }

        internal static void StopMusic()
        {
            if (instance == null) return;
            instance.dayMusic.Stop();
            instance.nightMusic.Stop();
            instance.musicStarted = false;
            instance.crossfading = false;
        }

        internal static void RefreshMusicVolume()
        {
            if (instance != null) instance.ApplyMusicVolume();
        }

        private void Update()
        {
            if (!crossfading) return;
            nightMix = Mathf.MoveTowards(nightMix, targetNightMix, Time.unscaledDeltaTime / CrossfadeSeconds);
            ApplyMusicVolume();
            if (nightMix == targetNightMix)
            {
                crossfading = false;
                var outgoing = targetNightMix == 1f ? dayMusic : nightMusic;
                outgoing.Stop();
            }
        }

        private void ApplyMusicVolume()
        {
            float level = MusicLevel * MainMenuSettings.MusicVolume;
            dayMusic.volume = level * (1f - nightMix);
            nightMusic.volume = level * nightMix;
        }

        internal static void PlayEffect(AudioClip clip)
        {
            if (clip == null) return;
            float volume = MainMenuSettings.SoundEffectsVolume;
            if (volume <= 0f) return;
            GetOrCreate().effects.PlayOneShot(clip, volume);
        }

        private static GameAudio GetOrCreate()
        {
            if (instance != null) return instance;
            var audio = new GameObject("Game Audio");
            DontDestroyOnLoad(audio);
            instance = audio.AddComponent<GameAudio>();
            return instance;
        }

        private void Awake()
        {
            dayMusic = AddSource(gameObject);
            dayMusic.loop = true;
            nightMusic = AddSource(gameObject);
            nightMusic.loop = true;
            effects = AddSource(gameObject);
        }

        private static AudioSource AddSource(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
