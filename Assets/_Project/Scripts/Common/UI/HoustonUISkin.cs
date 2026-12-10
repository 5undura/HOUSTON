using UnityEngine;

namespace Houston
{
    /// <summary>
    /// 메뉴 그래픽 묶음 (Assets/_Project/Resources/HoustonUISkin.asset). 시작 화면·일시정지 메뉴가 쓴다.
    /// 그림은 ArtSource/Common/_tools/build_title_ui.py (배경은 build_keyart.py, 블렌더 렌더)로 만든다.
    /// </summary>
    [CreateAssetMenu(menuName = "HOUSTON/UI Skin", fileName = "HoustonUISkin")]
    public sealed class HoustonUISkin : ScriptableObject
    {
        [System.Serializable] public struct Label { public string key; public Sprite sprite; }

        public Texture2D keyArt;
        public Sprite logo;
        public Sprite cardP1, cardP1Hover, cardP2, cardP2Hover;
        [Tooltip("9분할 (Sprite Border 지정)")] public Sprite buttonFrame, buttonFrameHover, panelFrame;
        public Label[] labels;

        public Sprite GetLabel(string key)
        {
            if (labels == null || string.IsNullOrEmpty(key)) return null;
            foreach (var l in labels) if (l.key == key) return l.sprite;
            return null;
        }

        static HoustonUISkin cached;
        public static HoustonUISkin Load() => cached ? cached : cached = Resources.Load<HoustonUISkin>("HoustonUISkin");
    }
}
