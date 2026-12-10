using UnityEngine;

namespace Houston.P2
{
    /// <summary>이 오브젝트를 보고 E를 누르면 다른 대상으로 넘긴다 (예: 콘솔 키보드 → 남쪽 터미널 화면).</summary>
    public sealed class P2FocusRedirect : MonoBehaviour
    {
        public P2Focusable target;
    }
}
