using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Houston.P2
{
    /// <summary>
    /// [임시 조작] P2 플레이어의 E(또는 왼쪽 클릭) 상호작용.
    /// - P2Focusable: 카메라가 대상 정면으로 부드럽게 이동, ESC로 복귀 (몸은 그대로, 이동·시점은 SetInteractionMode로 잠금)
    /// - P2Usable: 바로 Use()
    /// P2 코드 담당의 상호작용 시스템이 올라오면 이 컴포넌트를 그쪽으로 바꾸고, 대상 컴포넌트(P2Focusable/P2Usable)는 그대로 쓴다.
    /// 팀원 상호작용 시스템(P2InteractionManager / P2Interactable)과 같은 씬에 있으면 그쪽이 우선:
    /// P2Interactable·P2MedPodController의 실제 조작은 기존 시스템이 처리한다.
    /// 안내 UI와 단서 읽기 PSX 효과만 이곳에서 공통으로 연결한다.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // 감염 카메라 효과(P2CameraEffects)가 카메라를 흔든 뒤에 덮어쓴다
    public sealed class P2Interactor : MonoBehaviour, IP2CollapseInterruptible
    {
        public Camera playerCamera;
        public P2FirstPersonController controller;

        // MedPod: control and input remain in P2MedPodController.
        // This component owns only the teammate HUD and entrance SFX.
        [Header("MedPod Interaction Feedback")]
        public P2MedPodController medPod;
        [Min(0f)] public float medPodPromptDistance = 3.04f;
        public LayerMask medPodPromptLayers = ~0;
        public string medPodPrompt = "인큐베이터 사용";
        [Range(0f, 1f)] public float medPodSfxVolume = 0.7f;
        public bool suppressLegacyMedPodPrompt = true;

        P2MedPodController feedbackPod;
        bool feedbackPodOriginalDebugHint;
        bool feedbackPodOriginalPhaseHud;
        bool feedbackPodWasBusy;

        bool MedPodBusy => medPod && medPod.isActiveAndEnabled && medPod.IsBusy;
        [Tooltip("고를 수 있는 거리 (m)")] public float reach = 2.8f;
        [Tooltip("카메라 이동 시간 (초)")] public float blendTime = 0.45f;

        public P2Focusable Current { get; private set; }
        public bool Locked { get; set; }          // 의식을 잃었을 때 등
        P2Focusable hoverFocus; P2Usable hoverUse;
        float t; bool exiting;
        Vector3 fromPos; Quaternion fromRot; float fromFov;
        Vector3 savedLocalPos; Quaternion savedLocalRot;

        public bool IsFocused => Current != null;
        // Seat -> screen -> seat is a nested focus session. Restore the original player pose
        // only when leaving the outer seat (or when collapse interrupts the session).
        public float LastExitTime { get; private set; } = -9f;
        public bool Exiting => exiting;
        P2Focusable outer;
        float baseFov;
        [Header("Original P2 Interaction / Shared HUD")]
        [Tooltip("Existing P2InteractionManager on P2_Player. Automatically found if empty.")]
        public P2InteractionManager legacyManager;
        public bool suppressLegacyInteractionPrompt = true;

        [Header("Clue Reading / PSX")]
        [Tooltip("Use the teammate's ReadFocus PSX override during the original manager's clue-reading sessions.")]
        public bool sharpenLegacyClues = true;
        [Tooltip("Other readable original interactables whose display name is not recognized automatically.")]
        public P2Interactable[] extraLegacyReadTargets = new P2Interactable[0];
        [Tooltip("Targets that should always keep the original PSX look.")]
        public P2Interactable[] excludedLegacyReadTargets = new P2Interactable[0];

        P2InteractionManager hintManager;
        bool originalManagerDebugHint;
        bool legacyReadFocusActive;
        bool legacyManagerSearched;
        readonly Dictionary<GameObject, bool> originalBlueprintGuidance =
            new Dictionary<GameObject, bool>();
        bool blueprintGuidanceSuppressed;

        P2InteractionManager GetLegacyManager()
        {
            if (!legacyManager && !legacyManagerSearched)
            {
                legacyManager = GetComponent<P2InteractionManager>();
                if (!legacyManager) legacyManager = FindAnyObjectByType<P2InteractionManager>();
                legacyManagerSearched = true;
            }
            return legacyManager;
        }

        /// <summary>Original manager is entering, inspecting or returning from an interaction.</summary>
        public bool TeamSystemBusy
        {
            get
            {
                var manager = GetLegacyManager();
                return manager && manager.isActiveAndEnabled && manager.IsInFocusMode;
            }
        }
        public bool IsWorking => Current is P2ScreenSurface && !exiting;

        void Reset()
        {
            playerCamera = GetComponentInChildren<Camera>(true);
            controller = GetComponent<P2FirstPersonController>();
        }

        void OnEnable()
        {
            if (!controller) controller = GetComponent<P2FirstPersonController>();
            if (!playerCamera) playerCamera = GetComponentInChildren<Camera>(true);
            if (!medPod) medPod = FindAnyObjectByType<P2MedPodController>();
            legacyManagerSearched = false;
            GetLegacyManager();
            BindMedPodFeedback();
        }

        void OnDisable()
        {
            ReleaseMedPodFeedback();
            ReleaseLegacyFeedback();
        }

        void BindMedPodFeedback()
        {
            if (feedbackPod == medPod) return;
            ReleaseMedPodFeedback();

            feedbackPod = medPod;
            if (!feedbackPod) return;

            feedbackPodOriginalDebugHint = feedbackPod.showDebugHint;
            feedbackPodOriginalPhaseHud = feedbackPod.showPhaseHud;
            // Avoid an extra sound if this component is enabled mid-treatment.
            feedbackPodWasBusy = MedPodBusy;
        }

        void ReleaseMedPodFeedback()
        {
            if (feedbackPod)
            {
                feedbackPod.showDebugHint = feedbackPodOriginalDebugHint;
                feedbackPod.showPhaseHud = feedbackPodOriginalPhaseHud;
            }

            feedbackPod = null;
            feedbackPodWasBusy = false;
        }

        void UpdateMedPodFeedback()
        {
            BindMedPodFeedback();
            if (!feedbackPod) return;

            bool busy = MedPodBusy;
            // Play only on successful session start (not every frame or E press).
            // MedPod executes before this interactor in the original project.
            if (busy && !feedbackPodWasBusy &&
                feedbackPod.CurrentPhase == P2MedPodController.Phase.Opening &&
                !Locked && !TeamCollapsed)
            {
                P2Sfx.Play(P2Sfx.Kind.Focus, medPodSfxVolume);
            }
            feedbackPodWasBusy = busy;

            // Use the common HUD for both idle and resting hints. Restore the
            // original debug/phase HUD settings if suppression or the shared HUD is off.
            var hud = P2Hud.Instance;
            bool suppressHint = suppressLegacyMedPodPrompt &&
                                hud && hud.isActiveAndEnabled &&
                                feedbackPod.isActiveAndEnabled;
            feedbackPod.showDebugHint = feedbackPodOriginalDebugHint && !suppressHint;
            feedbackPod.showPhaseHud = feedbackPodOriginalPhaseHud && !suppressHint;
        }

        bool CanShowMedPodPrompt()
        {
            if (!medPod || !medPod.isActiveAndEnabled || !medPod.CanInteract ||
                !medPod.ScreenCollider || !playerCamera || !controller ||
                controller.IsInteracting || Locked || TeamCollapsed ||
                Cursor.lockState != CursorLockMode.Locked)
                return false;

            // Match P2MedPodController's original first-hit raycast rule.
            return Physics.Raycast(playerCamera.transform.position,
                                   playerCamera.transform.forward,
                                   out RaycastHit hit,
                                   medPodPromptDistance, medPodPromptLayers,
                                   QueryTriggerInteraction.Ignore) &&
                   hit.collider == medPod.ScreenCollider;
        }

        // Actual original manager targeting logic (confirmed in the user's v9
        // P2InteractionManager). Do not consume E here: the original manager owns it.
        bool TryGetLegacyPrompt(out string key, out string label)
        {
            key = "E";
            label = null;
            var manager = GetLegacyManager();

            if (!manager || !manager.isActiveAndEnabled ||
                manager.IsInFocusMode || !playerCamera || !controller ||
                controller.IsInteracting || Locked || TeamCollapsed ||
                Cursor.lockState != CursorLockMode.Locked)
                return false;

            if (!Physics.Raycast(playerCamera.transform.position,
                                 playerCamera.transform.forward,
                                 out RaycastHit hit, manager.maxRaycastDistance,
                                 manager.interactiveLayers,
                                 QueryTriggerInteraction.Ignore))
                return false;

            var target = hit.collider.GetComponentInParent<P2Interactable>();
            if (!target) return false;

            // Claim the HUD target even if unavailable: don't display an unrelated
            // object's prompt behind this original interaction collider.
            if (!target.isActiveAndEnabled || !target.focusViewPoint ||
                hit.distance > target.interactionDistance ||
                (!manager.allowEKey && !manager.allowMouseClick))
                return true;

            label = LegacyLabel(target);
            if (!target.IsAvailable(manager.Progress))
            {
                key = "잠김";  // A locked clue must not advertise available E use.
                return true;
            }

            key = manager.allowEKey ? "E" : "LMB";
            return true;
        }

        static string LegacyLabel(P2Interactable target)
        {
            string name = (target.displayName ?? "").Trim();
            switch (name.ToLowerInvariant())
            {
                case "flight blueprints": return "도면 읽기";
                case "whiteboard clues": return "화이트보드 확인";
                case "flight archive terminal": return "기록 확인";
                case "sit at command chair": return "착석";
            }
            return string.IsNullOrWhiteSpace(name) ? "상호작용" : name;
        }

        static bool ContainsTarget(P2Interactable[] list, P2Interactable target)
        {
            if (list == null) return false;
            foreach (var item in list)
                if (item && item == target) return true;
            return false;
        }

        static readonly string[] readingNames =
        {
            "blueprint", "whiteboard", "clue", "archive", "terminal", "document",
            "record", "manual", "monitor", "screen", "note", "read", "shelf", "paper",
            "도면", "화이트보드", "단서", "기록", "터미널", "문서", "매뉴얼",
            "모니터", "화면", "선반", "메모", "자료", "종이", "열람"
        };

        bool IsLegacyReadTarget(P2Interactable target)
        {
            if (!target || !target.isActiveAndEnabled ||
                ContainsTarget(excludedLegacyReadTargets, target)) return false;

            // Never apply the clue effect to a treatment pod.
            if (target.GetComponentInParent<P2MedPodController>() ||
                target.GetComponent<P2IncubatorTreatment>()) return false;

            if (ContainsTarget(extraLegacyReadTargets, target)) return true;

            // Actual uploaded scene: 3x Flight Blueprints, Whiteboard Clues,
            // Flight Archive Terminal. Sit at Command Chair is not a readable clue.
            if (target.GetComponent<P2WhiteboardInspect>()) return true;
            string name = (target.displayName ?? "").Trim().ToLowerInvariant();
            if (name.Contains("chair") || name.Contains("착석") ||
                name.Contains("의자") || name.Contains("incubator") ||
                name.Contains("medpod") || name.Contains("인큐베이터"))
                return false;

            foreach (string word in readingNames)
                if (name.Contains(word)) return true;
            return false;
        }

        void UpdateLegacyFeedback()
        {
            var manager = GetLegacyManager();
            if (hintManager != manager)
            {
                ReleaseLegacyFeedback();
                hintManager = manager;
                if (hintManager) originalManagerDebugHint = hintManager.showDebugHint;
            }

            // Only replace old prompts if the shared HUD exists.
            var hud = P2Hud.Instance;
            bool suppress = suppressLegacyInteractionPrompt && hud && hud.isActiveAndEnabled;
            if (hintManager)
                hintManager.showDebugHint = originalManagerDebugHint && !suppress;

            UpdateBlueprintGuidance(suppress && manager && manager.isActiveAndEnabled);

            // Observe the REAL accepted focus target, not a speculative ray or key press.
            // The original manager retains CurrentObject throughout its exit transition.
            bool reading = sharpenLegacyClues && manager && manager.isActiveAndEnabled &&
                           manager.IsInFocusMode && !MedPodBusy && !Locked && !TeamCollapsed &&
                           IsLegacyReadTarget(manager.CurrentObject);

            if (legacyReadFocusActive != reading)
            {
                legacyReadFocusActive = reading;
                // Same teammate effect used by P2ReadableView and P2ScreenSurface:
                // resolution 600, dither 0.15, color bits 7, affine 0.
                // Its Volume weight fades, so base PSX and infection volumes stay intact.
                P2ReadableView.ReadFocus.Set(reading);
            }
        }

        void UpdateBlueprintGuidance(bool suppress)
        {
            if (suppress == blueprintGuidanceSuppressed) return;
            if (suppress)
            {
                foreach (var desk in FindObjectsByType<P2Seq01BlueprintDesk>(FindObjectsInactive.Include))
                {
                    if (!desk.guidanceText) continue;
                    var go = desk.guidanceText.gameObject;
                    if (originalBlueprintGuidance.ContainsKey(go)) continue;
                    originalBlueprintGuidance.Add(go, go.activeSelf);
                    go.SetActive(false);
                }
            }
            else
            {
                foreach (var pair in originalBlueprintGuidance)
                    if (pair.Key) pair.Key.SetActive(pair.Value);
                originalBlueprintGuidance.Clear();
            }
            blueprintGuidanceSuppressed = suppress;
        }

        void ReleaseLegacyFeedback()
        {
            UpdateBlueprintGuidance(false);
            if (hintManager) hintManager.showDebugHint = originalManagerDebugHint;
            hintManager = null;
            if (legacyReadFocusActive)
            {
                legacyReadFocusActive = false;
                P2ReadableView.ReadFocus.Set(false);
            }
        }

        public void Flash(string message, float seconds = 2.5f) { if (P2Hud.Instance) P2Hud.Instance.Flash(message, seconds); }

        void Update()
        {
            UpdateMedPodFeedback();
            UpdateLegacyFeedback();
            UpdateInteractionInput();
            // Render prompt AFTER this frame's target/input processing.
            LateHud();
        }

        void UpdateInteractionInput()
        {
            if (!playerCamera || Locked || TeamCollapsed) return;
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (Current == null &&
                (TeamSystemBusy || MedPodBusy || Cursor.lockState != CursorLockMode.Locked ||
                 (controller && controller.IsInteracting)))
            {
                hoverFocus = null;
                hoverUse = null;
                return;
            }
            if (Current == null)
            {
                hoverFocus = null; hoverUse = null;
                var ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
                var hits = Physics.RaycastAll(ray, reach, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
                Collider blocker = null;
                foreach (var hit in hits)
                {
                    // 팀원 시스템 물건(P2Interactable)은 그쪽 매니저가 처리한다
                    if (hit.collider.GetComponentInParent<P2Interactable>() ||
                        hit.collider.GetComponentInParent<P2MedPodController>()) break;
                    var redirect = hit.collider.GetComponentInParent<P2FocusRedirect>();
                    var f = redirect ? redirect.target : hit.collider.GetComponentInParent<P2Focusable>();
                    // Wall screens belonging to a seat are reached via the seat.
                    if (f && !(f is P2Seat))
                    {
                        var seat = P2Seat.For(f);
                        if (seat) f = seat;
                    }
                    var u = f ? null : hit.collider.GetComponentInParent<P2Usable>();
                    if (f || u)
                    {
                        // 선반처럼 통째로 감싼 큰 충돌 상자 안에 있는 종이는 통과해서 고른다. 벽 너머는 막힌다
                        if (blocker && !blocker.bounds.Contains(hit.collider.bounds.center)) break;
                        // Prefer a smaller embedded clue (e.g. a post-it on a whiteboard).
                        if (f && !(f is P2Seat))
                        {
                            foreach (var h2 in hits)
                            {
                                if (h2.distance <= hit.distance) continue;
                                if (h2.collider.GetComponentInParent<P2Interactable>() ||
                                    h2.collider.GetComponentInParent<P2MedPodController>()) break;
                                var nested = h2.collider.GetComponentInParent<P2FocusRedirect>();
                                var f2 = nested ? nested.target : h2.collider.GetComponentInParent<P2Focusable>();
                                if (f2 && f2 != f && !(f2 is P2Seat) &&
                                    hit.collider.bounds.Contains(h2.collider.bounds.center) &&
                                    h2.collider.bounds.size.sqrMagnitude < hit.collider.bounds.size.sqrMagnitude * 0.1f)
                                {
                                    var seat = P2Seat.For(f2);
                                    f = seat ? seat : f2;
                                    break;
                                }
                            }
                        }
                        hoverFocus = f; hoverUse = u; break;
                    }
                    if (!blocker) blocker = hit.collider;
                    else break;
                }
                // 같은 프레임에 다른 시스템(팀원 매니저·의료 캡슐)이 먼저 조작을 가져갔으면 시작하지 않는다
                if (controller && controller.IsInteracting) return;
                bool use = (kb != null && kb.eKey.wasPressedThisFrame) ||
                           (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked);
                if (!use) return;
                if (hoverFocus) Enter(hoverFocus);
                else if (hoverUse && hoverUse.CanUse) { P2Sfx.Play(P2Sfx.Kind.Click, 0.6f); hoverUse.Use(this); }
            }
            else if (!exiting && kb != null && kb.escapeKey.wasPressedThisFrame) Exit();
        }

        float savedNear = 0.3f;

        public void Enter(P2Focusable f)
        {
            if (f == null || !playerCamera || Locked || TeamCollapsed) return;
            if (Current != null)
            {
                if (!(Current is P2Seat) || exiting || outer != null) return;
                // 의자 → 화면: 플레이어 원래 자리(savedLocal·near)는 그대로 두고 의자 시점에서 출발
                outer = Current; outer.SetFocused(false);
                baseFov = fromFov;
                fromPos = playerCamera.transform.position; fromRot = playerCamera.transform.rotation; fromFov = playerCamera.fieldOfView;
                Current = f; exiting = false; t = 0f;
                P2Sfx.Play(P2Sfx.Kind.Focus, 0.7f);
                f.SetFocused(true);
                return;
            }
            Current = f; exiting = false; t = 0f;
            fromPos = playerCamera.transform.position; fromRot = playerCamera.transform.rotation; fromFov = playerCamera.fieldOfView;
            // 2026-12-12 플레이 테스트: 작은 종이는 카메라 근접 잘림 거리보다 가까워서 안 보였음 (벽·바닥이 비침) → 보는 동안만 줄임
            savedNear = playerCamera.nearClipPlane; playerCamera.nearClipPlane = Mathf.Min(savedNear, 0.02f);
            savedLocalPos = playerCamera.transform.localPosition; savedLocalRot = playerCamera.transform.localRotation;
            if (controller) controller.SetInteractionMode(true);
            P2Sfx.Play(f is P2ReadableView ? P2Sfx.Kind.Paper : P2Sfx.Kind.Focus, 0.7f);
            f.SetFocused(true);
        }

        /// <summary>정훈 님 P2InfectionCollapse가 쓰러질 때 부름: 종이·화면 보기를 즉시 끝내고 카메라를 넘겨 준다 (12/13 겹침 정리)</summary>
        public void InterruptForCollapse(P2FirstPersonController owner)
        {
            if (Current == null || !playerCamera) return;
            Current.SetFocused(false);
            if (outer) { fromFov = baseFov; outer = null; }
            playerCamera.transform.localPosition = savedLocalPos;
            playerCamera.transform.localRotation = savedLocalRot;
            playerCamera.fieldOfView = fromFov;
            playerCamera.nearClipPlane = savedNear;
            Current = null; exiting = false; LastExitTime = Time.unscaledTime; t = 0f;
        }

        bool TeamCollapsed => controller && controller.CollapseActive;

        public void Exit()
        {
            if (Current == null || exiting) return;
            exiting = true;
            P2Sfx.Play(P2Sfx.Kind.Focus, 0.35f, 0.85f);   // 나갈 때도 낮게 한 번 (2026-12-18 리뷰)
            Current.SetFocused(false);
        }

        void LateUpdate()
        {
            if (Current == null || !playerCamera) return;
            t = Mathf.Clamp01(t + (exiting ? -1f : 1f) * Time.unscaledDeltaTime / Mathf.Max(0.01f, blendTime));
            float k = t * t * (3f - 2f * t);
            Current.GetFocusPose(out var toPos, out var toRot);
            var parent = playerCamera.transform.parent;
            if (exiting && outer)
            {
                outer.GetFocusPose(out fromPos, out fromRot);   // 화면 → 의자 시점으로
                if (t <= 0f)
                {
                    playerCamera.transform.SetPositionAndRotation(fromPos, fromRot);
                    playerCamera.fieldOfView = fromFov;
                    Current = outer; outer = null; exiting = false; t = 1f; fromFov = baseFov;
                    Current.SetFocused(true);
                    return;
                }
            }
            else if (exiting && parent)
            {
                fromPos = parent.TransformPoint(savedLocalPos);   // 지금 플레이어 시점으로 되돌아간다
                fromRot = parent.rotation * savedLocalRot;
            }
            playerCamera.transform.position = Vector3.Lerp(fromPos, toPos, k);
            playerCamera.transform.rotation = Quaternion.Slerp(fromRot, toRot, k);
            playerCamera.fieldOfView = Mathf.Lerp(fromFov, Current.FocusFov, k);
            if (exiting && t <= 0f)
            {
                playerCamera.transform.localPosition = savedLocalPos;
                playerCamera.transform.localRotation = savedLocalRot;
                playerCamera.fieldOfView = fromFov;
                playerCamera.nearClipPlane = savedNear;
                Current = null; exiting = false; LastExitTime = Time.unscaledTime;
                if (controller && !Locked) controller.SetInteractionMode(false);
            }
        }

        void LateHud()
        {
            var hud = P2Hud.Instance; if (!hud) return;
            if (Locked || TeamCollapsed) { hud.SetPrompt(null, null); hud.SetCrosshair(false); hud.SetHint(""); return; }
            if (Current == null && MedPodBusy)
            {
                hud.SetPrompt(null, null);
                hud.SetCrosshair(false);
                hud.SetHint(medPod.CurrentPhase == P2MedPodController.Phase.Resting ? "ESC 나가기" : "");
                return;
            }
            if (Current == null && TeamSystemBusy)
            {
                hud.SetPrompt(null, null);
                hud.SetCrosshair(false);
                var manager = GetLegacyManager();
                var current = manager ? manager.CurrentObject : null;
                hud.SetHint(current && current.GetComponent<P2Seq01BlueprintDesk>() ?
                    "←→ 넘기기|ESC 나가기" : "ESC 나가기");
                return;
            }
            if (Current == null)
            {
                bool free = playerCamera && Cursor.lockState == CursorLockMode.Locked &&
                            (!controller || !controller.IsInteracting);
                hud.SetCrosshair(free);
                string key = "E";
                string p = null;

                if (free)
                {
                    // Priority: medpod, original manager, then the teammate's own
                    // P2Focusable/P2Usable. None of these UI paths consume input.
                    if (CanShowMedPodPrompt())
                        p = medPodPrompt;
                    else if (TryGetLegacyPrompt(out string legacyKey, out string legacyLabel))
                    {
                        key = legacyKey;
                        p = legacyLabel;
                    }
                    else
                        p = hoverFocus ? hoverFocus.Prompt :
                            hoverUse && hoverUse.CanUse ? hoverUse.Prompt : null;
                }
                hud.SetPrompt(key, p);
                hud.SetHint(free ? hintOverride : "");
            }
            else if (Current is P2Seat seat && !exiting)
            {
                hud.SetCrosshair(false);
                hud.SetPrompt("E", seat.SelectedLabel);
                hud.SetHint(seat.FocusHint);
            }
            else
            {
                hud.SetCrosshair(false); hud.SetPrompt(null, null);
                hud.SetHint(exiting ? "" : Current.FocusHint ?? (Current.WantsKeyboard ? "ENTER 입력|ESC 나가기" : "ESC 나가기"));
            }
        }

        /// <summary>평소 화면 아래 안내 (P2GameFlow가 조작 설명을 띄울 때 씀)</summary>
        public string hintOverride = "";
    }
}
