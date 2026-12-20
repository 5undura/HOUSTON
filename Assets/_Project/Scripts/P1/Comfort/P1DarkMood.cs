using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Houston.P1
{
    /// <summary>
    /// "공간 색감이 쨍하다"는 의견: 조종실 전체를 조금 어둡고 차분하게 (노출 -0.5, 채도 더 낮게, 대비 조금 높게 = 그림자가 깊어짐).
    /// 볼륨 프로필 파일은 건드리지 않고, 실행 중에만 우선순위가 가장 높은 볼륨을 하나 얹는다.
    /// 메뉴의 "화면 밝기"(P1PauseOptions의 P1_Brightness 볼륨)는 그대로 살린다: 그 값에 어둡게 할 만큼만 더한다.
    /// Test_Wonwoo_Horror 씬에 놓인 P1HullDamage가 실행 중에 붙인다. F10으로 원래 색과 번갈아 본다.
    /// </summary>
    [DefaultExecutionOrder(32005)]
    public sealed class P1DarkMood : MonoBehaviour
    {
        public float exposure = -.5f;    // EV (약 30% 어둡게)
        public float saturation = -35f;  // 원래 -12
        public float contrast = 14f;     // 원래 8

        Volume mine;
        ColorAdjustments mineColor;
        ColorAdjustments brightness;     // 메뉴 밝기 볼륨 (없으면 씬 볼륨)
        float baseSat, baseCon;
        bool on = true, ready;
        float waited;

        void Update()
        {
            if (!ready) { Setup(); return; }
            var kb = Keyboard.current;
            if (P1HullDamage.TestToolsOn && kb != null && kb.f10Key.wasPressedThisFrame)
            {
                on = !on;
                Debug.Log("[HOUSTON P1] F10: 어두운 색감 " + (on ? "켜짐" : "꺼짐 (원래 색)"));
            }
            mine.weight = on ? 1f : 0f;
            // 메뉴에서 밝기를 바꾸면 그 값을 따라간다
            if (brightness) mineColor.postExposure.Override(brightness.postExposure.value + exposure);
        }

        void Setup()
        {
            waited += Time.unscaledDeltaTime;
            // 메뉴 밝기 볼륨은 P1PauseOptions.Start에서 만들어진다: 잠깐 기다렸다가 찾는다
            var b = GameObject.Find("P1_Brightness");
            Volume top = null;
            float highest = float.NegativeInfinity;
            foreach (var v in FindObjectsByType<Volume>())
            {
                if (!v.sharedProfile || v.sharedProfile.name == "P1_DarkMood") continue;
                if (v.priority > highest) highest = v.priority;
                if (v.sharedProfile.TryGet<ColorAdjustments>(out var c) && c.postExposure.overrideState && (!top || v.priority > top.priority)) top = v;
            }
            if (!b && waited < 2f) return;
            if (!top) { if (waited > 5f) enabled = false; return; }

            top.sharedProfile.TryGet(out brightness);
            // 채도·대비의 원래 값은 씬의 볼륨 프로필에서 (메뉴 밝기 볼륨은 노출만 바꾼다)
            baseSat = -12f; baseCon = 8f;
            foreach (var v in FindObjectsByType<Volume>())
                if (v.sharedProfile && v.sharedProfile.TryGet<ColorAdjustments>(out var c) && c.saturation.overrideState)
                { baseSat = c.saturation.value; baseCon = c.contrast.overrideState ? c.contrast.value : baseCon; }

            var go = new GameObject("P1_DarkMood") { layer = top.gameObject.layer };
            go.transform.SetParent(transform, false);
            mine = go.AddComponent<Volume>();
            mine.isGlobal = true;
            mine.priority = highest + 5f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();   // 메모리에만 있는 프로필 (파일 아님)
            profile.name = "P1_DarkMood";
            mineColor = profile.Add<ColorAdjustments>();
            mineColor.postExposure.Override(brightness.postExposure.value + exposure);
            mineColor.saturation.Override(saturation);
            mineColor.contrast.Override(contrast);
            mine.sharedProfile = profile;
            ready = true;
            Debug.Log($"[HOUSTON P1] 어두운 색감 켜짐: 노출 {exposure:+0.0;-0.0}, 채도 {baseSat:0}→{saturation:0}, 대비 {baseCon:0}→{contrast:0} (F10으로 원래 색과 비교)");
        }
    }
}
