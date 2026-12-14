using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P1
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class P1BasicControls : MonoBehaviour
    {
        [Header("Station camera angles")]
        [SerializeField] private Transform navigationView;
        [SerializeField] private Transform externalCameraView;
        [SerializeField] private Transform systemPcView;
        [SerializeField] private Transform repairView;
        [SerializeField, Min(.01f)] private float degreesPerPixel = .12f;
        [SerializeField, Range(10, 89)] private float pitchLimit = 80f;
        [SerializeField, Min(.1f)] private float clickDistance = 8f;
        [SerializeField] private LayerMask clickLayers = Physics.DefaultRaycastLayers;

        private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        private readonly P1PanelTarget[] panels = new P1PanelTarget[4];
        private Camera pilot;
        private P1Mission mission;
        private P1ViewSmoother smoother;
        private P1PanelTarget focused;
        private P1PanelTarget aimed;
        private float yaw, pitch;
        private bool waitForRelease, aligned;
        private int ignoreFrame = -1;

        public bool HasFocus => focused != null;
        private bool ModalOpen => mission && mission.State != null &&
            (mission.State.AwaitingApproval || mission.State.Stage == P1Stage.Ending);
        public bool CanOperate(Transform part) => focused && aligned && !waitForRelease &&
            !HoustonPauseMenu.Paused && !ModalOpen && !AutoReturning && part && part.IsChildOf(focused.transform);

        private bool AutoReturning => mission && mission.State != null && mission.State.Stage == P1Stage.AutoReturn;
        public Transform FocusedView => AutoReturning ? navigationView : focused ? focused.View : null;
        public string AimedLabel => aimed ? aimed.Label : null;

        private void Awake()
        {
            pilot = GetComponent<Camera>();
            mission = FindAnyObjectByType<P1Mission>();
            Bind(0, navigationView, "P1_NavConsole_01", "항법");
            Bind(1, externalCameraView, "P1_CameraPanel_01", "카메라");
            Bind(2, systemPcView, "P1_SystemPC_01", "시스템 PC");
            Bind(3, repairView, "P1_RepairPanel_01", "수리");
            if (externalCameraView) transform.rotation = externalCameraView.rotation;
            ReadAngles();
        }

        private void Bind(int index, Transform view, string model, string label)
        {
            var root = GameObject.Find(model);
            if (!root || !view) return;
            var target = root.GetComponent<P1PanelTarget>();
            if (!target) target = root.AddComponent<P1PanelTarget>();
            target.Bind(this, view, label);
            panels[index] = target;
        }

        private void OnEnable()
        {
            HoustonPauseMenu.PausedChanged += PauseChanged;
            if (Application.isFocused && !HoustonPauseMenu.Paused) SetCursor(false);
        }

        private void OnDisable()
        {
            HoustonPauseMenu.PausedChanged -= PauseChanged;
            focused = aimed = null;
            ReadAngles();
            SetCursor(true);
        }

        private void PauseChanged(bool paused) => ignoreFrame = Time.frameCount;

        private static void SetCursor(bool pointer)
        {
            Cursor.lockState = pointer ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = pointer;
        }

        private void ReadAngles()
        {
            yaw = transform.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, transform.eulerAngles.x);
        }

        private void Update()
        {
            if (HoustonPauseMenu.Paused || Time.frameCount == ignoreFrame) return;
            if (ModalOpen)
            {
                focused = aimed = null;
                SetCursor(true);
                return;
            }
            if (AutoReturning && navigationView)
            {
                focused = aimed = null;
                if (!smoother) smoother = GetComponent<P1ViewSmoother>();
                if (smoother) smoother.TurnTo(navigationView.rotation);
                else transform.rotation = navigationView.rotation;
                return;
            }
            if (HasFocus && !aligned)
            {
                if (smoother) aligned = smoother.TurnTo(focused.View.rotation);
                else
                {
                    transform.rotation = focused.View.rotation;
                    aligned = true;
                }
            }
            if (HasFocus && aligned) transform.rotation = focused.View.rotation;
            if (!Application.isFocused) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            bool click = mouse.leftButton.wasPressedThisFrame;
            if (HasFocus)
            {
                if (mouse.rightButton.wasPressedThisFrame) { LeavePanel(); return; }
                if (!mouse.leftButton.isPressed) waitForRelease = false;
                if (!waitForRelease && aligned && click) PressAt(mouse.position.ReadValue());
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                if (click) SetCursor(false);
                return;
            }
            Vector2 delta = mouse.delta.ReadValue() * (degreesPerPixel * HoustonSettings.MouseScale);
            yaw = Mathf.Repeat(yaw + delta.x, 360f);
            pitch = Mathf.Clamp(pitch - delta.y, -pitchLimit, pitchLimit);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            aimed = AimedPanel();
            if (click || (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame))
                FocusAimedPanel();
        }

        private P1PanelTarget AimedPanel()
        {
            var ray = new Ray(transform.position, transform.forward);
            float closest = clickDistance;
            P1PanelTarget result = null;
            foreach (var panel in panels)
            {
                if (panel && panel.Hit(ray, out float distance) && distance <= closest)
                { result = panel; closest = distance; }
            }
            return result;
        }

        public bool FocusAimedPanel()
        {
            if (!isActiveAndEnabled || HasFocus || HoustonPauseMenu.Paused || ModalOpen || AutoReturning) return false;
            focused = AimedPanel();
            if (!focused) return false;
            smoother = GetComponent<P1ViewSmoother>();
            if (smoother && Quaternion.Angle(transform.rotation, focused.View.rotation) > 20f)
                Houston.P2.P2Sfx.Play(Houston.P2.P2Sfx.Kind.Swivel, .7f);
            aligned = false;
            waitForRelease = Mouse.current != null && Mouse.current.leftButton.isPressed;
            SetCursor(true);
            return true;
        }

        public void LeavePanel()
        {
            if (!HasFocus) return;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            focused = aimed = null;
            ReadAngles();
            SetCursor(false);
        }

        private void PressAt(Vector2 position)
        {
            var events = EventSystem.current;
            if (events)
            {
                uiHits.Clear();
                events.RaycastAll(new PointerEventData(events) { position = position }, uiHits);
                if (uiHits.Count > 0 && uiHits[0].module is GraphicRaycaster) return;
            }
            if (!Physics.Raycast(pilot.ScreenPointToRay(position), out var hit, clickDistance,
                    clickLayers, QueryTriggerInteraction.Ignore) || !CanOperate(hit.transform)) return;
            var button = hit.collider.GetComponentInParent<P1WorldButton>();
            if (button) button.Press();
        }
    }
}
