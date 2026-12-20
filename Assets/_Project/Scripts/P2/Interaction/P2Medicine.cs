using UnityEngine;

namespace Houston.P2
{
    /// <summary>약병: E → 복용. 감염도가 내려가고 병이 사라진다 (노션: 약 섭취). 의료 기록 종이: "약은 몇 병뿐, 아껴 쓸 것".</summary>
    public sealed class P2Medicine : P2Usable
    {
        public P2HealthDriver health;
        public override string Prompt => "약 먹기";

        void Awake() { if (!health) health = FindAnyObjectByType<P2HealthDriver>(); }

        public override void Use(P2Interactor who)
        {
            if (!health && who && who.controller)
                health = who.controller.GetComponent<P2HealthDriver>();
            if (!health || !health.infection || health.Collapsed)
            {
                Debug.LogWarning("[P2Medicine] Valid P2HealthDriver / infection required.", this);
                return;
            }
            health.TakeMedicine();
            P2Sfx.Play(P2Sfx.Kind.Pill, 0.5f);   // 2026-12-18 리뷰: 혼자 1.0이라 튐
            gameObject.SetActive(false);
        }
    }
}
