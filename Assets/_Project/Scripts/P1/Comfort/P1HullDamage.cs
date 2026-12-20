using System.Reflection;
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
    /// 시험용 단축키(미션은 바꾸지 않고 연출만 미리 보기): F5 충돌, F6 전등 깜빡임, F7 연료 경고 연출 15초, F8 떠다니는 흔들림 켜기/끄기, F9 배경 소리(기체·우주·숨소리) 켜기/끄기, F10 어두운 색감 켜기/끄기.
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
        bool PreviewFuel => Time.time < previewFuelUntil;
        string lastMsg = "";
        float lastJolt;

        static bool Calm => HoustonSettings.ReduceMotion;

        void Update()
        {
            if (!ready) { TrySetup(); return; }
            var s = mission.State;
            if (s == null) return;

            // ── 계기 ──
            bool impact = s.Message != null && s.Message.Contains("PROXIMITY") && (s.Message != lastMsg || s.Jolt > lastJolt + .004f);
            if (s.EmergencyAlarm && !wasAlarm) BigHit();
            else if (impact) SmallHit();
            wasAlarm = s.EmergencyAlarm;
            lastMsg = s.Message ?? ""; lastJolt = s.Jolt;

            TestKeys();
            Steam(s);
            CameraScreen(s);
            ScheduleFlicker(s);
        }

        void LateUpdate()
        {
            if (!ready) return;
            // P1ShipAtmosphere가 매 프레임 원래 밝기로 되돌린 값에 곱한다
            float fk = FlickerLevel();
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
        }

        // ───────────────────────── 계기별 연출 ─────────────────────────

        internal float LastHit { get; private set; } = -99f;   // 숨소리가 가빠지는 데 쓴다 (P1ShipSounds)

        void BigHit()
        {
            LastHit = Time.time;
            Play(bang, .55f);
            Play(hissBurst, .3f);
            foreach (var p in steam) if (p) p.Emit(60);
            staticLeft = 1.2f;
            if (flickPhase == 0) nextFlicker = Time.time + .4f;   // 쿵 직후 전등이 지지직 깜빡이다 꺼진다
        }

        void SmallHit()
        {
            LastHit = Time.time;
            Play(bang, .35f, Random.Range(.9f, 1.15f));
            if (steam.Length > 0) { var p = steam[Random.Range(0, steam.Length)]; if (p) p.Emit(45); Play(hissBurst, .2f); }
            staticLeft = .6f;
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
            if (kb.f5Key.wasPressedThisFrame) { SmallHit(); Note("F5: 충돌 연출"); }
            if (kb.f6Key.wasPressedThisFrame) { StartFlicker(); Note("F6: 전등 깜빡임"); }
            if (kb.f8Key.wasPressedThisFrame || kb.f9Key.wasPressedThisFrame || kb.f10Key.wasPressedThisFrame) hintUntil = Time.time + 4f;   // 켜고 끄기는 P1ShipFloat·P1ShipSounds·P1DarkMood가 한다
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
            if (!ready || Time.time > hintUntil) return;
            var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(12, UnityEngine.Screen.height / 50) };
            st.normal.textColor = new Color(.85f, .95f, .88f, .85f);
            GUI.Label(new Rect(12, 8, UnityEngine.Screen.width, 40), "공포 요소 시험  F5 충돌 · F6 전등 깜빡임 · F7 연료 경고 · F8 흔들림 · F9 배경 소리 · F10 색감 켜기/끄기", st);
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

        void OnDisable() => EndBlackout();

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

            bang = MakeBang();
            flickers = new[] { MakeFlicker(31), MakeFlicker(37), MakeFlicker(41) };
            roomLights = typeof(P1ShipAtmosphere).GetField("lights", Private)?.GetValue(atmos) as Light[] ?? new Light[0];
            nextFlicker = Time.time + Random.Range(15f, 25f);
            hissBurst = MakeHiss(1.4f, true); hissLoop = MakeHiss(2f, false);
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false; sfx.spatialBlend = 0f;


            SetupScreen();
            SetupSteam();

            var s = mission.State;
            wasAlarm = s.EmergencyAlarm; lastMsg = s.Message ?? "";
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
        static AudioClip MakeBang()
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
