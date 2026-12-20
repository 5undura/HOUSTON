using UnityEngine;
using UnityEngine.InputSystem;

namespace Houston.P2
{
    /// <summary>
    /// 관제 의자. 2026-12-20 사용자: "터미널 상호작용은 앞에 의자를 앉은 이후에만".
    /// E로 앉으면 벽 화면 세 개(왼쪽 터미널 · 가운데 항로 · 오른쪽 생체 신호)를 ←→로 고르고, E로 그 화면을 쓴다.
    /// 화면에서 ESC → 다시 의자, 의자에서 ESC → 일어나기. 서 있을 때 화면을 보면 이 의자로 안내한다 (P2Interactor).
    /// </summary>
    public sealed class P2Seat : P2Focusable
    {
        [Tooltip("왼쪽부터: 터미널, 항로, 생체 신호")] public P2Focusable[] screens = new P2Focusable[3];
        [Tooltip("화면마다 E 옆에 보일 한 단어")] public string[] labels = { "터미널", "항로", "생체 신호" };
        [Tooltip("앉았을 때 눈 위치 (비우면 의자 위 1.2m)")] public Transform eye;
        public int startIndex;
        [Tooltip("화면 바꿀 때 시선이 옮겨 가는 시간 (초)")] public float turnTime = 0.35f;

        public int Selected { get; private set; }
        public string SelectedLabel => labels != null && Selected < labels.Length ? labels[Selected] : "사용";
        public override string Prompt => "앉기";
        public override float FocusFov => 62f;
        public override string FocusHint => "←→ 화면 고르기|ESC 일어나기";

        P2Interactor interactor;
        Quaternion fromRot, toRot; float turnT = 1f; float sitTime; bool inScreen;

        public static P2Seat For(P2Focusable screen)
        {
            if (!screen) return null;
            foreach (var s in FindObjectsByType<P2Seat>(FindObjectsSortMode.None))
                if (s.screens != null && System.Array.IndexOf(s.screens, screen) >= 0) return s;
            return null;
        }

        Vector3 EyePos => eye ? eye.position : transform.position + Vector3.up * 1.2f;

        Quaternion LookAt(int i)
        {
            var s = i >= 0 && i < screens.Length ? screens[i] : null;
            Vector3 target = s ? (s is P2ScreenSurface ss && ss.target ? ss.target.bounds.center : s.transform.position) : EyePos + transform.forward;
            return Quaternion.LookRotation(target - EyePos, Vector3.up);
        }

        public override void GetFocusPose(out Vector3 position, out Quaternion rotation)
        {
            position = EyePos;
            float k = Mathf.Clamp01(turnT); k = k * k * (3f - 2f * k);
            rotation = Quaternion.Slerp(fromRot, toRot, k);
        }

        protected override void OnFocusChanged(bool focused)
        {
            if (!focused) return;
            if (!interactor) interactor = FindAnyObjectByType<P2Interactor>();
            sitTime = Time.unscaledTime;
            // 화면에서 돌아올 때는 보던 화면 그대로, 새로 앉을 때는 기본 화면
            if (!inScreen) Select(startIndex, true);
            inScreen = false;
        }

        void Select(int i, bool snap)
        {
            Selected = Mathf.Clamp(i, 0, screens.Length - 1);
            GetFocusPose(out _, out var now);
            fromRot = snap ? LookAt(Selected) : now; toRot = LookAt(Selected); turnT = snap ? 1f : 0f;
        }

        void Update()
        {
            if (turnT < 1f) turnT += Time.unscaledDeltaTime / Mathf.Max(0.05f, turnTime);
            if (!Focused || !interactor || interactor.Current != (P2Focusable)this || interactor.Exiting) return;
            var kb = Keyboard.current; if (kb == null || Time.unscaledTime - sitTime < 0.3f) return;
            if ((kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) && Selected > 0) { Select(Selected - 1, false); P2Sfx.Play(P2Sfx.Kind.Key, 0.5f, 0.8f); }
            else if ((kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) && Selected < screens.Length - 1) { Select(Selected + 1, false); P2Sfx.Play(P2Sfx.Kind.Key, 0.5f, 0.8f); }
            else if (kb.eKey.wasPressedThisFrame && turnT >= 1f && screens[Selected]) { inScreen = true; interactor.Enter(screens[Selected]); }
        }
    }
}
