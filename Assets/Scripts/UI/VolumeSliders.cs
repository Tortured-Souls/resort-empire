using ResortEmpire.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace ResortEmpire.UI
{
    /// <summary>Binds a sound and a music volume slider to <see cref="VolumeSettings"/>.</summary>
    public sealed class VolumeSliders : MonoBehaviour
    {
        [SerializeField] private Slider soundVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;

        private void OnEnable()
        {
            soundVolumeSlider.SetValueWithoutNotify(VolumeSettings.SoundVolume);
            musicVolumeSlider.SetValueWithoutNotify(VolumeSettings.MusicVolume);
            soundVolumeSlider.onValueChanged.AddListener(SetSoundVolume);
            musicVolumeSlider.onValueChanged.AddListener(SetMusicVolume);
        }

        private void OnDisable()
        {
            soundVolumeSlider.onValueChanged.RemoveListener(SetSoundVolume);
            musicVolumeSlider.onValueChanged.RemoveListener(SetMusicVolume);
        }

        private static void SetSoundVolume(float volume) => VolumeSettings.SoundVolume = volume;

        private static void SetMusicVolume(float volume) => VolumeSettings.MusicVolume = volume;
    }
}
