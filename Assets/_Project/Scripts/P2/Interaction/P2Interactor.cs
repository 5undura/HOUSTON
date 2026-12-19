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
    /// P2Interactable·P2MedPodController가 붙은 물건은 고르지 않고, 그쪽이 집중 모드인 동안엔 아무것도 하지 않는다.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // 감염 카메라 효과(P2CameraEffects)가 카메라를 흔든 뒤에 덮어쓴다
    public sealed class P2Interactor : MonoBehaviour, IP2CollapseInterruptible
    {
        public Camera playerCamera;
        public P2FirstPersonController controller;
        [Tooltip("고를 수 있는 거리 (m)")] public float reach = 2.8f;
        [Tooltip("카메라 이동 시간 (초)")] public float blendTime = 0.45f;

        public P2Focusable Current { get; private set; }
        public bool Locked { get; set; }          // 의식을 잃었을 때 등
        P2Focusable hoverFocus; P2Usable hoverUse;
        float t; bool exiting;
        Vector3 fromPos; Quaternion fromRot; float fromFov;
        Vector3 savedLocalPos; Quaternion savedLocalRot;

        public bool IsFocused => Current != null;
        P2InteractionManager teamManager; bool teamSearched;
        /// <summary>팀원 상호작용 시스템이 화면·물건을 보고 있는 중</summary>
        public bool TeamSystemBusy
        {
            get
            {
                if (!teamSearched) { teamManager = FindAnyObjectByType<P2InteractionManager>(); teamSearched = true; }
                return teamManager && teamManager.isActiveAndEnabled && teamManager.IsInFocusMode;
            }
        }
        public bool IsWorking => Current is P2ScreenSurface && !exiting;

        void Reset()
        {
            playerCamera = GetComponentInChildren<Camera>(true);
            controller = GetComponent<P2FirstPersonController>();
        }

        public void Flash(string message, float seconds = 2.5f) { if (P2Hud.Instance) P2Hud.Instance.Flash(message, seconds); }

        void Update()
        {
            LateHud();
            if (!playerCamera || Locked || TeamCollapsed) return;
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (Current == null && TeamSystemBusy) { hoverFocus = null; hoverUse = null; return; }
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
                    var u = f ? null : hit.collider.GetComponentInParent<P2Usable>();
                    if (f || u)
                    {
                        // 선반처럼 통째로 감싼 큰 충돌 상자 안에 있는 종이는 통과해서 고른다. 벽 너머는 막힌다
                        if (blocker && !blocker.bounds.Contains(hit.collider.bounds.center)) break;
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
            if (Current != null || f == null) return;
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
            playerCamera.transform.localPosition = savedLocalPos;
            playerCamera.transform.localRotation = savedLocalRot;
            playerCamera.fieldOfView = fromFov;
            playerCamera.nearClipPlane = savedNear;
            Current = null; exiting = false; t = 0f;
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
            if (exiting && parent)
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
                Current = null; exiting = false;
                if (controller && !Locked) controller.SetInteractionMode(false);
            }
        }

        void LateHud()
        {
            var hud = P2Hud.Instance; if (!hud) return;
            if (Locked || TeamCollapsed) { hud.SetPrompt(null, null); hud.SetCrosshair(false); hud.SetHint(""); return; }
            if (Current == null && TeamSystemBusy) { hud.SetPrompt(null, null); hud.SetCrosshair(false); hud.SetHint(TeamFocusHint()); return; }
            QuietTeamUi();
            if (Current == null && medPod && medPod.IsBusy)
            {
                var ph = medPod.CurrentPhase;
                hud.SetPrompt(null, null); hud.SetCrosshair(false);
                hud.SetHint(ph == P2MedPodController.Phase.Resting ? "ESC 나가기" : "");
                return;
            }
            if (Current == null)
            {
                hud.SetCrosshair(true);
                string p = hoverFocus ? hoverFocus.Prompt : hoverUse && hoverUse.CanUse ? hoverUse.Prompt : TeamNearbyPrompt();
                hud.SetPrompt("E", p);
                hud.SetHint(hintOverride);
            }
            else
            {
                hud.SetCrosshair(false); hud.SetPrompt(null, null);
                hud.SetHint(exiting ? "" : Current.FocusHint ?? (Current.WantsKeyboard ? "ENTER 입력|ESC 나가기" : "ESC 나가기"));
            }
        }

        // 2026-12-19 사용자: 상호작용 안내를 전부 같은 모양(키캡 + 한 단어)으로.
        // 팀원 시스템(P2InteractionManager)의 회색 "[LMB / E] Vessel Plans" 글자와 도면 책상의 영어 안내는 끄고 우리 HUD로 보여 준다 (팀원 파일은 안 고침).
        static readonly System.Reflection.FieldInfo NearbyField =
            typeof(P2InteractionManager).GetField("nearbyObject", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        P2InteractionProgress teamProgress; bool teamQuieted; P2MedPodController medPod;
        static readonly System.Reflection.FieldInfo PodVisibleField =
            typeof(P2MedPodController).GetField("targetVisible", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        void QuietTeamUi()
        {
            if (teamQuieted) return;
            if (!TeamManagerFound) { teamQuieted = true; medPod = FindAnyObjectByType<P2MedPodController>(); if (medPod) { medPod.showDebugHint = false; medPod.showPhaseHud = false; } return; }
            teamQuieted = true;
            teamManager.showDebugHint = false;
            medPod = FindAnyObjectByType<P2MedPodController>();
            if (medPod) { medPod.showDebugHint = false; medPod.showPhaseHud = false; }
            foreach (var d in FindObjectsByType<P2Seq01BlueprintDesk>(FindObjectsInactive.Include))
                if (d.guidanceText) d.guidanceText.gameObject.SetActive(false);
            teamProgress = FindAnyObjectByType<P2InteractionProgress>();
        }

        bool TeamManagerFound { get { _ = TeamSystemBusy; return teamManager; } }

        string TeamNearbyPrompt()
        {
            QuietTeamUi();
            if (medPod && medPod.isActiveAndEnabled && medPod.CanInteract && PodVisibleField != null && (bool)PodVisibleField.GetValue(medPod)) return "캡슐에 눕기";
            if (!teamManager || !teamManager.isActiveAndEnabled || NearbyField == null) return null;
            var near = NearbyField.GetValue(teamManager) as P2Interactable;
            if (!near || !near.IsAvailable(teamProgress)) return null;
            return near.GetComponent<P2Seq01BlueprintDesk>() ? "도면 보기" : "보기";
        }

        string TeamFocusHint()
        {
            QuietTeamUi();
            var cur = teamManager ? teamManager.CurrentObject : null;
            return cur && cur.GetComponent<P2Seq01BlueprintDesk>() ? "←→ 넘기기|ESC 나가기" : "ESC 나가기";
        }

        /// <summary>평소 화면 아래 안내 (P2GameFlow가 조작 설명을 띄울 때 씀)</summary>
        public string hintOverride = "";
    }
}
