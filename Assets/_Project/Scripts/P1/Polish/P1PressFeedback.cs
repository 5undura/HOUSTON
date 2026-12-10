using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace Houston.P1
{
    /// <summary>모든 P1WorldButton의 onPressed에 실행 중에만 눌림·소리를 덧붙인다.</summary>
    public sealed class P1PressFeedback : MonoBehaviour
    {
        static readonly FieldInfo EventField = typeof(P1WorldButton).GetField("onPressed", BindingFlags.NonPublic | BindingFlags.Instance);
        bool hooked;

        public void HookAll()
        {
            if (hooked || EventField == null) return;
            hooked = true;
            foreach (var b in FindObjectsByType<P1WorldButton>(FindObjectsInactive.Include))
            {
                var ev = EventField.GetValue(b) as UnityEvent;
                var btn = b;
                ev?.AddListener(() => Press(btn.transform));
            }
        }

        readonly System.Collections.Generic.Dictionary<Transform, Vector3> baseScale = new System.Collections.Generic.Dictionary<Transform, Vector3>();
        readonly System.Collections.Generic.Dictionary<Transform, Coroutine> running = new System.Collections.Generic.Dictionary<Transform, Coroutine>();

        void Press(Transform t)
        {
            Houston.P2.P2Sfx.PlayAt(Houston.P2.P2Sfx.Kind.Press, t.position, 0.8f);
            if (!baseScale.ContainsKey(t)) baseScale[t] = t.localScale;
            if (running.TryGetValue(t, out var c) && c != null) StopCoroutine(c);
            running[t] = StartCoroutine(Punch(t, baseScale[t]));
        }

        // 빠르게 눌렸다가(0.06초) 살짝 튕기며 돌아온다(0.28초)
        static IEnumerator Punch(Transform t, Vector3 s)
        {
            const float down = 0.06f, up = 0.28f;
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / down)
            {
                float e = 1f - (1f - a) * (1f - a);
                t.localScale = s * Mathf.Lerp(1f, 0.86f, e); yield return null;
            }
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / up)
            {
                float spring = 1f - Mathf.Exp(-6f * a) * Mathf.Cos(a * 11f);
                t.localScale = s * Mathf.LerpUnclamped(0.86f, 1f, spring); yield return null;
            }
            t.localScale = s;
        }
    }
}
