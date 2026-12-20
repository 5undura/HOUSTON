using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.SceneFlow
{
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class SceneFlowManager : MonoBehaviour
    {
        public static SceneFlowManager Instance { get; private set; }
        [SerializeField] private SceneFlowGraph graph;
        [SerializeField, Min(0)] private float fadeOutSeconds = 0.65f;
        [SerializeField, Min(0)] private float fadeInSeconds = 0.65f;
        [SerializeField] private bool logTransitions = true;
        private readonly Dictionary<string, string> state = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Queue<FlowInput> queue = new Queue<FlowInput>();
        private FlowNode current;
        private string pendingNodeId;
        private CanvasGroup overlay;
        private bool busy, acceptEvents, entered;
        private ulong? boundHandle;
        private float elapsed;
        public string CurrentNodeId => current == null ? "" : current.id;
        public bool IsTransitioning => busy;
        public IReadOnlyDictionary<string, string> State => state;

        private sealed class FlowInput
        {
            public string signal;
            public List<FlowValue> assignments;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            if (graph == null) { Debug.LogError("[SceneFlow] Assign a SceneFlowGraph.", this); enabled = false; return; }
            Instance = this;
            if (transform.parent != null) transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            CreateOverlay();
            ResetState();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        private void Start()
        {
            var scene = SceneManager.GetActiveScene();
            if (!boundHandle.HasValue && scene.IsValid()) BindScene(scene);
        }
        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) BindScene(scene);
        }
        private void BindScene(Scene scene)
        {
            ulong rawHandle = scene.handle.GetRawData();
            if (boundHandle == rawHandle) return;
            boundHandle = rawHandle;
            current = graph.FindNode(pendingNodeId);
            if (current == null || current.scenePath != scene.path) current = graph.FindScene(scene.path);
            pendingNodeId = null;
            entered = false;
            elapsed = 0;
            queue.Clear();
            acceptEvents = current != null;
            if (current == null)
            {
                Debug.LogWarning($"[SceneFlow] Scene not registered: {scene.path}", this);
                return;
            }
            if (current.resetStateOnEnter) ResetState();
            Apply(current.entryAssignments);
            if (logTransitions) Debug.Log($"[SceneFlow] Entered {current.id}", this);
        }
        private void ResetState()
        {
            state.Clear();
            Apply(graph.defaultState);
        }
        private HashSet<string> Apply(IEnumerable<FlowValue> values)
        {
            var changed = new HashSet<string>(StringComparer.Ordinal);
            if (values == null) return changed;
            foreach (var v in values)
            {
                if (v == null || string.IsNullOrWhiteSpace(v.key)) continue;
                string value = v.value ?? "";
                if (!state.TryGetValue(v.key, out var old) || old != value) changed.Add(v.key);
                state[v.key] = value;
            }
            return changed;
        }
        public string GetValue(string key, string fallback = "") => !string.IsNullOrEmpty(key) && state.TryGetValue(key, out var v) ? v : fallback;
        public void Emit(string signal) => Dispatch(signal, null);
        public void SetValue(string key, string value) => Dispatch(null, new[] { new FlowValue(key, value) });
        public void SetBool(string key, bool value) => SetValue(key, value ? "true" : "false");
        public void SetValueAndEmit(string key, string value, string signal) => Dispatch(signal, new[] { new FlowValue(key, value) });

        // State assignments are applied atomically before checking the signal route.
        // If no signal route matches, StateChanged routes may match actual changed keys.
        public void Dispatch(string signal, IEnumerable<FlowValue> assignments)
        {
            if (!acceptEvents)
            {
                if (logTransitions) Debug.LogWarning("[SceneFlow] Event ignored while leaving a scene or before scene binding: " + signal, this);
                return;
            }
            var input = new FlowInput { signal = signal, assignments = new List<FlowValue>() };
            if (assignments != null)
                foreach (var v in assignments)
                    if (v != null) input.assignments.Add(new FlowValue(v.key, v.value));
            // Always process in arrival order. New-scene signals during fade-in are queued.
            queue.Enqueue(input);
        }
        private void Update()
        {
            if (busy || current == null || !acceptEvents) return;
            if (!entered)
            {
                entered = true;
                if (TryRoute(FlowTrigger.OnEnter, null, null)) return;
            }
            while (queue.Count > 0 && !busy)
            {
                var input = queue.Dequeue();
                var changed = Apply(input.assignments);
                bool matched = !string.IsNullOrWhiteSpace(input.signal) && TryRoute(FlowTrigger.Signal, input.signal, changed);
                if (!matched && changed.Count > 0) matched = TryRoute(FlowTrigger.StateChanged, null, changed);
                if (!matched && !string.IsNullOrWhiteSpace(input.signal) && logTransitions)
                    Debug.Log($"[SceneFlow] No eligible route for {current.id}: {input.signal}", this);
            }
            if (busy) return;
            elapsed += Time.unscaledDeltaTime;
            TryRoute(FlowTrigger.AfterSeconds, null, null);
        }
        private bool TryRoute(FlowTrigger type, string signal, HashSet<string> changed)
        {
            if (current == null || current.routes == null || busy) return false;
            foreach (var route in current.routes)
            {
                if (route == null || !route.enabled || route.trigger != type) continue;
                if (type == FlowTrigger.Signal && (string.IsNullOrWhiteSpace(route.eventKey) || route.eventKey != signal)) continue;
                if (type == FlowTrigger.StateChanged && (changed == null || changed.Count == 0 || (!string.IsNullOrEmpty(route.eventKey) && !changed.Contains(route.eventKey)))) continue;
                if (type == FlowTrigger.AfterSeconds && elapsed < Mathf.Max(0, route.delaySeconds)) continue;
                if (!route.ConditionsPass(state)) continue;
                var target = graph.FindNode(route.targetNode);
                if (target == null || string.IsNullOrEmpty(target.scenePath))
                {
                    Debug.LogError($"[SceneFlow] Route '{route.displayName}' has an invalid destination: {route.targetNode}", this);
                    return false;
                }
                int index = SceneUtility.GetBuildIndexByScenePath(target.scenePath);
                if (index < 0)
                {
                    Debug.LogError($"[SceneFlow] Add destination scene to the active Build Profile: {target.scenePath}", this);
                    return false;
                }
                busy = true;
                acceptEvents = false;
                queue.Clear();
                Apply(route.assignments);
                if (logTransitions) Debug.Log($"[SceneFlow] {current.id} -> {target.id} ({route.displayName})", this);
                StartCoroutine(LoadRoute(route, target, index));
                return true;
            }
            return false;
        }
        private IEnumerator LoadRoute(FlowRoute route, FlowNode target, int index)
        {
            if (route.useFade) yield return FadeTo(1, fadeOutSeconds);
            if (route.resetTimeScale) Time.timeScale = 1f;
            pendingNodeId = target.id;
            AsyncOperation op = null;
            try { op = SceneManager.LoadSceneAsync(index, LoadSceneMode.Single); }
            catch (Exception ex) { Debug.LogException(ex, this); }
            if (op == null)
            {
                Debug.LogError("[SceneFlow] Scene load could not start.", this);
                pendingNodeId = null;
                acceptEvents = current != null;
                yield return FadeTo(0, fadeInSeconds);
                busy = false;
                yield break;
            }
            yield return op;
            var active = SceneManager.GetActiveScene();
            if (boundHandle != active.handle.GetRawData()) BindScene(active);
            if (route.useFade) yield return FadeTo(0, fadeInSeconds);
            busy = false;
        }
        private void CreateOverlay()
        {
            var root = new GameObject("SceneFlow_Fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            overlay = root.GetComponent<CanvasGroup>();
            var panel = new GameObject("Black", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            panel.transform.SetParent(root.transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            var image = panel.GetComponent<Image>(); image.color = Color.black; image.raycastTarget = true;
            overlay.alpha = 0; overlay.blocksRaycasts = false; overlay.interactable = false;
        }
        private IEnumerator FadeTo(float target, float duration)
        {
            overlay.blocksRaycasts = true;
            float start = overlay.alpha;
            if (duration > 0)
            {
                float t = 0;
                while (t < duration)
                {
                    t += Time.unscaledDeltaTime;
                    overlay.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / duration));
                    yield return null;
                }
            }
            overlay.alpha = target;
            overlay.blocksRaycasts = target > 0.001f;
        }
    }
}
