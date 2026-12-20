using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Houston.P1
{
    /// <summary>
    /// 완료 알림 시험판: 플레이어가 한 단계를 제대로 마치면 그 패널에서 "띠링" 성공음이 나고,
    /// 그 순간 바뀐 화면 문구(다음 할 일·상태)가 깜빡깜빡한다. 다음에 조작할 패널 앞에는 밝은 빛이
    /// 그 단계를 마칠 때까지 계속 깜빡인다. 다음 패널은 미션 규칙(노션 v2.0, Test_AYeon)을 읽어서 정한다. Test_Wonwoo_Horror 씬에만 있는 P1HullDamage가 실행 중에 붙인다.
    /// 퍼즐과 미션 상태(P1MissionState)는 읽기만 한다. 항법 화면 아래 줄이 이미 삐 소리로 알리는 것(행성 궤도 도착·경유지·귀환 코드)은 겹치지 않게 뺀다.
    /// </summary>
    [DefaultExecutionOrder(32002)]   // 화면 문구를 정하는 스크립트들 뒤에 반짝임을 덧씌운다
    public sealed class P1StepFeedback : MonoBehaviour
    {
        const int Rate = 44100;
        const float BlinkSeconds = 1.6f;

        P1Mission mission;
        bool ready;
        AudioSource src;
        AudioClip chime, bigChime;
        Transform repair, cameraPanel, system, nav;

        // 직전 상태
        bool errorRead, authorized, powered, wiring, wiringVerified, calibrated, powerReady, knobOne, outage;
        bool scanned, photo, loggedA, loggedB, sync, committed, rebooted, atEarth, stable;
        P1Recovery recovery;
        P1Stage stage;

        // 화면 문구 반짝임
        sealed class Line { public TMP_Text text; public string last; public float blinkUntil; public Color color; public readonly Queue<float> changes = new Queue<float>(); }
        readonly List<Line> lines = new List<Line>();
        float eventAt = -99f;

        // 다음 패널 빛
        Transform target;
        Light hint;
        float hintStart = -99f;
        readonly Dictionary<Transform, Vector3> hintSpots = new Dictionary<Transform, Vector3>();
        Vector3 cabinCenter;
        const float BlinkPeriod = .7f;   // 0.7초마다 한 번 깜빡

        void Update()
        {
            if (!ready) { TrySetup(); return; }
            var s = mission.State;
            if (s == null) return;

            // 오류 확인·승인 코드 (시스템 PC)
            Check(ref errorRead, s.ErrorRead, system, "오류 확인");
            Check(ref authorized, s.Authorized, system, "승인 코드");
            // 수리 패널: 전원·배선·노브·전력 배분
            Check(ref powered, s.PanelPowered, repair, "패널 전원");
            Check(ref wiring, s.WiringDone, repair, "배선 완료");
            Check(ref wiringVerified, s.WiringVerified, repair, "배선 확인");
            Check(ref calibrated, s.Calibrated, repair, "노브 보정");
            Check(ref powerReady, s.PowerReady, repair, "전력 배분");
            Check(ref knobOne, s.KnobStepOneDone, system, "노브 1단계");
            if (s.Recovery > recovery && recovery != P1Recovery.None) Done(repair, "복구 단계 " + s.Recovery);
            recovery = s.Recovery;
            // 정전 복구
            if (outage && !s.Outage) Done(system, "정전 복구", true);
            outage = s.Outage;
            // 카메라: 사진·스캔·기록
            Check(ref photo, s.HasPhoto, cameraPanel, "사진");
            Check(ref scanned, s.Scanned, cameraPanel, "스캔");
            Check(ref loggedA, s.PrecisionDone, cameraPanel, "행성 A 기록", true);
            Check(ref loggedB, s.LoggedB, cameraPanel, "행성 B 기록", true);
            Check(ref sync, s.SyncArmed, system, "동기화");
            Check(ref committed, s.Committed, system, "전력 확정");
            Check(ref rebooted, s.Rebooted, system, "재부팅", true);
            Check(ref stable, s.ControlStable, nav, "제어 안정");
            Check(ref atEarth, s.AtEarth, nav, "지구 도착", true);
            // 단계가 넘어갈 때 (행성 궤도 도착은 항법 화면 줄이 이미 삐 소리로 알린다)
            if (s.Stage != stage)
            {
                bool navAnnounces = s.Stage == P1Stage.SurveyA || s.Stage == P1Stage.SurveyB || s.Stage == P1Stage.Ending;
                if (s.Stage > stage && !navAnnounces) Done(nav, "다음 단계 " + s.Stage);
                stage = s.Stage;
            }
        }

        void Check(ref bool was, bool now, Transform at, string what, bool big = false)
        {
            if (now && !was) Done(at, what, big);
            was = now;
        }

        void Done(Transform at, string what, bool big = false)
        {
            if (Time.time - eventAt < .15f) return;   // 한 번에 여러 개가 바뀌면 소리는 한 번만
            eventAt = Time.time;
            if (src)
            {
                src.transform.position = at ? at.position + Vector3.up * .3f : Camera.main ? Camera.main.transform.position : Vector3.zero;
                src.PlayOneShot(big ? bigChime : chime, big ? .55f : .45f);
            }
            Debug.Log("[HOUSTON P1] 완료 알림: " + what);
        }

        int blinkStarted;
        static float LastOf(Queue<float> q) { float v = 0f; foreach (var x in q) v = x; return v; }

        void LateUpdate()
        {
            if (!ready) return;
            float now = Time.time;
            int before = blinkStarted;
            UpdateHint(now);
            foreach (var l in lines)
            {
                if (!l.text) continue;
                string t = l.text.text;
                if (!ReferenceEquals(t, l.last) && t != l.last)
                {
                    l.last = t;
                    l.changes.Enqueue(now);
                }
                while (l.changes.Count > 0 && now - l.changes.Peek() > 2f) l.changes.Dequeue();
                // 완료 직전·직후 1초 안에 바뀐 문구만 깜빡인다. 계속 바뀌는 숫자(타이머·좌표·드래그 중 값)는 2초에 4번 넘게 바뀌므로 뺀다
                bool changedNearEvent = l.changes.Count > 0 && Mathf.Abs(LastOf(l.changes) - eventAt) < 1f && now - eventAt < 1f;
                if (changedNearEvent && l.changes.Count < 4 && l.text.isActiveAndEnabled && l.blinkUntil <= 0f)
                {
                    l.color = l.text.color;
                    l.blinkUntil = now + BlinkSeconds;
                    blinkStarted++;
                }
                if (l.blinkUntil > 0f)
                {
                    if (now >= l.blinkUntil) { l.text.color = l.color; l.blinkUntil = 0f; continue; }
                    // 항법 화면 줄처럼 켜졌다 꺼졌다 세 번
                    float u = 1f - (l.blinkUntil - now) / BlinkSeconds;
                    var c = l.color;
                    if (Mathf.Repeat(u * 3f, 1f) > .55f) c.a *= .12f;
                    l.text.color = c;
                }
            }
            if (blinkStarted > before) Debug.Log($"[HOUSTON P1] 문구 깜빡임 {blinkStarted - before}개");
        }

        // ───────── 다음에 조작할 패널 ─────────

        Transform NextPanel(P1MissionState s)
        {
            if (s.Ending != P1Ending.None || s.Stage == P1Stage.AutoReturn || s.Stage == P1Stage.Ending) return null;
            if (s.Stage == P1Stage.Location) return nav;
            if (s.Outage)
            {
                if (s.AYeon) return s.Recovery == P1Recovery.Code || s.Recovery == P1Recovery.Reboot ? system : repair;
                return system;   // 예전 규칙: 노브 단계마다 재시작
            }
            if (s.Stage == P1Stage.Diagnosis)
            {
                if (!s.Authorized) return system;
                if (!s.PanelPowered || !s.WiringDone || !s.CircuitReady) return repair;
                return system;   // 배선 확인 코드
            }
            if (s.Stage == P1Stage.SurveyA) return s.CurrentSite >= 0 && !s.Moving && !(s.AYeon && s.PrecisionDone) ? cameraPanel : nav;
            if (s.Stage == P1Stage.SurveyB) return s.LoggedB ? nav : cameraPanel;
            if (s.Stage == P1Stage.EmergencyRoute) return s.Rebooted ? null : s.Waypoint2Done ? system : nav;
            if (s.Stage == P1Stage.Emergency) return repair;
            return nav;   // 비행·항로 수정·귀환 고장
        }

        void UpdateHint(float now)
        {
            if (!hint) return;
            var next = NextPanel(mission.State);
            if (next != target)
            {
                target = next;
                if (target) { hint.transform.position = Spot(target); hintStart = now + .25f; Debug.Log("[HOUSTON P1] 다음 패널: " + target.name); }   // 띠링 뒤에 깜빡
            }
            if (!target) { hint.intensity = 0f; hint.enabled = false; return; }
            // 그 단계를 마쳐서 다음 패널이 바뀔 때까지 계속 깜빡인다
            float u = (now - hintStart) / BlinkPeriod;
            float k = u >= 0f && Mathf.Repeat(u, 1f) < .55f ? 1f : 0f;
            hint.intensity = k * (HoustonSettings.ReduceMotion ? 1.2f : 2.2f);
            hint.enabled = k > 0f;
        }

        // 패널 앞, 방 가운데 쪽으로 조금 나온 자리
        Vector3 Spot(Transform panel)
        {
            if (hintSpots.TryGetValue(panel, out var p)) return p;
            var rs = panel.GetComponentsInChildren<Renderer>();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(panel.position, Vector3.one * .5f);
            foreach (var r in rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
            var toCenter = cabinCenter - b.center; toCenter.y = 0f;
            p = b.center + (toCenter.sqrMagnitude > .01f ? toCenter.normalized * .45f : Vector3.zero) + Vector3.up * .1f;
            hintSpots[panel] = p;
            return p;
        }

        void OnDisable()
        {
            foreach (var l in lines) if (l.text && l.blinkUntil > 0f) { l.text.color = l.color; l.blinkUntil = 0f; }
        }

        void TrySetup()
        {
            if (!mission) mission = FindAnyObjectByType<P1Mission>();
            if (!mission || mission.State == null) return;
            if (Time.timeSinceLevelLoad < .5f) return;   // 화면 문구(한국어 화면 등)가 다 만들어진 뒤에 시작

            chime = MakeChime(false); bigChime = MakeChime(true);
            var go = new GameObject("P1_StepChime");
            go.transform.SetParent(transform, false);
            src = go.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = .55f; src.minDistance = 1.2f; src.maxDistance = 8f; src.dopplerLevel = 0f;

            repair = Find("P1_RepairPanel_01"); cameraPanel = Find("P1_CameraPanel_01");
            system = Find("P1_SystemPC_01"); nav = Find("P1_NavConsole_01");
            var cabin = Find("P1_Cabin_01");
            cabinCenter = cabin ? cabin.position : Vector3.zero;
            var hg = new GameObject("P1_NextPanelHint");
            hg.transform.SetParent(transform, false);
            hint = hg.AddComponent<Light>();
            hint.type = LightType.Point; hint.color = new Color(.75f, .95f, 1f); hint.range = 1.5f; hint.intensity = 0f;
            hint.shadows = LightShadows.None; hint.enabled = false;
            target = null;

            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
                if (t.canvas == null || t.canvas.renderMode == RenderMode.WorldSpace)   // 조종실 화면 문구만 (자막·메뉴 같은 화면 UI는 제외)
                    lines.Add(new Line { text = t, last = t.text });

            var s = mission.State;
            errorRead = s.ErrorRead; authorized = s.Authorized; powered = s.PanelPowered; wiring = s.WiringDone; wiringVerified = s.WiringVerified;
            calibrated = s.Calibrated; powerReady = s.PowerReady; knobOne = s.KnobStepOneDone; outage = s.Outage; recovery = s.Recovery;
            scanned = s.Scanned; photo = s.HasPhoto; loggedA = s.PrecisionDone; loggedB = s.LoggedB; sync = s.SyncArmed; committed = s.Committed;
            rebooted = s.Rebooted; atEarth = s.AtEarth; stable = s.ControlStable; stage = s.Stage;
            ready = true;
            Debug.Log($"[HOUSTON P1] 완료 알림 시험판 켜짐 (화면 문구 {lines.Count}개, 패널 {(repair ? 1 : 0) + (cameraPanel ? 1 : 0) + (system ? 1 : 0) + (nav ? 1 : 0)}/4)");
        }

        static Transform Find(string name) { var g = GameObject.Find(name); return g ? g.transform : null; }

        // 띠링: 맑은 두 음이 위로 올라간다. 큰 완료(정전 복구·기록·재부팅)는 세 음
        static AudioClip MakeChime(bool big)
        {
            float[] notes = big ? new[] { 784f, 988f, 1319f } : new[] { 988f, 1319f };
            const float step = .09f, tail = .45f;
            float len = step * (notes.Length - 1) + tail;
            int n = (int)(Rate * len);
            var d = new float[n];
            for (int k = 0; k < notes.Length; k++)
            {
                int start = (int)(Rate * step * k);
                for (int i = start; i < n; i++)
                {
                    float t = (float)(i - start) / Rate;
                    float env = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 7f);
                    float f = notes[k];
                    d[i] += (Mathf.Sin(2 * Mathf.PI * f * t) + .25f * Mathf.Sin(2 * Mathf.PI * f * 2f * t)) * env * .32f;
                }
            }
            var clip = AudioClip.Create(big ? "StepChimeBig" : "StepChime", n, 1, Rate, false);
            clip.SetData(d, 0);
            return clip;
        }
    }
}
