using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Enzeun.Runtime
{
    /// <summary>설정 화면에서 바꾸는 볼륨 종류.</summary>
    public enum VolumeType
    {
        Normal,
        Master,
        Music,
        Sfx,
    }

    /// <summary>
    /// 플레이어 개인 설정(마우스 감도·볼륨). PlayerPrefs에 저장하고 모든 판에서 이어 쓴다.
    /// SO(PlayerData)는 공유 기본값이라 건드리지 않고, 여기 값은 그 위에 곱한다.
    /// 볼륨은 Feel 사운드 설정 SO 대신 믹서의 노출 파라미터를 직접 바꾼다(Feel 함수는 SO 값을 덮어쓴다).
    /// </summary>
    public static class GameSettings
    {
        #region Settings

        private const string SensitivityKey = "settings.mouseSensitivity";
        private const string MasterKey = "settings.volume.master";
        private const string MusicKey = "settings.volume.music";
        private const string SfxKey = "settings.volume.sfx";

        private const string MasterParameter = "MasterVolume";
        private const string MusicParameter = "MusicVolume";
        private const string SfxParameter = "SfxVolume";

        public const float MinSensitivity = 0.2f;
        public const float MaxSensitivity = 3f;

        /// <summary>설정이 바뀌었을 때 발생한다.</summary>
        public static event Action Changed;

        /// <summary>마우스 감도 배율. PlayerData의 기본 감도에 곱한다.</summary>
        public static float MouseSensitivity { get; private set; } = 1f;

        public static float MasterVolume { get; private set; } = 1f;
        public static float MusicVolume { get; private set; } = 1f;
        public static float SfxVolume { get; private set; } = 1f;

        private static bool _isLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // 에디터에서 도메인 리로드를 끈 경우에도 Play마다 다시 읽게 한다.
            _isLoaded = false;
            Changed = null;
        }

        /// <summary>저장된 값을 한 번만 읽는다. 여러 번 불러도 된다.</summary>
        public static void Load()
        {
            if (_isLoaded)
            {
                return;
            }

            _isLoaded = true;
            MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 1f), MinSensitivity, MaxSensitivity);
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 1f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 1f));
        }

        public static void SetMouseSensitivity(float value)
        {
            Load();
            float next = Mathf.Clamp(value, MinSensitivity, MaxSensitivity);
            if (Mathf.Approximately(MouseSensitivity, next))
            {
                return;
            }

            MouseSensitivity = next;
            PlayerPrefs.SetFloat(SensitivityKey, next);
            Changed?.Invoke();
        }

        public static float GetVolume(VolumeType type)
        {
            Load();
            switch (type)
            {
                case VolumeType.Master:
                    return MasterVolume;
                case VolumeType.Music:
                    return MusicVolume;
                case VolumeType.Sfx:
                    return SfxVolume;
                default:
                    return 1f;
            }
        }

        public static void SetVolume(VolumeType type, float value)
        {
            Load();
            float next = Mathf.Clamp01(value);
            if (Mathf.Approximately(GetVolume(type), next))
            {
                return;
            }

            switch (type)
            {
                case VolumeType.Master:
                    MasterVolume = next;
                    PlayerPrefs.SetFloat(MasterKey, next);
                    break;
                case VolumeType.Music:
                    MusicVolume = next;
                    PlayerPrefs.SetFloat(MusicKey, next);
                    break;
                case VolumeType.Sfx:
                    SfxVolume = next;
                    PlayerPrefs.SetFloat(SfxKey, next);
                    break;
                default:
                    return;
            }

            Changed?.Invoke();
        }

        /// <summary>
        /// 저장된 볼륨을 믹서에 넣는다. 믹서가 없으면 아무것도 하지 않는다.
        /// </summary>
        public static void ApplyAudio(AudioMixer mixer)
        {
            Load();
            if (mixer == null)
            {
                return;
            }

            mixer.SetFloat(MasterParameter, ToDecibel(MasterVolume));
            mixer.SetFloat(MusicParameter, ToDecibel(MusicVolume));
            mixer.SetFloat(SfxParameter, ToDecibel(SfxVolume));
        }

        /// <summary>0~1 볼륨을 믹서 데시벨로 바꾼다. 귀는 로그로 느끼므로 선형 슬라이더를 로그로 바꾼다.</summary>
        private static float ToDecibel(float volume)
        {
            return Mathf.Log10(Mathf.Max(volume, 0.0001f)) * 20f;
        }

        #endregion
    }
}
