using System;
using UnityEngine;

namespace Houston
{
    /// <summary>플레이어 설정 (PlayerPrefs에 저장). 볼륨·마우스 감도·화면 흔들림 줄이기.</summary>
    public static class HoustonSettings
    {
        const string KVol = "houston.volume", KSens = "houston.mouse", KReduce = "houston.reduceMotion";
        public static event Action Changed;

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(KVol, 0.8f);
            set { PlayerPrefs.SetFloat(KVol, Mathf.Clamp01(value)); Apply(); }
        }

        /// <summary>1 = 기본 감도의 100%</summary>
        public static float MouseScale
        {
            get => PlayerPrefs.GetFloat(KSens, 1f);
            set { PlayerPrefs.SetFloat(KSens, Mathf.Clamp(value, 0.25f, 2.5f)); Apply(); }
        }

        public static bool ReduceMotion
        {
            get => PlayerPrefs.GetInt(KReduce, 0) == 1;
            set { PlayerPrefs.SetInt(KReduce, value ? 1 : 0); Apply(); }
        }

        public static void Apply()
        {
            AudioListener.volume = Volume;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() => AudioListener.volume = Volume;
    }
}
