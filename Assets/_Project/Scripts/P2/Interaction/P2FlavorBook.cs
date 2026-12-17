using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// 책장 잡책: E → 화면 가운데에 한 줄 설명만 띄운다 (카메라는 그대로).
    /// 2026-12-18 사용자 제안: 발더스 게이트 3 책처럼 읽을 수는 있지만 내용은 짧은 묘사 한 줄. 퍼즐 단서 아님.
    /// </summary>
    public sealed class P2FlavorBook : P2Usable
    {
        [TextArea(2, 4)] public string line;
        public override string Prompt => "읽기";

        public override void Use(P2Interactor who)
        {
            if (string.IsNullOrEmpty(line) || !P2Hud.Instance) return;
            P2Sfx.Play(P2Sfx.Kind.Paper, 0.45f);
            P2Hud.Instance.Flash(line, 2.5f + line.Length * 0.06f);
        }
    }
}
