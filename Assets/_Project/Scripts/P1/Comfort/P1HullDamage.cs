using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 공포 요소 시험판: 탐사선이 조금씩 망가져 가는 느낌. Test_Wonwoo_Horror 씬에 놓인 이 컴포넌트가 있을 때만 동작한다.
    /// 1) 충격음과 외부 카메라 화면 잡음  2) 모서리 배관 증기 (연료 경고 동안 계속 샘)
    /// 3) 주기적으로 지지직 깜빡이다 한 번 꺼지는 전등 (꺼진 동안은 모니터 화면만 보임). 연료 경고가 시작될 때도 한 번 일어난다
    /// 정전(SEQ 04)과 경고음은 팀원 코드(P1ShipAtmosphere) 그대로 두고 덧붙이지 않는다.
    /// 계기: 소행성·위험 구역 충돌(PROXIMITY ALERT), 연료 경고 시작(SEQ 07). 깜빡임은 평소 25~45초, 연료 경고 동안 10~20초마다.
    /// 퍼즐과 미션 상태는 읽기만 한다. 소리는 음성 대화를 가리지 않게 짧고 작게 낸다.
    /// "화면 흔들림 줄이기"가 켜져 있으면 깜빡임과 화면 끊김을 약하게 한다.
    /// 시험용 단축키(미션은 바꾸지 않고 연출만 미리 보기): F4 시작 때 깨어나기 연출(P1WakeUp) 다시, F5 충돌(경고 음성 → 2초 뒤 쿵·흔들림·붉은 번쩍임), F6 전등 깜빡임, F7 연료 경고 연출 15초, F8 떠다니는 흔들림 켜기/끄기, F9 배경 소리(기체·우주·숨소리) 켜기/끄기, F10 어두운 색감 켜기/끄기, F11 표류 연출, F12 기체 밖 크리쳐 소리.
    /// </summary>
    [DefaultExecutionOrder(32001)]   // 조명·경고음을 정하는 P1ShipAtmosphere·P1ShipMotion·P1OutageSiren 뒤에 덧씌운다
    public sealed class P1HullDamage : MonoBehaviour
    {
        const int Rate = 44100;
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        P1Mission mission;
        bool ready;
        AudioSource sfx, leakHiss;
        AudioClip bang, hissBurst, hissLoop;

        // 충돌 연출 (아연님 GO 길게 누르기 비행에 맞춤):
        // 가는 방향 바로 다음 칸이 소행성이면 미리 화면에 "충돌 경고" + 경고 음성 → 실제로 부딪히면 화면 가장자리가 붉게 번쩍인다.
        // 부딪힐 때의 쿵 소리와 기체 흔들림은 팀원 P1ShipMotion이 낸다 (겹치지 않게 여기서는 내지 않음)
        RawImage redFlash;
        float hitAt = -99f;
        const float WarnLead = 2f;
        const int Cell = 100;   // P1MissionState.Navigation의 구역 한 칸 크기
        static readonly FieldInfo ScenarioField = typeof(P1MissionState).GetField("scenario", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo TurnField = typeof(P1MissionState).GetField("turnRemaining", BindingFlags.NonPublic | BindingFlags.Instance);
        // 표류 (A 행성 탐사 뒤 GO): 기체가 크게 휘청이고, 모니터 화면이 지직 깜빡이고, 조명이 흔들리고, 엔진이 꺼져 가는 소리
        const float DriftSeconds = 4.5f, ScreenGlitchSeconds = 2.8f;
        AudioClip driftSound;
        float driftAt = -99f;
        P1Stage lastStage;
        CanvasGroup[] screenGroups = new CanvasGroup[0];
        float[] screenBase = new float[0], screenWritten = new float[0];   // 다른 스크립트가 정한 밝기 / 내가 마지막에 쓴 값
        bool screensGlitching;
        AudioClip warnVoice;           // "Pilot_collisionWarn.wav" by Leadershinji, Freesound 701520, CC BY 4.0 (출처 표기 필요)
        float warnAt = -99f, warnUntil = -99f, voiceAgain = -1f, previewHitAt = -1f;
        bool Warning => Time.time < warnUntil;
        int lastHazards;
        TMP_Text[] screenTexts = new TMP_Text[0];
        float textScan;
        const string Moving = "이동 중", WarningText = "충돌 경고";   // 경고 동안 화면의 "이동 중"을 "충돌 경고"로

        // 카메라 화면
        RawImage noise;
        Texture2D noiseTex;
        Color32[] noisePx;
        float staticLeft;

        // 증기
        ParticleSystem[] steam = new ParticleSystem[0];
        ParticleSystem leak;
        Vector3[] pipeTops = new Vector3[0];


        // 주기적 깜빡임: 지지직 떨림(소리와 같은 박자) → 한 번 꺼짐 → 다시 켜짐
        struct Flicker { public float[] ends, levels; public float length; public AudioClip clip; }
        Flicker[] flickers = new Flicker[0];
        Light[] roomLights = new Light[0];
        int flickIdx, flickPhase;          // 0 쉼, 1 지지직, 2 꺼짐
        float flickT, offFor, nextFlicker;
        Light[] blackedOut;                // 꺼진 동안 잠시 끈 조명들 (모니터 화면만 보이게)
        Renderer[] hiddenGlow = new Renderer[0];   // 꺼진 동안 숨긴 버튼 발광 판·전선 같은 스스로 빛나는 물체
        Renderer[] litGlow = new Renderer[0];      // 꺼진 동안 발광(Emission)만 끈 물체
        Color[] litGlow0 = new Color[0];
        MaterialPropertyBlock glowBlock;
        float reflect0;
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        bool wasAlarm;
        float previewFuelUntil, hintUntil = 20f;

        [SerializeField, Tooltip("끄면 시험용 단축키(F4~F12)와 화면 왼쪽 위 안내 글씨가 모두 사라진다 (영상·발표용 씬)")]
        bool testTools = true;
        /// <summary>시험용 단축키를 받을지. 다른 시험판(P1WakeUp, P1ShipFloat 등)도 이 값을 따른다.</summary>
        internal static bool TestToolsOn = true;
        bool PreviewFuel => Time.time < previewFuelUntil;

        static bool Calm => HoustonSettings.ReduceMotion;

        // 시작 때 깨어나기 연출은 씬이 뜨는 첫 프레임부터 화면을 가려야 하므로 다른 시험판보다 먼저 붙인다
        void Awake()
        {
            TestToolsOn = testTools;
            if (!GetComponent<P1WakeUp>()) gameObject.AddComponent<P1WakeUp>();
            if (!GetComponent<P1EarthFinish>()) gameObject.AddComponent<P1EarthFinish>();   // 지구 도착 뒤 P1 엔딩으로
        }

        void Update()
        {
            if (!ready) { TrySetup(); return; }
            var s = mission.State;
            if (s == null) return;

            // ── 계기 ──
            if (s.EmergencyAlarm && !wasAlarm) BigHit();
            WatchCollision(s);
            if (voiceAgain > 0f && Time.time >= voiceAgain) { voiceAgain = -1f; if (Warning) Play(warnVoice, .9f); }   // 0.9초짜리 음성을 경고가 이어지면 한 번 더
            if (previewHitAt > 0f && Time.time >= previewHitAt)   // F5 미리 보기: 실제 충돌 흔들림(팀원 연출)은 미션이 부딪혀야 나오므로 비슷한 흔들림을 대신 낸다
            {
                previewHitAt = -1f; Hit(); Play(bang, .8f);
                var shake = GetComponent<P1ShipFloat>(); if (shake) shake.Impact(.8f);
            }
            if (lastStage == P1Stage.SurveyA && s.Stage == P1Stage.CourseCorrection) StartDrift();
            lastStage = s.Stage;
            wasAlarm = s.EmergencyAlarm;
            lastHazards = s.Hazards;

            if (testTools) TestKeys();
            Steam(s);
            CameraScreen(s);
            ScheduleFlicker(s);
        }

        void LateUpdate()
        {
            if (!ready) return;
            // P1ShipAtmosphere가 매 프레임 원래 밝기로 되돌린 값에 곱한다
            float fk = FlickerLevel() * DriftDim();
            if (fk < 1f)
            {
                foreach (var l in roomLights) if (l) l.intensity *= fk;
                RenderSettings.ambientLight *= Mathf.Lerp(.12f, 1f, fk);
            }
            bool off = flickPhase == 2 && !Calm;
            if (off && blackedOut == null) BeginBlackout();
            else if (!off && blackedOut != null) EndBlackout();
            if (blackedOut != null)
            {
                RenderSettings.ambientLight = Color.black;   // P1ShipAtmosphere가 다음 프레임에 되돌린다
                // 다른 스크립트(버튼 발광 등)가 매 프레임 다시 켜거나 칠하므로 그 뒤에 다시 끈다
                foreach (var r in hiddenGlow) if (r && r.enabled) r.enabled = false;
                foreach (var r in litGlow)
                    if (r) { r.GetPropertyBlock(glowBlock); glowBlock.SetColor(EmissionId, Color.black); r.SetPropertyBlock(glowBlock); }
            }
            RedFlash();
            ShowWarningText();
            GlitchScreens();
        }

        // 표류 시작: 기체가 휘청이고 모니터·조명이 흔들린다 (미션은 그대로, 연출만)
        void StartDrift()
        {
            LastHit = driftAt = Time.time;   // 숨이 가빠진다
            Play(driftSound, .85f);
            var shake = GetComponent<P1ShipFloat>();
            if (shake) { shake.Impact(.45f); shake.Drift(DriftSeconds); }
            staticLeft = ScreenGlitchSeconds;
            // 조종실 모니터(월드 화면 캔버스)를 모아 둔다
            var list = new System.Collections.Generic.List<CanvasGroup>();
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.WorldSpace) continue;
                var g = c.GetComponent<CanvasGroup>();
                if (!g) g = c.gameObject.AddComponent<CanvasGroup>();
                list.Add(g);
            }
            if (screensGlitching) RestoreScreens();
            screenGroups = list.ToArray();
            screenBase = new float[screenGroups.Length]; screenWritten = new float[screenGroups.Length];
            for (int i = 0; i < screenGroups.Length; i++) screenWritten[i] = -1f;
            Debug.Log($"[HOUSTON P1] 표류 연출: 기체 휘청임 {DriftSeconds}초, 모니터 {screenGroups.Length}개 깜빡임");
        }

        // 모니터 글자가 지직 꺼졌다 켜졌다 (처음엔 잦고 갈수록 드물게). 화면마다 박자가 조금씩 다르다
        void GlitchScreens()
        {
            float t = Time.time - driftAt;
            bool on = t >= 0f && t < ScreenGlitchSeconds;
            if (!on) { if (screensGlitching) RestoreScreens(); return; }
            screensGlitching = true;
            float busy = 1f - t / ScreenGlitchSeconds;               // 1 → 0
            int step = Mathf.FloorToInt(Time.time * 16f);            // 1/16초마다 새로 정한다
            for (int i = 0; i < screenGroups.Length; i++)
            {
                var g = screenGroups[i];
                if (!g) continue;
                // 화면을 원래 밝기로 계속 칠하는 스크립트가 있으면 그 값을 따르고, 없으면 처음 값을 기억해 둔다
                if (!Mathf.Approximately(g.alpha, screenWritten[i])) screenBase[i] = g.alpha;
                uint h = (uint)(step * 73856093) ^ (uint)((i + 1) * 19349663);   // 화면·순간마다 다른 무작위 값
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                float r = (h & 0xFFFF) / 65535f;
                float a = r < .55f * busy + .1f ? (r < .3f * busy ? 0f : .25f) : 1f;
                g.alpha = screenWritten[i] = screenBase[i] * (Calm ? Mathf.Lerp(1f, a, .5f) : a);
            }
        }

        void RestoreScreens()
        {
            for (int i = 0; i < screenGroups.Length; i++)
                if (screenGroups[i] && Mathf.Approximately(screenGroups[i].alpha, screenWritten[i])) screenGroups[i].alpha = screenBase[i];
            screensGlitching = false;
        }

        // 표류 동안 조명이 전압이 떨어진 듯 출렁인다 (완전히 꺼지지는 않음)
        float DriftDim()
        {
            float t = Time.time - driftAt;
            if (t < 0f || t > DriftSeconds || Calm) return 1f;
            float fade = 1f - t / DriftSeconds;
            float wob = .5f + .5f * Mathf.PerlinNoise(Time.time * 9f, 3.3f);
            return Mathf.Lerp(1f, .3f + .5f * wob, fade);
        }


        void RedFlash()
        {
            if (!redFlash) return;
            float t = Time.time - hitAt;
            float a = t >= 0f && t < .8f ? (1f - t / .8f) * (1f - t / .8f) * (Calm ? .3f : .55f) : 0f;
            redFlash.enabled = a > .002f;
            if (redFlash.enabled) redFlash.color = new Color(1f, .08f, .04f, a);
        }

        // 경고 동안 화면의 "이동 중"을 "충돌 경고"로 보이게 한다 (미션 문구 원문과 한국어 번역 스크립트는 그대로 두고, 이 씬에서 보이는 글자만).
        // 다른 스크립트가 매 프레임 문구를 다시 쓰므로 경고가 끝나면 저절로 원래 글자로 돌아온다
        void ShowWarningText()
        {
            if (!Warning) return;
            textScan -= Time.unscaledDeltaTime;
            if (textScan <= 0f) { textScan = 1f; screenTexts = FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude); }
            foreach (var t in screenTexts)
            {
                if (!t) continue;
                string cur = t.text;
                if (cur != null && cur.Contains(Moving)) t.text = cur.Replace(Moving, WarningText);
            }
        }

        // ───────────────────────── 계기별 연출 ─────────────────────────

        internal float LastHit { get; private set; } = -99f;   // 숨소리가 가빠지는 데 쓴다 (P1ShipSounds)
        internal void Startle() => LastHit = Time.time;           // 깨어날 때 숨이 가빠진다 (P1WakeUp)

        void BigHit()
        {
            LastHit = Time.time;
            Play(bang, .55f);
            Play(hissBurst, .3f);
            foreach (var p in steam) if (p) p.Emit(60);
            staticLeft = 1.2f;
            if (flickPhase == 0) nextFlicker = Time.time + .4f;   // 쿵 직후 전등이 지지직 깜빡이다 꺼진다
        }

        // GO를 누르고 가는 방향 바로 다음 칸이 소행성이면(닿기 2초 안) 경고, 실제로 부딪혀 위험 진입 횟수가 늘면 붉은 번쩍임
        void WatchCollision(P1MissionState s)
        {
            if (s.Hazards > lastHazards) Hit();
            float eta = TimeToObstacle(s);
            if (eta >= 0f && eta <= WarnLead) StartWarning();
        }

        // 지금 방향 그대로 가면 몇 초 뒤 소행성 칸에 닿는지 (닿을 일이 없으면 -1). 미션 규칙(P1MissionState.Navigation)은 읽기만 한다
        float TimeToObstacle(P1MissionState s)
        {
            if (!s.AYeon || !s.GoHeld || !s.CanSteer || s.Outage || s.Stage == P1Stage.AutoReturn) return -1f;
            var scenario = ScenarioField?.GetValue(s) as P1Scenario;
            float speed = scenario != null && scenario.navigationSpeed > 0f ? scenario.navigationSpeed : 150f;
            float turn = TurnField != null ? (float)TurnField.GetValue(s) : 0f;
            int sx = s.Heading == P1Direction.East ? 1 : s.Heading == P1Direction.West ? -1 : 0;
            int sy = s.Heading == P1Direction.North ? 1 : s.Heading == P1Direction.South ? -1 : 0;
            int cx = s.X / Cell + 1, cy = s.Y / Cell + 1;
            int offset = (sx != 0 ? s.X : s.Y) % Cell;
            float dist = sx + sy > 0 ? Cell - offset : offset + 1;   // 다음 칸 경계까지
            // 바로 다음 칸이 소행성일 때만 (사용자 요청: 그보다 먼 소행성 쪽으로 한 칸씩 갈 때는 울리지 않는다)
            int nx = cx + sx, ny = cy + sy;
            return P1MissionState.IsObstacle(nx, ny) ? turn + dist / speed : -1f;
        }

        // 충돌 경고: 화면 "충돌 경고" + 경고 음성. 경고 중에는 계속 이어지고, 같은 경고 음성은 3초 안에 다시 처음부터 울리지 않는다
        void StartWarning()
        {
            warnUntil = Mathf.Max(warnUntil, Time.time + .3f);
            if (Time.time - warnAt < 3f) return;
            LastHit = warnAt = Time.time;   // 숨이 경고 때부터 가빠진다
            Play(warnVoice, .9f);
            voiceAgain = warnVoice ? warnAt + warnVoice.length + .1f : -1f;
        }

        // 부딪힌 순간: 화면 가장자리가 붉게 번쩍인다 (쿵 소리·흔들림은 팀원 P1ShipMotion)
        void Hit()
        {
            LastHit = hitAt = Time.time;
            warnUntil = -99f; voiceAgain = -1f;
        }

        void Steam(P1MissionState s)
        {
            if (!leak) return;
            var em = leak.emission;
            bool on = (s.EmergencyAlarm || PreviewFuel) && s.Ending == P1Ending.None;
            em.rateOverTime = on ? 30f : 0f;
            if (leakHiss)
            {
                leakHiss.volume = Mathf.MoveTowards(leakHiss.volume, on ? .14f : 0f, Time.deltaTime * .3f);
                if (leakHiss.volume > .001f && !leakHiss.isPlaying) leakHiss.Play();
                else if (leakHiss.volume <= .001f && leakHiss.isPlaying) leakHiss.Stop();
            }
        }

        void CameraScreen(P1MissionState s)
        {
            if (!noise) return;
            staticLeft -= Time.deltaTime;
            float a = staticLeft > 0 ? (Calm ? .25f : .55f) : 0f;
            noise.color = new Color(1, 1, 1, a);
            noise.enabled = a > 0f;
            if (a > 0f && Time.frameCount % 3 == 0)
            {
                for (int i = 0; i < noisePx.Length; i++) { byte v = (byte)Random.Range(30, 230); noisePx[i] = new Color32(v, v, v, (byte)Random.Range(120, 255)); }
                // 가로로 밀린 줄 몇 개
                int w = noiseTex.width;
                for (int k = 0; k < 3; k++)
                {
                    int y = Random.Range(0, noiseTex.height);
                    for (int x = 0; x < w; x++) noisePx[y * w + x] = new Color32(210, 230, 215, 255);
                }
                noiseTex.SetPixels32(noisePx); noiseTex.Apply(false);
            }
        }

        void TestKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f5Key.wasPressedThisFrame)
            {
                warnAt = -99f; StartWarning(); warnUntil = previewHitAt = Time.time + WarnLead;
                Note("F5: 충돌 연출 미리 보기 (경고 → 2초 뒤 쿵·붉은 번쩍임, 흔들림은 실제 충돌 때 팀원 연출)");
            }
            if (kb.f6Key.wasPressedThisFrame) { StartFlicker(); Note("F6: 전등 깜빡임"); }
            if (kb.f11Key.wasPressedThisFrame) { StartDrift(); Note("F11: 표류 연출 (기체 휘청임·모니터 깜빡임)"); }
            if (kb.f8Key.wasPressedThisFrame || kb.f9Key.wasPressedThisFrame || kb.f10Key.wasPressedThisFrame || kb.f11Key.wasPressedThisFrame || kb.f12Key.wasPressedThisFrame) hintUntil = Time.time + 4f;   // 켜고 끄기는 P1ShipFloat·P1ShipSounds·P1DarkMood가 한다
            if (kb.f7Key.wasPressedThisFrame)
            {
                BigHit(); previewFuelUntil = Time.time + 15f;
                Note("F7: 연료 경고 연출 15초 (증기 누출·전등 깜빡임, 경고음은 실제 상황에서만)");
            }
        }

        void Note(string msg)
        {
            Debug.Log("[HOUSTON P1] " + msg);
            hintUntil = Time.time + 4f;
        }

        void OnGUI()
        {
            if (!testTools || !ready || Time.time > hintUntil) return;
            var wake = GetComponent<P1WakeUp>();
            if (wake && wake.Active) { hintUntil = Mathf.Max(hintUntil, Time.time + 12f); return; }   // 깨어나는 동안은 가리고, 끝난 뒤 보여 준다
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, UnityEngine.Screen.height / 50) };
            st.normal.textColor = new Color(.85f, .95f, .88f, .85f);
            GUI.Label(new Rect(12, 8, UnityEngine.Screen.width, 40), "공포 요소 시험  F4 깨어나기 · F5 충돌 · F6 전등 깜빡임 · F7 연료 경고 · F8 흔들림 · F9 배경 소리 · F10 색감 켜기/끄기 · F11 표류 · F12 크리쳐 소리", st);
        }

        // ───────────────────────── 주기적 깜빡임 ─────────────────────────

        void ScheduleFlicker(P1MissionState s)
        {
            if (flickers.Length == 0 || flickPhase != 0) return;
            bool quiet = s.Outage || s.Ending != P1Ending.None;   // 정전 중·엔딩에는 쉼
            if (quiet) { nextFlicker = Mathf.Max(nextFlicker, Time.time + 4f); return; }
            if (Time.time >= nextFlicker) StartFlicker();
        }

        void StartFlicker()
        {
            if (flickers.Length == 0) return;
            flickIdx = Random.Range(0, flickers.Length);
            flickPhase = 1; flickT = 0f;
            offFor = Random.Range(.5f, 1f);
            Play(flickers[flickIdx].clip, .32f);
        }

        float FlickerLevel()
        {
            if (flickPhase == 0) return 1f;
            flickT += Time.deltaTime;
            var f = flickers[flickIdx];
            if (flickPhase == 1)
            {
                if (flickT >= f.length) { flickPhase = 2; flickT = 0f; return Calm ? .5f : .03f; }
                for (int i = 0; i < f.ends.Length; i++)
                    if (flickT < f.ends[i]) return Calm ? Mathf.Lerp(.7f, 1f, f.levels[i]) : f.levels[i];
                return 1f;
            }
            if (flickT < offFor) return Calm ? .5f : .03f;   // 한 번 꺼짐
            flickPhase = 0;
            bool alarm = mission && mission.State != null && mission.State.EmergencyAlarm;
            nextFlicker = Time.time + (alarm ? Random.Range(10f, 20f) : Random.Range(25f, 45f));
            return 1f;
        }

        // 완전히 꺼진 순간: 씬의 모든 조명·주변광·반사를 끈다. 스스로 빛나는 모니터 화면만 남는다
        void BeginBlackout()
        {
            var list = new System.Collections.Generic.List<Light>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
                if (l.enabled) { l.enabled = false; list.Add(l); }
            blackedOut = list.ToArray();
            reflect0 = RenderSettings.reflectionIntensity;
            RenderSettings.reflectionIntensity = 0f;

            // 조명이 없어도 보이는 것: 버튼 발광 판(Sprites)·전선·표시등(Unlit)은 잠깐 숨기고, 경고등처럼 발광하는 물체는 발광만 끈다
            // 모니터 글씨는 UI라 그대로 남고, 화면 바탕 메시(Screen·Display·Monitor)도 남긴다
            glowBlock ??= new MaterialPropertyBlock();
            var hide = new System.Collections.Generic.List<Renderer>();
            var lit = new System.Collections.Generic.List<Renderer>();
            var lit0 = new System.Collections.Generic.List<Color>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!r.enabled || r is ParticleSystemRenderer || IsScreen(r)) continue;
                bool unlit = false, glows = false;
                foreach (var m in r.sharedMaterials)
                {
                    if (!m || !m.shader) continue;
                    string sh = m.shader.name;
                    if (sh.Contains("Unlit") || sh.StartsWith("Sprites") || sh.Contains("UI/")) unlit = true;
                    else if (m.HasProperty(EmissionId) && (m.IsKeywordEnabled("_EMISSION") || m.GetColor(EmissionId).maxColorComponent > .01f)) glows = true;
                }
                if (!unlit && !glows && r.HasPropertyBlock())
                {
                    r.GetPropertyBlock(glowBlock);
                    if (glowBlock.HasColor(EmissionId) && glowBlock.GetColor(EmissionId).maxColorComponent > .01f) glows = true;
                }
                if (unlit) { r.enabled = false; hide.Add(r); }
                else if (glows)
                {
                    r.GetPropertyBlock(glowBlock);
                    lit.Add(r);
                    lit0.Add(glowBlock.HasColor(EmissionId) ? glowBlock.GetColor(EmissionId) : r.sharedMaterial.HasProperty(EmissionId) ? r.sharedMaterial.GetColor(EmissionId) : Color.black);
                }
            }
            // 버튼 몸체는 조명을 꺼도 밝게 남는다. 뒤는 깜깜한 패널이라 잠깐 숨기면 꺼진 것처럼 보인다 (클릭 판정은 그대로)
            foreach (var btn in FindObjectsByType<P1WorldButton>(FindObjectsInactive.Exclude))
                foreach (var r in btn.GetComponentsInChildren<Renderer>())
                    if (r.enabled && !IsScreen(r)) { r.enabled = false; hide.Add(r); }
            hiddenGlow = hide.ToArray(); litGlow = lit.ToArray(); litGlow0 = lit0.ToArray();
            if (!loggedGlow)
            {
                loggedGlow = true;
                Debug.Log($"[HOUSTON P1] 전등 꺼짐: 조명 {blackedOut.Length}개, 숨긴 발광 물체 {hiddenGlow.Length}개, 발광 끈 물체 {litGlow.Length}개");
            }
        }

        bool loggedGlow;
        internal bool BlackedOut => blackedOut != null;   // 전등이 완전히 꺼진 동안 (완료 알림 테두리도 끈다)

        static bool IsScreen(Renderer r)
        {
            for (var t = r.transform; t; t = t.parent)
            {
                string n = t.name;
                if (n.Contains("Screen") || n.Contains("Display") || n.Contains("Monitor")) return true;
            }
            foreach (var m in r.sharedMaterials) if (m && m.name.Contains("Screen")) return true;
            return false;
        }

        void EndBlackout()
        {
            if (blackedOut == null) return;
            foreach (var l in blackedOut) if (l) l.enabled = true;
            blackedOut = null;
            foreach (var r in hiddenGlow) if (r) r.enabled = true;
            for (int i = 0; i < litGlow.Length; i++)
                if (litGlow[i]) { litGlow[i].GetPropertyBlock(glowBlock); glowBlock.SetColor(EmissionId, litGlow0[i]); litGlow[i].SetPropertyBlock(glowBlock); }
            hiddenGlow = new Renderer[0]; litGlow = new Renderer[0];
            RenderSettings.reflectionIntensity = reflect0;
        }

        void OnDisable() { EndBlackout(); if (screensGlitching) RestoreScreens(); }

        // 깜빡임 박자를 먼저 정하고, 같은 박자로 지지직 소리를 만든다 (어두운 순간에 지직이 크게)
        static Flicker MakeFlicker(int seed)
        {
            var rng = new System.Random(seed);
            float length = .6f + (float)rng.NextDouble() * .35f;
            var ends = new System.Collections.Generic.List<float>();
            var levels = new System.Collections.Generic.List<float>();
            float t = 0f; bool dim = false;
            while (t < length)
            {
                t = Mathf.Min(length, t + .025f + (float)rng.NextDouble() * .06f);
                ends.Add(t);
                levels.Add(dim ? .15f + (float)rng.NextDouble() * .35f : .8f + (float)rng.NextDouble() * .2f);
                dim = !dim;
            }
            int n = (int)(Rate * length);
            var d = new float[n];
            float lp = 0f;
            int seg = 0;
            for (int i = 0; i < n; i++)
            {
                float tt = (float)i / Rate;
                while (seg < ends.Count - 1 && tt >= ends[seg]) seg++;
                bool dark = levels[seg] < .6f;
                // 형광등 같은 120Hz 웅웅 + 어두운 순간의 지직거림
                float hum = Mathf.Sin(2 * Mathf.PI * 120f * tt) * .35f + Mathf.Sin(2 * Mathf.PI * 240f * tt) * .2f + Mathf.Sin(2 * Mathf.PI * 360f * tt) * .1f;
                float w = (float)rng.NextDouble() * 2 - 1;
                lp += (w - lp) * .5f;
                float crackle = (rng.NextDouble() < (dark ? .02 : .002) ? 1f : 0f) * w * 2.5f + lp * (dark ? .8f : .12f);
                float env = Mathf.Min(1f, tt * 40f) * Mathf.Min(1f, (length - tt) * 60f);
                d[i] = (hum * (dark ? .5f : 1f) + crackle) * env;
            }
            return new Flicker { ends = ends.ToArray(), levels = levels.ToArray(), length = length, clip = Clip("LampBuzz" + seed, d) };
        }

        void Play(AudioClip clip, float vol, float pitch = 1f)
        {
            if (!sfx || !clip) return;
            sfx.pitch = pitch;
            sfx.PlayOneShot(clip, vol);
        }

        // ───────────────────────── 준비 ─────────────────────────

        void TrySetup()
        {
            if (!mission) mission = FindAnyObjectByType<P1Mission>();
            if (!mission || mission.State == null) return;
            var atmos = mission.GetComponent<P1ShipAtmosphere>();
            if (!atmos) return;   // P1Polish가 붙인 뒤에 시작
            if (!GetComponent<P1StepFeedback>()) gameObject.AddComponent<P1StepFeedback>();   // 완료 알림 시험판도 이 씬에서만
            if (!GetComponent<P1ShipFloat>()) gameObject.AddComponent<P1ShipFloat>();         // 평소 떠다니는 흔들림도 이 씬에서만
            if (!GetComponent<P1ShipSounds>()) gameObject.AddComponent<P1ShipSounds>();       // 기체 소리·우주 소리·숨소리도 이 씬에서만
            if (!GetComponent<P1DarkMood>()) gameObject.AddComponent<P1DarkMood>();           // 더 어둡고 차분한 색감도 이 씬에서만
            if (!GetComponent<P1ControlGlow>()) gameObject.AddComponent<P1ControlGlow>();     // 지금 만질 수리 패널 부품 빛내기도 이 씬에서만
            if (!GetComponent<P1CreatureSounds>()) gameObject.AddComponent<P1CreatureSounds>(); // SEQ03부터 기체 밖 크리쳐 소리도 이 씬에서만

            bang = MakeBang();
            flickers = new[] { MakeFlicker(31), MakeFlicker(37), MakeFlicker(41) };
            roomLights = typeof(P1ShipAtmosphere).GetField("lights", Private)?.GetValue(atmos) as Light[] ?? new Light[0];
            nextFlicker = Time.time + Random.Range(15f, 25f);
            hissBurst = MakeHiss(1.4f, true); hissLoop = MakeHiss(2f, false);
            driftSound = MakeDrift();
            warnVoice = Resources.Load<AudioClip>("Audio/SFX_P1_CollisionWarn");
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false; sfx.spatialBlend = 0f;


            SetupScreen();
            SetupSteam();
            SetupHitFx();

            var s = mission.State;
            wasAlarm = s.EmergencyAlarm; lastHazards = s.Hazards; lastStage = s.Stage;
            ready = true;
            Debug.Log($"[HOUSTON P1] 공포 요소 시험판 켜짐 (카메라 화면 {(noise ? "O" : "X")}, 증기 {steam.Length}곳, 조명 {roomLights.Length}개)");
        }

        void SetupScreen()
        {
            var cam = FindAnyObjectByType<P1ExternalCamera>();
            var photo = cam ? typeof(P1ExternalCamera).GetField("photoDisplay", Private)?.GetValue(cam) as RawImage : null;
            if (!photo) return;
            noiseTex = new Texture2D(96, 60, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            noisePx = new Color32[96 * 60];
            noise = Overlay(photo.transform, "HullStatic", noiseTex);
            noise.enabled = false;
        }


        void SetupHitFx()
        {
            // 화면 가장자리가 붉게: 가운데는 비고 바깥으로 갈수록 진한 둥근 테
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + .5f) / N * 2 - 1, dy = (y + .5f) / N * 2 - 1;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.2f;
                    float a = .1f + .9f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, 1f, r));
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply(false);
            var cv = new GameObject("HullHitFlash", typeof(Canvas)).GetComponent<Canvas>();
            cv.transform.SetParent(transform, false);
            cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 400;
            redFlash = Overlay(cv.transform, "RedEdge", tex);
            redFlash.enabled = false;
        }

        static RawImage Overlay(Transform parent, string name, Texture tex)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<RawImage>();
            img.texture = tex; img.raycastTarget = false;
            return img;
        }

        void SetupSteam()
        {
            var mat = SoftMaterial();
            if (!mat) return;
            var cabin = GameObject.Find("P1_Cabin_01");
            Vector3 origin = cabin ? cabin.transform.position : Vector3.zero;
            // build_p1_cabin.py: 팔각형 방의 네 모서리마다 세로 배관 2개 (S=1.6, C=0.6). 모서리마다 한쪽 배관의 이음매에서 샌다
            const float S = 1.6f, C = .6f, R2 = .70710678f;
            pipeTops = new Vector3[4];
            steam = new ParticleSystem[4];
            int i = 0;
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                {
                    float cx = sx * (S - C / 2), cz = sz * (S - C / 2);
                    float nx = -sx * R2, nz = -sz * R2;
                    float o = (i % 2 == 0 ? -1 : 1) * .16f;
                    var pos = origin + new Vector3(cx + nx * .11f + (-nz) * o, 1.85f - (i % 3) * .3f, cz + nz * .11f + nx * o);
                    pipeTops[i] = pos;
                    steam[i] = MakeSteam("HullSteam_" + i, pos, new Vector3(-nz * (i % 2 == 0 ? -1 : 1), .45f, nx * (i % 2 == 0 ? -1 : 1)), mat, false);   // 벽을 따라 옆·위로
                    i++;
                }
            leak = MakeSteam("HullLeak", pipeTops[1], new Vector3(-R2, .6f, -R2), mat, true);
            var lh = new GameObject("HullLeakHiss");
            lh.transform.position = pipeTops[1];
            lh.transform.SetParent(transform, true);
            leakHiss = lh.AddComponent<AudioSource>();
            leakHiss.clip = hissLoop; leakHiss.loop = true; leakHiss.playOnAwake = false; leakHiss.volume = 0f;
            leakHiss.spatialBlend = .8f; leakHiss.minDistance = .8f; leakHiss.maxDistance = 7f;
        }

        ParticleSystem MakeSteam(string name, Vector3 pos, Vector3 dir, Material mat, bool continuous)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir.normalized);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 5f; main.loop = true; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(continuous ? .25f : .45f, continuous ? .55f : 1f);
            main.startSize = new ParticleSystem.MinMaxCurve(.22f, .42f);
            main.startColor = new Color(.5f, .4f, .38f, continuous ? .3f : .4f);   // 붉은 조명 속이라 너무 밝지 않게
            main.gravityModifier = -.03f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 260; main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 14f; sh.radius = .02f;
            var nz = ps.noise; nz.enabled = true; nz.strength = .35f; nz.frequency = .7f; nz.scrollSpeed = .3f;   // 흩어지며 피어오르게
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 3.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                      new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static Material SoftMaterial()
        {
            const int N = 32;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + .5f) / N * 2 - 1, dy = (y + .5f) / N * 2 - 1;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    float lump = .65f + .35f * Mathf.PerlinNoise(x * .22f + 3.1f, y * .22f + 7.7f);   // 뭉게뭉게한 결
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * a * lump * 255));
                }
            tex.SetPixels32(px); tex.Apply(false);

            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            Material m;
            if (sh)
            {
                m = new Material(sh);
                m.SetTexture("_BaseMap", tex);
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                sh = Shader.Find("Sprites/Default");
                if (!sh) return null;
                m = new Material(sh) { mainTexture = tex };
            }
            return m;
        }

        // ───────────────────────── 코드로 만든 소리 ─────────────────────────

        static AudioClip Clip(string name, float[] d)
        {
            float peak = 0f;
            foreach (var v in d) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0f) for (int i = 0; i < d.Length; i++) d[i] *= .9f / peak;
            var c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        // 선체가 무언가에 맞는 둔탁한 쿵 + 금속 울림
        internal static AudioClip MakeBang()
        {
            int n = (int)(Rate * 1.3f);
            var d = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                lp += (((float)rng.NextDouble() * 2 - 1) - lp) * .06f;
                float thud = Mathf.Sin(2 * Mathf.PI * 46f * t * (1f - t * .25f)) * Mathf.Exp(-t * 5f);
                float crunch = lp * 3f * Mathf.Exp(-t * 14f);
                float ring = (Mathf.Sin(2 * Mathf.PI * 213f * t) * .5f + Mathf.Sin(2 * Mathf.PI * 341f * t) * .3f + Mathf.Sin(2 * Mathf.PI * 587f * t) * .15f) * Mathf.Exp(-t * 3.2f) * .35f;
                d[i] = thud + crunch + ring * Mathf.Min(1f, t * 60f);
            }
            return Clip("HullBang", d);
        }


        // 표류: 덜컥 + 엔진이 털털거리며 꺼져 가는 낮은 웅~ + 기체가 우르릉 (높은 금속 소리 없이)
        static AudioClip MakeDrift()
        {
            int n = (int)(Rate * 4f);
            var d = new float[n];
            var rng = new System.Random(5);
            float lp = 0f, rum = 0f, ph = 0f, eng = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float w = (float)rng.NextDouble() * 2 - 1;
                lp += (w - lp) * .07f; rum += (w - rum) * .005f;
                // 엔진: 120Hz에서 38Hz로 내려가며, 처음 1.6초는 털털털 끊긴다
                float f = 38f + 82f * Mathf.Exp(-t * 1.1f);
                ph += 2 * Mathf.PI * f / Rate;
                float saw = Mathf.Repeat(ph / (2 * Mathf.PI), 1f) * 2f - 1f;
                eng += (saw - eng) * .05f;                                     // 날카롭지 않게 걸러 낸다
                float sputter = t < 1.6f ? (Mathf.Sin(t * 2 * Mathf.PI * (11f - t * 4f)) > -.2f ? 1f : .15f) : 1f;
                float engine = (eng * 1.4f + Mathf.Sin(ph) * .6f) * sputter * Mathf.Exp(-t * .55f) * Mathf.Min(1f, t * 8f);
                float jolt = lp * 2.5f * Mathf.Exp(-t * 18f) + Mathf.Sin(2 * Mathf.PI * 55f * t) * Mathf.Exp(-t * 5f) * .7f;
                float rumble = rum * 12f * Mathf.Exp(-t * .8f) * Mathf.Min(1f, t * 4f);
                d[i] = (float)System.Math.Tanh((engine * .8f + jolt + rumble) * 1.4f);
            }
            return Clip("HullDrift", d);
        }

        // 증기가 새는 쉬익 (burst는 끝으로 갈수록 작아짐, loop는 그대로 반복)
        static AudioClip MakeHiss(float seconds, bool burst)
        {
            int n = (int)(Rate * seconds);
            var d = new float[n];
            var rng = new System.Random(burst ? 21 : 23);
            float prev = 0f, lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float w = (float)rng.NextDouble() * 2 - 1;
                float hp = w - prev; prev = w;
                lp += (hp - lp) * .55f;
                float env = burst ? Mathf.Min(1f, t * 25f) * Mathf.Exp(-t * 2.2f) : 1f + .25f * Mathf.Sin(2 * Mathf.PI * 3f * t / seconds * 2f);
                d[i] = lp * env;
            }
            return Clip(burst ? "SteamBurst" : "SteamLoop", d);
        }
    }
}
