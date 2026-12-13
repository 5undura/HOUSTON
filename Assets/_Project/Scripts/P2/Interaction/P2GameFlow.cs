using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Houston.P2
{
    /// <summary>
    /// P2 씬의 시작·끝: 타이틀 → 클릭해서 시작 → 조작 설명, 의식을 잃으면 엔딩 03 화면 → R로 다시 시작.
    /// </summary>
    public sealed class P2GameFlow : MonoBehaviour
    {
        public P2FirstPersonController controller;
        public P2Interactor interactor;
        public P2HealthDriver health;
        public string title = "HOUSTON";
        public string subtitle = "0명 탑승 중  ·  B-07 지하 관제실";
        [Tooltip("시작 후 조작 설명을 띄울 시간 (초)")] public float controlsSeconds = 8f;
        public bool showTitle = true;

        bool started, ended;
        P2InfectionProgression progression;
        public bool Started => started;
        public bool Ended => ended;

        void Reset()
        {
            controller = GetComponent<P2FirstPersonController>();
            interactor = GetComponent<P2Interactor>();
            health = GetComponent<P2HealthDriver>();
        }

        IEnumerator Start()
        {
            if (health) health.OnCollapsed += OnCollapsed;
            yield return null;                                   // HUD 준비
            var hud = P2Hud.Instance;
            if (!showTitle || !hud) { started = true; yield break; }
            if (controller) controller.SetInteractionMode(true); // 타이틀 동안 이동·시점 잠금, 커서 보임
            if (interactor) interactor.Locked = true;
            if (health) health.enabled = false;
            // 2026-12-12 플레이 테스트: 팀원 감염 진행이 타이틀 동안에도 올라 시작하자마자 기절 → 타이틀 동안 멈춤
            progression = health ? health.GetComponent<P2InfectionProgression>() : FindFirstObjectByType<P2InfectionProgression>();
            if (progression) progression.SetGrowthEnabled(false);
            hud.ShowCard(title, subtitle, "클릭해서 시작");
        }

        void Update()
        {
            var hud = P2Hud.Instance; if (!hud) return;
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (!started && showTitle)
            {
                if ((mouse != null && mouse.leftButton.wasPressedThisFrame) || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)))
                    StartCoroutine(Begin());
                return;
            }
            if (ended && kb != null && kb.rKey.wasPressedThisFrame)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().name : gameObject.scene.name);
        }

        IEnumerator Begin()
        {
            started = true;
            var hud = P2Hud.Instance;
            P2Sfx.Play(P2Sfx.Kind.Enter, 0.5f);
            if (controller) controller.SetInteractionMode(false);   // 커서 잠금, 이동 가능
            if (interactor) interactor.Locked = false;
            if (health) health.enabled = true;
            if (progression) progression.SetGrowthEnabled(true);
            for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime / 1.6f) { hud.SetCardAlpha(a); yield return null; }
            hud.SetCardAlpha(0f);
            if (interactor) interactor.hintOverride = "WASD  이동      마우스  둘러보기      E  조작      ESC  돌아가기";
            yield return new WaitForSecondsRealtime(controlsSeconds);
            if (interactor) interactor.hintOverride = "";
        }

        void OnCollapsed()
        {
            if (ended) return;
            ended = true;
            StartCoroutine(EndCard());
        }

        IEnumerator EndCard()
        {
            var hud = P2Hud.Instance;
            yield return new WaitForSecondsRealtime(1.5f);
            hud.ShowCard("SIGNAL LOST", "관제사가 의식을 잃었다. 조종사는 응답 없는 통신 속에 홀로 남는다.", "", 1f);
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / 2f) { hud.SetCardAlpha(a); yield return null; }
            hud.SetCardAlpha(1f);
            yield return new WaitForSecondsRealtime(2f);
            hud.ShowCard("SIGNAL LOST", "관제사가 의식을 잃었다. 조종사는 응답 없는 통신 속에 홀로 남는다.", "R  다시 시작", 1f);
        }
    }
}
