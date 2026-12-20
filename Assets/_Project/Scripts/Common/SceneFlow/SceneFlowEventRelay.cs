using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Video;

namespace Houston.SceneFlow
{
    public enum FlowRelayMode { Manual, TimelineStopped, VideoEnded }

    [DisallowMultipleComponent]
    public sealed class SceneFlowEventRelay : MonoBehaviour
    {
        [Tooltip("Manual: connect Fire() to a button, UnityEvent, animation/timeline signal, or gameplay event.")]
        public FlowRelayMode mode = FlowRelayMode.Manual;
        public string signal;
        [Tooltip("Written together before evaluating the signal. Useful for choices and ending outcomes.")]
        public List<FlowValue> assignments = new List<FlowValue>();
        [Tooltip("Used in TimelineStopped mode. Stop() also counts as completion; use Manual + a Timeline Signal for natural completion only.")]
        public PlayableDirector director;
        [Tooltip("Used in VideoEnded mode. Disable Loop on the VideoPlayer for a normal ending.")]
        public VideoPlayer videoPlayer;
        public bool fireOnlyOnce;
        private bool fired;

        private void OnEnable()
        {
            if (mode == FlowRelayMode.TimelineStopped && director != null) director.stopped += OnDirectorStopped;
            if (mode == FlowRelayMode.VideoEnded && videoPlayer != null) videoPlayer.loopPointReached += OnVideoEnded;
        }
        private void OnDisable()
        {
            if (director != null) director.stopped -= OnDirectorStopped;
            if (videoPlayer != null) videoPlayer.loopPointReached -= OnVideoEnded;
        }
        private void OnDirectorStopped(PlayableDirector _) => Fire();
        private void OnVideoEnded(VideoPlayer _) => Fire();

        // Unity Button OnClick() and other UnityEvents can call this parameterless method.
        public void Fire() => FireSignal(signal);
        // Use this to choose a different signal in a UnityEvent string argument.
        public void FireSignal(string eventName)
        {
            if (fireOnlyOnce && fired) return;
            var manager = SceneFlowManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning("[SceneFlow] No active manager. Install one in the starting scene.", this);
                return;
            }
            fired = true;
            manager.Dispatch(eventName, assignments);
        }
        public void QuitApplication() => Application.Quit();
    }
}
