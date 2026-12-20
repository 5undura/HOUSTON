using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Houston.P1
{
    /// <summary>
    /// 완료 알림 시험판: 플레이어가 한 단계를 제대로 마치면 그 패널에서 "띠링" 성공음이 나고,
    /// 그 순간 바뀐 화면 문구(다음 할 일·상태)가 깜빡깜빡한다. 다음에 조작할 패널은 화면 테두리가
    /// 초록색으로 은은하게 빛나며 그 단계를 마칠 때까지 계속 깜빡인다. 그 단계에서 봐야 하는 화면 하나만 깜빡이며, 미션 규칙(노션 v2.0, Test_AYeon)을 읽어서 정한다. Test_Wonwoo_Horror 씬에만 있는 P1HullDamage가 실행 중에 붙인다.
    /// 퍼즐과 미션 상태(P1MissionState)는 읽기만 한다. 항법 화면 아래 줄이 이미 삐 소리로 알리는 것(행성 궤도 도착·경유지·귀환 코드)은 겹치지 않게 뺀다. 정전이 시작될 때도 사이렌이 울리므로 소리를 내지 않는다.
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
        Transform repair, cameraPanel, system, nav, photoPanel;
        P1ExternalCamera outsideCamera; bool outsidePhoto;
        // 화면 하나하나 (그 단계에서 플레이어가 봐야 하는 화면만 깜빡인다)
        Transform photoScreen, coordScreen, radarScreen, scanScreen, errorScreen, powerScreen;

        // 직전 상태
        bool errorRead, authorized, powered, wiring, wiringVerified, calibrated, powerReady, knobOne, outage, fusesOk;
        bool scanned, photo, loggedA, loggedB, sync, committed, rebooted, atEarth, stable;
        P1Recovery recovery;
        P1Stage stage;

        // 화면 문구 반짝임
        sealed class Line { public TMP_Text text; public string last; public float blinkUntil; public Color color; public readonly Queue<float> changes = new Queue<float>(); }
        readonly List<Line> lines = new List<Line>();
        float eventAt = -99f, quietUntil = -99f;

        // 다음 패널 화면 테두리
        Transform target;
        float hintStart = -99f;
        readonly Dictionary<Transform, List<LineRenderer>> frames = new Dictionary<Transform, List<LineRenderer>>();
        Material frameMat;
        P1HullDamage hull;
        const float BlinkPeriod = 1.1f;   // 1.1초마다 한 번 은은하게
        static readonly Color FrameGreen = new Color(.2f, 1f, .35f);   // 진한 형광 초록
        const float NeonBoost = 2.6f;   // 1보다 밝게 그려서 조종실 블룸(문턱 0.9)에 걸려 번진다
        static readonly float[] LayerWidth = { .009f, .028f, .065f };   // 심지 · 안쪽 빛 · 바깥 번짐
        static readonly float[] LayerAlpha = { 1f, .4f, .12f };

        void Update()
        {
            if (!ready) { TrySetup(); return; }
            var s = mission.State;
            if (s == null) return;
            // 정전이 시작되는 순간은 사이렌 경보가 울리므로 알림음을 내지 않는다 (사용자 요청).
            // 이때 오류 코드가 모니터에 저절로 떠서 "오류 확인"이 같이 바뀌므로, 2초 동안 조용히 둔다
            if (s.Outage && !outage) quietUntil = Time.time + 2f;

            // 오류 확인·승인 코드 (시스템 PC)
            Check(ref errorRead, s.ErrorRead, system, "오류 확인");
            Check(ref authorized, s.Authorized, system, "승인 코드");
            // 수리 패널: 전원·배선·노브·전력 배분
            Check(ref powered, s.PanelPowered, repair, "패널 전원");
            Check(ref wiring, s.WiringDone, repair, "배선 완료");
            Check(ref wiringVerified, s.WiringVerified, repair, "배선 확인");
            Check(ref fusesOk, s.Fuse(0) && s.Fuse(1), repair, "퓨즈 교체");   // 끊어진 퓨즈를 갈아 끼우면 (사용자 요청)
            Check(ref calibrated, s.Calibrated, repair, "노브 보정");
            Check(ref powerReady, s.PowerReady, repair, "전력 배분");
            Check(ref knobOne, s.KnobStepOneDone, system, "노브 1단계");
            if (s.Recovery > recovery && recovery != P1Recovery.None) Done(repair, "복구 단계 " + s.Recovery);
            recovery = s.Recovery;
            // 정전 복구
            if (outage && !s.Outage) Done(system, "정전 복구", true);
            outage = s.Outage;
            // 처음 관측 사진
            if (outsideCamera) Check(ref outsidePhoto, outsideCamera.HasTakenPhoto, photoPanel, "관측 사진");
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
                if (s.Stage == P1Stage.CourseCorrection) navAnnounces = true;   // 표류는 축하할 일이 아니다: 성공음 대신 표류 연출(P1HullDamage)이 알린다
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
            if (Time.time < quietUntil) { Debug.Log("[HOUSTON P1] 정전 경보 중이라 알림음 생략: " + what); return; }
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

        // 지금 단계에서 플레이어가 봐야 하는 화면 하나
        Transform NextPanel(P1MissionState s)
        {
            if (s.Ending != P1Ending.None || s.Stage == P1Stage.AutoReturn || s.Stage == P1Stage.Ending) return null;
            if (s.Stage == P1Stage.Location)   // 처음: 관측 사진을 찍어야 위치를 입력할 수 있다
                return outsideCamera && !outsideCamera.HasTakenPhoto ? photoScreen : coordScreen;
            if (s.Outage)
            {
                if (s.AYeon) return s.Recovery == P1Recovery.Code || s.Recovery == P1Recovery.Reboot ? errorScreen : powerScreen;
                return errorScreen;   // 예전 규칙: 노브 단계마다 재시작
            }
            if (s.Stage == P1Stage.Diagnosis)
            {
                if (!s.Authorized) return errorScreen;
                if (!s.PanelPowered || !s.WiringDone || !s.CircuitReady) return powerScreen;
                return errorScreen;   // 배선 확인 코드
            }
            Transform survey = s.HasPhoto ? scanScreen : photoScreen;   // 사진을 찍고 나면 탐사 기록 화면에 결과가 나온다
            if (s.Stage == P1Stage.SurveyA) return s.CurrentSite >= 0 && !s.Moving && !(s.AYeon && s.PrecisionDone) ? survey : radarScreen;   // 아연님: 정밀 탐사를 마치면 레이더로
            if (s.Stage == P1Stage.SurveyB) return s.LoggedB ? radarScreen : survey;
            if (s.Stage == P1Stage.EmergencyRoute) return s.Rebooted ? null : s.Waypoint2Done ? errorScreen : radarScreen;
            if (s.Stage == P1Stage.Emergency) return powerScreen;
            return radarScreen;   // 비행·항로 수정·귀환 고장: 레이더 화면에 비행 상태와 장애물
        }

        void UpdateHint(float now)
        {
            if (!frameMat) return;
            var next = NextPanel(mission.State);
            if (next != target)
            {
                if (target && frames.TryGetValue(target, out var old)) foreach (var lr in old) if (lr) lr.enabled = false;
                target = next;
                if (target) { hintStart = now + .25f; Debug.Log("[HOUSTON P1] 다음 화면: " + (target.parent ? target.parent.name + "/" : "") + target.name); }   // 띠링 뒤에 깜빡
            }
            if (!target) return;
            var list = Frames(target);
            // 그 단계를 마쳐서 다음 패널이 바뀔 때까지 계속, 밝았다 어두웠다 은은하게
            float u = (now - hintStart) / BlinkPeriod;
            if (!hull) hull = GetComponent<P1HullDamage>();
            float k = u < 0f || (hull && hull.BlackedOut) ? 0f : HoustonSettings.ReduceMotion ? .7f : Mathf.Lerp(.45f, 1f, Mathf.Sin(u * Mathf.PI * 2f - Mathf.PI * .5f) * .5f + .5f);
            for (int i = 0; i < list.Count; i++)
            {
                var lr = list[i];
                if (!lr) continue;
                var c = FrameGreen; c.a = k * LayerAlpha[i % LayerAlpha.Length];
                lr.startColor = lr.endColor = c;
                lr.enabled = k > .01f;
            }
        }

        // 그 패널의 화면(실행 중에 만들어지는 World Space 캔버스)마다 바깥쪽에 얇은 테두리 + 퍼지는 빛
        List<LineRenderer> Frames(Transform panel)
        {
            if (frames.TryGetValue(panel, out var list) && list.Count > 0) return list;
            list = new List<LineRenderer>();
            var seen = new HashSet<Canvas>();
            foreach (var cv in panel.GetComponentsInChildren<Canvas>(true))
            {
                var root = cv.rootCanvas ? cv.rootCanvas : cv;
                if (root.renderMode != RenderMode.WorldSpace || !seen.Add(root)) continue;
                var corners = new Vector3[4];
                ((RectTransform)root.transform).GetWorldCorners(corners);
                Vector3 center = (corners[0] + corners[2]) * .5f;
                if ((corners[2] - corners[0]).magnitude < .05f) continue;
                float wide = (corners[3] - corners[0]).magnitude, tall = (corners[1] - corners[0]).magnitude;
                if (Mathf.Min(wide, tall) < Mathf.Max(wide, tall) * .3f) continue;   // 키패드 위 글자 띠처럼 가는 것은 화면이 아니다
                Vector3 toward = -root.transform.forward * .006f;   // 화면 앞쪽으로 살짝 띄워 겹치지 않게
                if (Mathf.Abs(wide - tall) < Mathf.Max(wide, tall) * .15f)
                {
                    // 정사각형 캔버스는 둥근 레이더 화면: 원형 틀(베이지 고리) 바깥에 원 테두리
                    Vector3 right = (corners[3] - corners[0]).normalized, up = (corners[1] - corners[0]).normalized;
                    float radius = Mathf.Max(wide, tall) * .5f + .03f;
                    Vector3 lift = -root.transform.forward * .03f;   // 고리가 화면보다 튀어나와 있어서 그 앞으로 더 띄운다
                    corners = new Vector3[48];
                    for (int i = 0; i < corners.Length; i++)
                    {
                        float a = i * Mathf.PI * 2f / corners.Length;
                        corners[i] = center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius + lift;
                    }
                }
                else
                    for (int i = 0; i < 4; i++) corners[i] = corners[i] + (corners[i] - center).normalized * .012f + toward;
                for (int layer = 0; layer < LayerWidth.Length; layer++)
                    list.Add(FrameLine(root.name + "_Neon" + layer, corners, LayerWidth[layer]));
            }
            frames[panel] = list;
            return list;
        }

        LineRenderer FrameLine(string name, Vector3[] corners, float width)
        {
            var go = new GameObject("P1_NextPanel_" + name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = frameMat; lr.useWorldSpace = true; lr.loop = true;
            lr.positionCount = corners.Length; lr.SetPositions(corners);
            lr.widthMultiplier = width; lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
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
            outsideCamera = FindAnyObjectByType<P1ExternalCamera>();
            photoPanel = cameraPanel;
            if (outsideCamera)   // 사진 찍는 화면이 붙은 패널
                foreach (var p in new[] { cameraPanel, nav, system, repair })
                    if (p && outsideCamera.transform.IsChildOf(p)) { photoPanel = p; break; }
            outsidePhoto = outsideCamera && outsideCamera.HasTakenPhoto;
            photoScreen = ScreenOf(cameraPanel, "Screen_Camera"); scanScreen = ScreenOf(cameraPanel, "Screen_ScanData");
            coordScreen = ScreenOf(nav, "Screen_Coord"); radarScreen = ScreenOf(nav, "Screen_Radar");
            errorScreen = ScreenOf(system, "Screen_Error"); powerScreen = ScreenOf(repair, "Screen_Power");
            var sh = Shader.Find("Sprites/Default");   // 항상 빌드에 들어가는 셰이더
            if (sh) frameMat = new Material(sh) { name = "P1NextPanelFrame", color = new Color(NeonBoost, NeonBoost, NeonBoost, 1f) };
            target = null;

            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
                if (t.canvas == null || t.canvas.renderMode == RenderMode.WorldSpace)   // 조종실 화면 문구만 (자막·메뉴 같은 화면 UI는 제외)
                    lines.Add(new Line { text = t, last = t.text });

            var s = mission.State;
            errorRead = s.ErrorRead; authorized = s.Authorized; powered = s.PanelPowered; wiring = s.WiringDone; wiringVerified = s.WiringVerified;
            calibrated = s.Calibrated; powerReady = s.PowerReady; knobOne = s.KnobStepOneDone; outage = s.Outage; recovery = s.Recovery;
            fusesOk = s.Fuse(0) && s.Fuse(1); scanned = s.Scanned; photo = s.HasPhoto; loggedA = s.PrecisionDone; loggedB = s.LoggedB; sync = s.SyncArmed; committed = s.Committed;
            rebooted = s.Rebooted; atEarth = s.AtEarth; stable = s.ControlStable; stage = s.Stage;
            ready = true;
            Debug.Log($"[HOUSTON P1] 완료 알림 시험판 켜짐 (화면 문구 {lines.Count}개, 패널 {(repair ? 1 : 0) + (cameraPanel ? 1 : 0) + (system ? 1 : 0) + (nav ? 1 : 0)}/4)");
        }

        static Transform Find(string name) { var g = GameObject.Find(name); return g ? g.transform : null; }
        static Transform ScreenOf(Transform panel, string name) { var t = panel ? panel.Find(name) : null; return t ? t : panel; }   // 못 찾으면 패널의 화면 전체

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
