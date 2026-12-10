using UnityEngine;

namespace Houston.P2
{
    /// <summary>전원 켜기/끄기 (라디오, 수경재배기 성장등 등). 조명과 발광을 함께 끈다.</summary>
    public sealed class P2PowerToggle : P2Usable
    {
        public string label = "POWER";
        public Light[] lights;
        public Renderer[] glow;
        public bool isOn = true;
        Color[] baseEmission;

        public override string Prompt => label + (isOn ? " 끄기" : " 켜기");

        void Awake()
        {
            if (glow == null) return;
            baseEmission = new Color[glow.Length];
            for (int i = 0; i < glow.Length; i++)
                if (glow[i]) baseEmission[i] = glow[i].material.HasProperty("_EmissionColor") ? glow[i].material.GetColor("_EmissionColor") : Color.black;
            Apply();
        }

        public override void Use(P2Interactor who) { isOn = !isOn; Apply(); }

        void Apply()
        {
            if (lights != null) foreach (var l in lights) if (l) l.enabled = isOn;
            if (glow == null) return;
            for (int i = 0; i < glow.Length; i++)
            {
                if (!glow[i]) continue;
                var m = glow[i].material;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", isOn ? (baseEmission[i].maxColorComponent > 0.01f ? baseEmission[i] : new Color(0.9f, 0.6f, 0.25f)) : Color.black);
            }
        }
    }
}
