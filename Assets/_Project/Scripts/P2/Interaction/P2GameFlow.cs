using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Houston.P2
{
    /// <summary>
    /// P2 씬의 시작·끝: 타이틀 → 클릭해서 시작 → 조작 설명, 의식을 잃으면 엔딩 03 화면 → R로 다시 시작.
    /// 확정안(12/13) ENDING 01: 업링크로 귀환 신호를 보낸 뒤 감염이 심해짐 → 의료 캡슐 치료를 마치면 생존 엔딩.
    /// </summary>
    public sealed class P2GameFlow : MonoBehaviour
    {
        public P2FirstPersonController controller;
        public P2Interactor interactor;
        public P2HealthDriver health;
        public string title = "HOUSTON";
        public string subtitle = "B-07 관제실";
        [Tooltip("시작 후 조작 설명을 띄울 시간 (초)")] public float controlsSeconds = 8f;
        public bool showTitle = true;

        bool started, ended, finalStage;
        [Tooltip("귀환 신호 전송 직후 감염을 최소 이 값까지 올린다 (확정안: 승인 뒤 증상 악화 → 캡슐로)")] public float finalInfection = 75f;
        [Tooltip("귀환 신호 뒤에는 이 값 위로 오르지 않는다 (확정안: ENDING 03은 승인 전에만 → 승인 뒤엔 쓰러지지 않고 캡슐로 가면 생존)")] public float finalInfectionCap = 92f;
        P2InfectionStatus finalInf;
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
            P2Progress.Changed += OnProgress;
            foreach (var pod in FindObjectsByType<P2MedPodController>())
                pod.onTreatmentFinished.AddListener(OnTreatmentFinished);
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
            if (finalStage && !ended && finalInf && finalInf.Level > finalInfectionCap) finalInf.SetInfection(finalInfectionCap);
            var hud = P2Hud.Instance; if (!hud) return;
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (!started && showTitle)
            {
                if ((mouse != null && mouse.leftButton.wasPressedThisFrame) || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)))
                    StartCoroutine(Begin());
                return;
            }
            if (ended && kb != null && kb.rKey.wasPressedThisFrame)
            {
                P2Progress.Reset();
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().name : gameObject.scene.name);
            }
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
            if (interactor) interactor.hintOverride = "WASD 이동|E 조작";
            yield return new WaitForSecondsRealtime(controlsSeconds);
            if (interactor) interactor.hintOverride = "";
        }

        void OnDestroy() { P2Progress.Changed -= OnProgress; }

        void OnProgress()
        {
            if (P2Progress.PilotLost && !ended) { ended = true; StartCoroutine(PilotLostEnding()); return; }
            // 2026-12-20 사용자: 귀환 코드를 넣으면 → 귀환 승인 완료 → 의자에 앉은 채 페이드 아웃 (레버·캡슐 단계 없이)
            if (P2Progress.ReturnAuthorized && !ended) { ended = true; StartCoroutine(ReturnEnding()); return; }
            if (finalStage || ended || !P2Progress.ReturnSignalSent) return;
            finalStage = true;
            var inf = health && health.infection ? health.infection : FindFirstObjectByType<P2InfectionStatus>();
            if (inf && inf.Level < finalInfection) inf.SetInfection(finalInfection);
            finalInf = inf;
            P2Sfx.Play(P2Sfx.Kind.Error, 0.5f);
        }

        void OnTreatmentFinished()
        {
            if (!finalStage || ended) return;
            ended = true;
            StartCoroutine(SurvivalEnding());
        }

        // 확정안 SEQ09 ENDING 01 — 두 사람의 귀환
        IEnumerator SurvivalEnding()
        {
            var hud = P2Hud.Instance;
            if (interactor) { interactor.hintOverride = ""; interactor.Locked = true; }
            if (health) health.enabled = false;
            if (progression) progression.SetGrowthEnabled(false);
            yield return new WaitForSecondsRealtime(1.5f);                       // 캡슐에서 안정되는 모습 잠깐
            foreach (var pod in FindObjectsByType<P2MedPodController>()) pod.enabled = false;   // 캡슐 안내 글자가 엔딩 화면에 겹치지 않게
            hud.ShowCard("", "", "", 1f);
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / 2.5f) { hud.SetCardAlpha(a); yield return null; }
            hud.SetCardAlpha(1f);
            yield return new WaitForSecondsRealtime(2f);
            // 2026-12-13 사용자: 덧붙인 설명 문장이 AI 말투 → 확정안 문구만, 무전은 자막처럼 한 줄씩
            yield return new WaitForSecondsRealtime(1.5f);                       // 암전, 경고음 없이 조용히
            hud.ShowCard("", "\"관제실, 들려? 나 돌아왔어.\"", "", 1f);
            yield return new WaitForSecondsRealtime(3f);
            hud.ShowCard("", "\"들려. 임무 성공이야.\"", "", 1f);
            yield return new WaitForSecondsRealtime(3f);
            hud.ShowCard("", "PILOT STATUS: ALIVE\nCONTROL STATUS: STABLE\nMISSION: COMPLETE\nCOLONIZATION DATA: SECURED", "", 1f);
            yield return new WaitForSecondsRealtime(5f);
            hud.ShowCard("", "두 사람은 살아남았고, 인류는 새로운 터전을 찾았다.", "ENDING 01", 1f);
            yield return new WaitForSecondsRealtime(5f);
            hud.ShowCard("HOUSTON", "", "R  다시 시작", 1f);   // 크레딧 내용은 팀이 정하면 채움
        }

        IEnumerator ReturnEnding()
        {
            var hud = P2Hud.Instance;
            if (health) health.enabled = false;
            if (progression) progression.SetGrowthEnabled(false);
            yield return new WaitForSecondsRealtime(3.5f);                       // 터미널에 승인 글이 다 찍히게
            if (interactor) { interactor.hintOverride = ""; interactor.Exit(); }  // 터미널 → 의자 시점
            yield return new WaitForSecondsRealtime(1.2f);
            if (interactor) interactor.Locked = true;
            P2Sfx.Play(P2Sfx.Kind.Confirm, 0.5f, 0.8f);
            hud.ShowCard("", "", "", 1f);
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / 3f) { hud.SetCardAlpha(a); yield return null; }
            hud.SetCardAlpha(1f);
            yield return new WaitForSecondsRealtime(1.5f);
            hud.ShowCard("", "RETURN AUTHORIZED", "", 1f);
            yield return new WaitForSecondsRealtime(2.5f);
            hud.ShowCard("", "\"관제실, 들려? 나 돌아왔어.\"", "", 1f);
            yield return new WaitForSecondsRealtime(3f);
            hud.ShowCard("", "\"들려. 임무 성공이야.\"", "", 1f);
            yield return new WaitForSecondsRealtime(3f);
            hud.ShowCard("", "두 사람은 살아남았고, 인류는 새로운 터전을 찾았다.", "ENDING 01", 1f);
            yield return new WaitForSecondsRealtime(5f);
            hud.ShowCard("HOUSTON", "", "R  다시 시작", 1f);   // 크레딧은 우진 님 작업
        }

        // 확정안 ENDING 02 우주선 소실 (P2 쪽): 업링크 맥박이 일자로 → 긴 신호음 → 엔딩
        IEnumerator PilotLostEnding()
        {
            var hud = P2Hud.Instance;
            P2Sfx.Play(P2Sfx.Kind.Flatline, 0.7f);
            var vital = FindAnyObjectByType<P2VitalScreen>(); if (vital) vital.SetPilotLost();
            yield return new WaitForSecondsRealtime(4f);
            if (interactor) { interactor.Exit(); interactor.hintOverride = ""; interactor.Locked = true; }
            if (controller) controller.SetInteractionMode(true);
            if (health) health.enabled = false;
            if (progression) progression.SetGrowthEnabled(false);
            hud.ShowCard("PILOT SIGNAL LOST", "ENDING 02", "", 1f);
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / 2f) { hud.SetCardAlpha(a); yield return null; }
            hud.SetCardAlpha(1f);
            yield return new WaitForSecondsRealtime(2f);
            hud.ShowCard("PILOT SIGNAL LOST", "ENDING 02", "R  다시 시작", 1f);
        }

        void OnCollapsed()
        {
            if (ended) return;
            ended = true;
            var vital = FindAnyObjectByType<P2VitalScreen>(); if (vital) vital.SetFlatline(true);   // P2 자신이 쓰러짐 → 생체 신호 일자
            StartCoroutine(EndCard());
        }

        IEnumerator EndCard()
        {
            var hud = P2Hud.Instance;
            yield return new WaitForSecondsRealtime(1.5f);
            hud.ShowCard("CONTROL SIGNAL LOST", "ENDING 03", "", 1f);
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / 2f) { hud.SetCardAlpha(a); yield return null; }
            hud.SetCardAlpha(1f);
            yield return new WaitForSecondsRealtime(2f);
            hud.ShowCard("CONTROL SIGNAL LOST", "ENDING 03", "R  다시 시작", 1f);
        }
    }
}
