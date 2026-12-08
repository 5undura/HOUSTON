using UnityEngine;

namespace Houston.P2
{
    /// <summary>약병: E → 복용. 감염도가 내려가고 병이 사라진다 (노션: 약 섭취). 의료 기록 종이: "약은 몇 병뿐, 아껴 쓸 것".</summary>
    public sealed class P2Medicine : P2Usable
    {
        public P2HealthDriver health;
        public override string Prompt => "약 먹기";

        void Awake() { if (!health) health = FindFirstObjectByType<P2HealthDriver>(); }

        public override void Use(P2Interactor who)
        {
            if (health) health.TakeMedicine();
            P2Sfx.Play(P2Sfx.Kind.Pill);
            who.Flash("약을 먹었다. 숨이 조금 편해진다.");
            gameObject.SetActive(false);
        }
    }
}
