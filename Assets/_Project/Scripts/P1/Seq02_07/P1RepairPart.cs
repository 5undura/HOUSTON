using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Houston.P1
{
    // Optional visual binding. Keep the clickable collider on a stationary parent.
    public sealed class P1RepairPart : MonoBehaviour
    {
        private enum Kind { Wire, Switch, Knob, Slider, Fuse }
        [SerializeField] private P1Mission mission;
        [SerializeField] private Kind kind;
        [SerializeField, Range(1, 6)] private int number = 1;
        [SerializeField] private Transform movingMesh;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Vector3 localAxis = Vector3.up;
        [SerializeField] private float travel = 0.1f;
        [SerializeField] private float degreesPerStep = 30f;
        [SerializeField] private Slider uiSlider;
        [Header("Optional cable between modeled terminals")]
        [SerializeField] private LineRenderer cable;
        [SerializeField] private Transform wireStart;
        [SerializeField] private Transform[] terminals = new Transform[6];
        private Vector3 restPosition;
        private Quaternion restRotation;
        private MaterialPropertyBlock properties;
        private bool pendingDrag;
        private float requestedLevel;

        private void Awake()
        {
            if (movingMesh != null)
            {
                restPosition = movingMesh.localPosition;
                restRotation = movingMesh.localRotation;
            }
            properties = new MaterialPropertyBlock();
            if (kind == Kind.Slider && uiSlider != null)
            {
                uiSlider.wholeNumbers = true;
                uiSlider.minValue = 0;
                uiSlider.maxValue = P1MissionState.MaxLoad;
            }
        }

        private void OnEnable()
        {
            if (mission != null) mission.Changed += Refresh;
            if (kind == Kind.Slider && uiSlider != null) uiSlider.onValueChanged.AddListener(Drag);
            Refresh();
        }

        private void OnDisable()
        {
            pendingDrag = false;
            if (mission != null) mission.Changed -= Refresh;
            if (kind == Kind.Slider && uiSlider != null) uiSlider.onValueChanged.RemoveListener(Drag);
        }

        private void Drag(float value)
        {
            requestedLevel = value;
            pendingDrag = true;
        }

        private void LateUpdate()
        {
            if (!pendingDrag || mission == null) return;
            // Count one attempted operation when the pilot releases the slider.
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(0)) return;
#endif
            pendingDrag = false;
            mission.SetSlider(number, requestedLevel);
        }

        private void Refresh()
        {
            var state = mission != null ? mission.State : null;
            if (state == null) return;
            int i = number - 1;
            int count = kind == Kind.Wire ? P1MissionState.WireNames.Length :
                kind == Kind.Fuse ? 2 : kind == Kind.Slider ? 4 : 3;
            if (i < 0 || i >= count) return;
            switch (kind)
            {
                case Kind.Wire:
                    int terminal = state.Wire(i);
                    bool drawCable = terminal > 0 && cable != null && wireStart != null &&
                        terminals != null && terminal <= terminals.Length && terminals[terminal - 1] != null;
                    if (indicator != null) indicator.enabled = terminal != 0 && !drawCable;
                    if (cable != null)
                    {
                        cable.enabled = drawCable;
                        if (drawCable)
                        {
                            cable.useWorldSpace = true;
                            cable.positionCount = 2;
                            cable.SetPosition(0, wireStart.position);
                            cable.SetPosition(1, terminals[terminal - 1].position);
                        }
                    }
                    break;
                case Kind.Fuse:
                    if (indicator != null)
                    {
                        Color color = state.Fuse(i) ? Color.green : Color.red;
                        indicator.GetPropertyBlock(properties);
                        properties.SetColor("_BaseColor", color);
                        properties.SetColor("_Color", color);
                        indicator.SetPropertyBlock(properties);
                    }
                    break;
                case Kind.Slider:
                    if (movingMesh != null)
                        movingMesh.localPosition = restPosition + localAxis.normalized * (travel * state.Slider(i) / P1MissionState.MaxLoad);
                    if (uiSlider != null)
                    {
                        if (!pendingDrag) uiSlider.SetValueWithoutNotify(state.Slider(i));
                        uiSlider.interactable = state.AdjustingLoads ||
                            (state.Stage == P1Stage.Emergency && state.ErrorRead && !state.Committed);
                    }
                    break;
                default:
                    int step = kind == Kind.Knob ? state.Knob(i) : (state.Switch(i) ? 1 : 0);
                    if (movingMesh != null)
                        movingMesh.localRotation = restRotation * Quaternion.AngleAxis(degreesPerStep * step, localAxis);
                    break;
            }
        }
    }
}
