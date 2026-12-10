using UnityEngine;
using UnityEngine.EventSystems;

namespace Houston
{
    /// <summary>마우스를 올리면 살짝 커진다.</summary>
    public sealed class HoverGrow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float scale = 1.05f;
        bool over;
        public void OnPointerEnter(PointerEventData e) { over = true; P2.P2Sfx.Play(P2.P2Sfx.Kind.Click, 0.4f); }
        public void OnPointerExit(PointerEventData e) { over = false; }
        void Update()
        {
            float k = Mathf.MoveTowards(transform.localScale.x, over ? scale : 1f, Time.unscaledDeltaTime * 0.6f);
            transform.localScale = new Vector3(k, k, 1);
        }
    }
}
