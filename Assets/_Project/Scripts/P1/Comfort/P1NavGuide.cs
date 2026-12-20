using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 항법 화면 맨 아래 줄에 지금 상황을 알려 준다 (도착, 정전, 막힘, 다음 할 일).
    /// 원래 안내는 시스템 PC 화면에만 나오고 이 줄은 "위치 확인 완료"에 멈춰 있어서, 행성에 도착해도 알 수 없었다.
    /// 도착했을 때는 알림음과 함께 잠깐 깜빡인다. 퍼즐 상태와 문구(P1MissionState)는 읽기만 한다.
    /// </summary>
    [DefaultExecutionOrder(2500)]
    public sealed class P1NavGuide : MonoBehaviour
    {
        const float BlinkSeconds = 4f;

        P1Mission mission;
        TMP_Text line;
        Color normal;
        P1Stage stage;
        int site = -1;
        bool wp1, wp2, report;
        string announce;
        float blinkUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Attach();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();

        static void Attach()
        {
            var mission = FindAnyObjectByType<P1Mission>();
            var confirm = FindAnyObjectByType<P1LocationConfirm>();
            if (!mission || !confirm || mission.GetComponent<P1NavGuide>()) return;
            var field = typeof(P1LocationConfirm).GetField("feedbackText", BindingFlags.NonPublic | BindingFlags.Instance);
            var line = field != null ? field.GetValue(confirm) as TMP_Text : null;
            if (!line) return;
            var guide = mission.gameObject.AddComponent<P1NavGuide>();
            guide.mission = mission; guide.line = line; guide.normal = line.color;
        }

        void LateUpdate()
        {
            var s = mission ? mission.State : null;
            if (s == null || !line) return;
            if (s.Stage != stage)
            {
                stage = s.Stage; site = -1;
                if (stage == P1Stage.SurveyA) Announce("행성 A 궤도");
                else if (stage == P1Stage.SurveyB) Announce("행성 B 궤도");
                else blinkUntil = 0f;
            }
            // 확정안 SEQ08 경유지 통과·귀환 코드
            if (s.Waypoint1Done != wp1) { wp1 = s.Waypoint1Done; if (wp1 && !s.AYeon) Announce("경유지 01 통과"); }
            if (s.Waypoint2Done != wp2) { wp2 = s.Waypoint2Done; if (wp2) Announce(s.AYeon ? "중력 도움 완료" : "경유지 02 통과"); }
            if (s.AwaitingApproval != report) { report = s.AwaitingApproval; if (report) Announce("귀환 코드 RT-2751"); }
            if (stage == P1Stage.SurveyA && !s.Moving && s.CurrentSite != site)
            {
                site = s.CurrentSite;
                if (site >= 0) Announce(s.AYeon ? "관측 구역 " + s.Position : "탐사 지점 A-0" + (site + 1));
            }

            bool impact = s.AYeon && s.Hazards > 0 && (s.ImpactLeft > 0 || s.Message.StartsWith("HAZARD"));
            if (impact)
            {
                blinkUntil = 0f;
                line.text = $"충돌 {s.Hazards}/{P1MissionState.MaxHazards}";
                line.color = s.Hazards == 1 ? new Color(1f, .72f, .25f) : new Color(1f, .32f, .18f);
                return;
            }
            bool news = Time.unscaledTime < blinkUntil && !s.Moving;
            string text = news ? announce : Guide(s);
            if (text == null) return;   // 위치 확인·고장 진단 단계는 원래 안내 그대로
            if (line.text != text) line.text = text;
            var c = normal;
            if (news && Mathf.Repeat(Time.unscaledTime, 0.7f) > 0.45f) c.a *= 0.15f;
            if (line.color != c) line.color = c;
        }

        void Announce(string text)
        {
            announce = text;
            blinkUntil = Time.unscaledTime + BlinkSeconds;
            P2.P2Sfx.Play(P2.P2Sfx.Kind.Beep, 0.9f);
        }

        // 화면이 좁아서 한 줄에 크게 나오려면 11자 안팎까지만
        static string Guide(P1MissionState s)
        {
            bool blocked = s.Message.StartsWith("PROXIMITY") || s.Message.StartsWith("EDGE OF CHART");
            if (s.AYeon && blocked) return "이동 범위 밖";
            switch (s.Stage)
            {
                case P1Stage.Diagnosis when s.AYeon:
                    return !s.Authorized || s.CircuitReady ? "시스템 PC 인증" : "항법 회로 정비";
                case P1Stage.FlightToA:
                    if (s.Outage) return "주전원 차단";
                    if (blocked) return "충돌 경고";
                    return s.Moving ? "이동 중" : s.AYeon ? "GO 길게 · 이동" : "소행성대";
                case P1Stage.SurveyA:
                    if (s.Moving) return "이동 중";
                    if (s.PrecisionDone) return s.AYeon ? "관제 확인 후 GO" : "MOVE · 출발";
                    if (s.CurrentSite < 0) return "행성 A 궤도";
                    if (!s.HasPhoto) return "사진 없음";
                    if (s.Message.StartsWith("PRECISION SCAN FAILED")) return "탐사 지점 부적합";
                    return "SCAN 10초";
                case P1Stage.CourseCorrection:
                    if (blocked) return "충돌 경고";
                    return s.Moving ? "이동 중" : "표류 · 항로 없음";
                case P1Stage.SurveyB:
                    if (s.LoggedB) return s.AYeon ? "GO · 귀환" : "MOVE · 귀환";
                    if (!s.HasPhoto) return "사진 없음";
                    return "SCAN 10초";
                case P1Stage.Emergency:
                    return "비상";
                case P1Stage.ReturnFault:
                    return s.AYeon ? "E-07 확인 · GO" : "귀환 연료 부족";
                case P1Stage.EmergencyRoute:
                    if (s.AwaitingApproval) return "관제 승인 대기";
                    if (s.Waypoint2Done) return s.AYeon ? "C-6 · REBOOT" : "E-4 대기";
                    if (s.Message.StartsWith("HAZARD")) return $"위험 진입 {s.Hazards}/3";
                    if (s.Message.StartsWith("WAYPOINT ORDER")) return "경유지 순서 오류";
                    if (blocked) return "충돌 경고";
                    if (s.Moving) return "이동 중";
                    if (s.AYeon) return "C-6 · 중력 도움";
                    return s.Waypoint1Done ? "다음 경유지 02" : "다음 경유지 01";
                case P1Stage.AutoReturn:
                    return s.AtEarth ? "지구 도착" : "자동 귀환 중";
                default:
                    return null;
            }
        }
    }
}
