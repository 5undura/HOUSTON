using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// 보고 E를 누르면 카메라가 정해진 자리로 옮겨 가는 대상 (컴퓨터 화면, 종이, 현황판, 회복 캡슐).
    /// P2Interactor가 GetFocusPose로 카메라를 옮기고 SetFocused로 알려 준다.
    /// </summary>
    public abstract class P2Focusable : MonoBehaviour
    {
        public virtual string Prompt => "보기";
        /// <summary>포커스 중 키보드 입력을 받는지 (화면 하단 안내 문구용)</summary>
        public virtual bool WantsKeyboard => false;
        /// <summary>포커스 중 오른쪽 아래 키 안내 ("KEY 말|KEY 말"). 비우면 기본값</summary>
        public virtual string FocusHint => null;
        public virtual float FocusFov => 55f;
        /// <summary>보는 동안 PSX 해상도를 올려 글자가 읽히게 (컴퓨터 화면)</summary>
        protected virtual bool SharpenWhenFocused => false;
        public bool Focused { get; private set; }

        public void SetFocused(bool focused)
        {
            Focused = focused;
            if (SharpenWhenFocused) P2ReadableView.ReadFocus.Set(focused);
            OnFocusChanged(focused);
        }

        protected virtual void OnFocusChanged(bool focused) { }

        public abstract void GetFocusPose(out Vector3 position, out Quaternion rotation);
    }

    /// <summary>보고 E를 누르면 바로 동작하는 대상 (약병, 레버, 전원 스위치).</summary>
    public abstract class P2Usable : MonoBehaviour
    {
        public virtual string Prompt => "사용";
        public virtual bool CanUse => true;
        public abstract void Use(P2Interactor who);
    }
}
