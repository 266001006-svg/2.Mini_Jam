using System.Collections;
using UnityEngine;

namespace MiniJam.Audio
{
    [RequireComponent(typeof(AudioSource))]
    public class SceneMusicPlayer : MonoBehaviour
    {
        [Header("Background Music")]
        [SerializeField] private AudioClip musicClip;
        [Range(0f, 1f)] [SerializeField] private float volume = 0.45f;
        [SerializeField] private bool playOnStart = true;
        [SerializeField] private bool loop = true;
        [Min(0f)] [SerializeField] private float fadeInDuration = 0.6f;

        private AudioSource _audioSource;
        private Coroutine _fadeRoutine;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            ConfigureSource();
        }

        private void Start()
        {
            if (playOnStart && musicClip != null)
            {
                PlayMusic();
            }
        }

        public void SetClip(AudioClip clip, float targetVolume = 0.45f)
        {
            musicClip = clip;
            volume = Mathf.Clamp01(targetVolume);
            if (_audioSource == null)
                _audioSource = GetComponent<AudioSource>();
            ConfigureSource();
        }

        public void PlayMusic()
        {
            if (musicClip == null || _audioSource == null)
                return;

            ConfigureSource();

            if (_fadeRoutine != null)
                StopCoroutine(_fadeRoutine);

            if (fadeInDuration > 0.01f)
            {
                _audioSource.volume = 0f;
                _audioSource.Play();
                _fadeRoutine = StartCoroutine(FadeInRoutine());
            }
            else
            {
                _audioSource.volume = volume;
                _audioSource.Play();
            }
        }

        public void StopMusic()
        {
            if (_fadeRoutine != null)
                StopCoroutine(_fadeRoutine);
            if (_audioSource != null)
                _audioSource.Stop();
        }

        private void ConfigureSource()
        {
            if (_audioSource == null)
                return;

            _audioSource.clip = musicClip;
            _audioSource.loop = loop;
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
            _audioSource.volume = volume;
        }

        private IEnumerator FadeInRoutine()
        {
            float elapsed = 0f;
            while (elapsed < fadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                _audioSource.volume = Mathf.Lerp(0f, volume, Mathf.Clamp01(elapsed / fadeInDuration));
                yield return null;
            }

            _audioSource.volume = volume;
            _fadeRoutine = null;
        }
    }
}
