using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.Ending
{
    /// <summary>Invoke exactly once after a successful terminal authorization / P1 transmission.</summary>
    public sealed class HoustonEndingEntry : MonoBehaviour
    {
        public string p1Scene = "Ending_P1";
        public string p2Scene = "Ending_P2";
        [Min(.1f)] public float fadeSeconds = 3f;
        [Tooltip("Optional controls to disable immediately (movement, look, interaction). Do not assign this component.")]
        public Behaviour[] controlsToDisable;
        bool started;

        public void FinishP1() { Begin(p1Scene); }
        public void FinishP2() { Begin(p2Scene); }

        void Begin(string target)
        {
            if (started) return;
            if (!Application.CanStreamedLevelBeLoaded(target))
            {
                Debug.LogError("[HOUSTON Ending] Add the ending scene to the active build scene list: "+target,this);
                return;
            }
            started = true;
            if (controlsToDisable != null)
                foreach (var control in controlsToDisable)
                    if (control != null && control != this) control.enabled = false;
            StartCoroutine(FadeAndLoad(target));
        }

        IEnumerator FadeAndLoad(string target)
        {
            var root = new GameObject("HOUSTON Ending Fade",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            root.transform.SetParent(transform,false);
            var canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=32760;
            var child=new GameObject("Black",typeof(RectTransform),typeof(Image));
            var r=child.GetComponent<RectTransform>();
            r.SetParent(root.transform,false);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=Vector2.zero;r.offsetMax=Vector2.zero;
            var image=child.GetComponent<Image>();
            image.color=new Color(0,0,0,0);image.raycastTarget=true;
            float elapsed=0;
            while(elapsed<fadeSeconds)
            {
                elapsed+=Time.unscaledDeltaTime;
                image.color=new Color(0,0,0,Mathf.Clamp01(elapsed/Mathf.Max(.01f,fadeSeconds)));
                yield return null;
            }
            image.color=Color.black;
            yield return null;
            SceneManager.LoadScene(target);
        }
    }
}
