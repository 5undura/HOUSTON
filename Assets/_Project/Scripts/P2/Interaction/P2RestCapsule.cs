using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// 호흡 보조 캡슐: E → 누운 시점(RestView)으로, 누워 있는 동안 감염도가 내려간다 (노션의 '수면'). ESC로 일어남.
    /// RestView 자식이 없으면 캡슐 위 0.9m에서 천장을 보게 한다.
    /// </summary>
    public sealed class P2RestCapsule : P2Focusable
    {
        public Transform restView;
        public P2HealthDriver health;
        public override string Prompt => "캡슐에 눕기";
        public override float FocusFov => 60f;

        void Awake()
        {
            if (!restView) restView = transform.Find("RestView");
            if (!health) health = FindFirstObjectByType<P2HealthDriver>();
        }

        protected override void OnFocusChanged(bool focused)
        {
            if (health) health.Resting = focused;
        }

        public override void GetFocusPose(out Vector3 position, out Quaternion rotation)
        {
            if (restView) { position = restView.position; rotation = restView.rotation; return; }
            var r = GetComponentInChildren<Renderer>();
            var c = r ? r.bounds.center : transform.position;
            position = c + Vector3.up * 0.5f;
            rotation = Quaternion.LookRotation(Vector3.up, transform.forward);
        }
    }
}
