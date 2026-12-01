using UnityEngine;

namespace Houston.P1
{
    [CreateAssetMenu(menuName = "HOUSTON/P1 Mission Profile")]
    public sealed class P1MissionProfile : ScriptableObject
    {
        public P1Scenario settings = new P1Scenario();

        private void OnValidate()
        {
            settings.initialLife = Mathf.Clamp(settings.initialLife, 0, P1MissionState.MaxLoad);
            settings.initialNav = Mathf.Clamp(settings.initialNav, 0, P1MissionState.MaxLoad);
            settings.initialComm = Mathf.Clamp(settings.initialComm, 0, P1MissionState.MaxLoad);
            settings.countdownSeconds = Mathf.Clamp(settings.countdownSeconds, 1f, 60f);
            settings.restartWindowSeconds = Mathf.Clamp(settings.restartWindowSeconds, .25f, 60f);
            settings.approachKms = Mathf.Max(1, settings.approachKms);
            settings.ke447c.gravity = Mathf.Max(.5f, settings.ke447c.gravity);
            settings.ke447d.gravity = Mathf.Max(.5f, settings.ke447d.gravity);
        }
    }
}
