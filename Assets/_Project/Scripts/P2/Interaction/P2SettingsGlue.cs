using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// 공용 설정·일시정지 메뉴를 P2 플레이어에 연결한다.
    /// 마우스 감도 → P2FirstPersonController.mouseSensitivity, 화면 흔들림 줄이기 → P2CameraEffects의 흔들림·FOV 펄스·비틀거림 끄기
    /// (흐림·비네트는 체력 신호라 유지). ESC: 화면·종이를 보는 중이면 그걸 나가고, 아니면 일시정지.
    /// </summary>
    public sealed class P2SettingsGlue : MonoBehaviour
    {
        public P2FirstPersonController controller;
        public P2CameraEffects effects;
        public P2Interactor interactor;
        public P2GameFlow flow;
        public P2HealthDriver health;
        float baseSensitivity;
        HoustonPauseMenu menu;

        void Reset()
        {
            controller = GetComponent<P2FirstPersonController>(); effects = GetComponent<P2CameraEffects>();
            interactor = GetComponent<P2Interactor>(); flow = GetComponent<P2GameFlow>(); health = GetComponent<P2HealthDriver>();
        }

        void Awake()
        {
            if (controller) baseSensitivity = controller.mouseSensitivity;
            menu = HoustonPauseMenu.Ensure(gameObject);
            // 팀원 상호작용 시스템이 보고 있는 중(ESC = 그쪽 나가기)이거나 다른 UI가 조작을 잠갔으면 일시정지 안 함
            menu.CanOpen = () => (!interactor || (!interactor.IsFocused && !interactor.TeamSystemBusy)) &&
                                 (!controller || !controller.IsInteracting) &&
                                 (!flow || (flow.Started && !flow.Ended)) && (!health || !health.Collapsed) &&
                                 (!interactor || Time.unscaledTime - interactor.LastExitTime > 0.6f);   // 바인더·화면 닫는 ESC 연타로 바로 열리지 않게 (2026-12-20 플레이테스트)
        }

        void OnEnable() { HoustonSettings.Changed += Apply; HoustonPauseMenu.PausedChanged += OnPaused; Apply(); }
        void OnDisable() { HoustonSettings.Changed -= Apply; HoustonPauseMenu.PausedChanged -= OnPaused; }

        void Apply()
        {
            if (controller) controller.mouseSensitivity = baseSensitivity * HoustonSettings.MouseScale;
            if (effects)
            {
                bool calm = HoustonSettings.ReduceMotion;
                effects.enablePhysicalMotion = !calm;
                effects.enableFovPulse = !calm;
                effects.enableStumble = !calm;
                effects.enableFovBreathing = !calm;
            }
        }

        void OnPaused(bool paused)
        {
            if (interactor) interactor.Locked = paused;
            if (controller && (!interactor || !interactor.IsFocused)) controller.SetInteractionMode(paused);
            if (!paused && isActiveAndEnabled) StartCoroutine(Relock());
        }

        // 메뉴를 ESC로 닫으면 같은 프레임에 이동 컨트롤러도 ESC를 받아 커서를 풀어 버림 → 한 프레임 뒤 다시 잠근다 (2026-12-20 플레이테스트)
        System.Collections.IEnumerator Relock()
        {
            yield return null;
            if (HoustonPauseMenu.Paused || (interactor && interactor.IsFocused) || (controller && controller.IsInteracting)) yield break;
            Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
        }
    }
}
