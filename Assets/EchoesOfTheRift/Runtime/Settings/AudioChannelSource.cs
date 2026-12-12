using UnityEngine;

namespace EchoesOfTheRift.Settings
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioChannelSource : MonoBehaviour
    {
        [SerializeField] private AudioChannelKind channel;
        [SerializeField] private AudioSource audioSource;
        private float authoredVolume = 1f;

        private void Awake()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource != null) authoredVolume = audioSource.volume;
        }

        private void OnEnable()
        {
            GameSettingsController.AudioLevelsChanged += ApplyVolume;
            ApplyVolume();
        }

        private void OnDisable()
        {
            GameSettingsController.AudioLevelsChanged -= ApplyVolume;
        }

        public void Configure(AudioChannelKind audioChannel, AudioSource source)
        {
            channel = audioChannel;
            audioSource = source;
            if (audioSource != null) authoredVolume = audioSource.volume;
            ApplyVolume();
        }

        public void SetAuthoredVolume(float volume)
        {
            authoredVolume = Mathf.Clamp01(volume);
            ApplyVolume();
        }

        private void ApplyVolume()
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource != null)
                audioSource.volume = authoredVolume * GameSettingsController.VolumeFor(channel);
        }
    }
}