using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace Houston.P1
{
    [DisallowMultipleComponent]
    public sealed class P1Mission : MonoBehaviour
    {
        [Header("SEQ 01 handoff")]
        [SerializeField] private P1LocationConfirm location;
        [SerializeField] private P1MissionProfile profile;
        [SerializeField] private P1Scenario scenario = new P1Scenario();
        [Header("Navigation")]
        [SerializeField] private TMP_Text positionText;
        [SerializeField] private TMP_Text flightText;
        [SerializeField] private Renderer flightLamp;
        [Header("System PC and repair panel")]
        [SerializeField] private TMP_InputField codeInput;
        [SerializeField] private TMP_Text systemText;
        [SerializeField] private TMP_Text repairText;
        [SerializeField] private Renderer repairLamp;
        [SerializeField] private TMP_Text sampleText;
        [SerializeField] private TMP_Text feedbackText;
        [Header("Optional ending cues")]
        [SerializeField] private UnityEvent onReturned = new UnityEvent();
        [SerializeField] private UnityEvent onOverload = new UnityEvent();
        [SerializeField] private UnityEvent onContactLost = new UnityEvent();

        public P1MissionState State { get; private set; }
        public event Action Changed;
        private MaterialPropertyBlock lampProperties;
        private int selectedWire;
        private P1Ending shownEnding;
        private string pcPage = "STATUS";
        private P1NotionFlight input;

        private void Awake()
        {
            if (profile != null) scenario = profile.settings;
            State = new P1MissionState(scenario);
            lampProperties = new MaterialPropertyBlock();
        }

        private void OnEnable()
        {
            if (codeInput != null) codeInput.onSubmit.AddListener(SubmitText);
        }

        private void Start()
        {
            if (location == null)
                Debug.LogError("[HOUSTON P1] Assign the working SEQ 01 Location Confirm to P1Mission.", this);
            Refresh();
        }

        private void OnDisable()
        {
            State?.ReleaseGo();
            if (codeInput != null) codeInput.onSubmit.RemoveListener(SubmitText);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && State != null && State.GoHeld) StopGo();
        }

        public void StopGo()
        {
            State.ReleaseGo();
            Refresh();
        }

        private void Update()
        {
            if (State.GoHeld)
            {
                if (!input) input = GetComponent<P1NotionFlight>();
                if (HoustonPauseMenu.Paused || !input || !input.HoldingGo) StopGo();
            }
            if (HoustonPauseMenu.Paused) return;
            // The old event is private. Observing its public result also handles a late-enabled mission.
            if (State.Stage == P1Stage.Location && location != null && location.HasConfirmedPosition)
            {
                State.Begin(location.ConfirmedSector);
                Refresh();
            }
            else if (State.Tick(Time.unscaledDeltaTime)) Refresh();
        }

        // Notion SEQ02: the four arrow buttons turn the nose, MOVE flies forward.
        public void MoveNorth() => Turn(P1Direction.North);
        public void MoveEast() => Turn(P1Direction.East);
        public void MoveSouth() => Turn(P1Direction.South);
        public void MoveWest() => Turn(P1Direction.West);
        private void Turn(P1Direction direction) => Run(() => State.Turn(direction));
        public void Thrust() => Run(State.Thrust);
        public void AdvanceScan(bool holding, float seconds)
        {
            if (State.AdvanceScan(holding, seconds)) Refresh();
        }
        internal void DeleteSitePhoto() => Run(State.DeleteSitePhoto);

        public void ReadError()
        {
            pcPage = "FAULT";
            Run(State.ReadError);
        }

        public void CheckStatus()
        {
            pcPage = "STATUS";
            Refresh();
        }

        public void ScanPlanet() => Run(State.Scan);
        public void RestartSystem() => Run(State.Restart);
        public void CommitPower() => Run(State.CommitPower);
        public void ConfirmUplink() => Run(State.ConfirmUplink);
        public void ReportControlLost() => Run(State.ReportContactLost);
        // 확정안 SEQ08: P2가 음성으로 승인을 알려 주면 누른다 → 자동 귀환
        public void ConfirmControlApproval() => Run(State.ConfirmControlApproval);
        internal void RecordSitePhoto() => Run(State.RecordSitePhoto);

        public void SubmitCode()
        {
            if (codeInput == null)
            {
                Debug.LogWarning("[HOUSTON P1] Assign the PC code input.", this);
                return;
            }
            SubmitText(codeInput.text);
        }

        private void SubmitText(string value)
        {
            if (State.Stage == P1Stage.Ending) return;
            State.SubmitCode(value);
            if (codeInput != null) codeInput.SetTextWithoutNotify("");
            Refresh();
        }

        // String argument permits both digit keys and the planet report letters/hyphen.
        public void TypeKey(string key)
        {
            if (codeInput != null && codeInput.interactable && !string.IsNullOrEmpty(key))
                codeInput.text += key;
        }

        public void ClearInput()
        {
            if (codeInput != null) codeInput.SetTextWithoutNotify("");
        }

        // Physical labels and UnityEvent arguments are 1-based.
        public void SelectWire(int number)
        {
            if (number < 1 || number > P1MissionState.WireCount) return;
            selectedWire = number - 1;
            Refresh();
        }

        public void CutWire() => Run(() => State.OperateWire(selectedWire, 0));
        public void ConnectTerminal(int number) => Run(() => State.OperateWire(selectedWire, number));
        public void PressPanelPower() => Run(State.PressPanelPower);
        public void TurnSystemKnob() => Run(State.TurnSystemKnob);
        public void ToggleSwitch(int number) => Run(() => State.ToggleSwitch(number - 1));
        public void ReplaceFuse(int number) => Run(() => State.ReplaceFuse(number - 1));
        public void TurnKnob(int number)
        {
            if (number < 1 || number > 3) return;
            if (State.AYeon && State.Outage) Run(() => State.TurnKnob(number - 1));
            else StepSlider(number);
        }

        public void StepSlider(int number)
        {
            if (number < 1 || number > 4) return;
            int i = number - 1;
            if (State.AYeon && State.Outage)
            {
                // 드래그가 아닌 버튼 이벤트에서는 한 칸씩 순환한다.
                Run(() => State.SetLoad(i, (State.Slider(i) + 1) % (P1MissionState.MaxLoad + 1)));
                return;
            }
            Run(() => State.SetLoad(i, State.Slider(i) + (State.Switch(1) ? 1 : -1)));
        }

        internal void SetSlider(int number, float level) =>
            Run(() => State.SetLoad(number - 1, Mathf.RoundToInt(level)));

        private void Run(Action action)
        {
            if (State.Stage == P1Stage.Ending) return;
            action();
            Refresh();
        }

        private static void Label(TMP_Text text, string value)
        {
            if (text != null) text.text = value;
        }

        private void Refresh()
        {
            // SEQ 01 owns the original coordinate display until confirmation.
            if (State.Stage != P1Stage.Location)
                Label(positionText, $"SECTOR {State.Position}\n{State.Coordinates}");
            Label(flightText, $"{State.FlightStatus}\nRADAR: {State.Radar()}");
            if (flightLamp != null)
            {
                Color color = State.Outage ? Color.red : State.Moving ? Color.yellow : State.InFlight ? Color.green : Color.red;
                PaintLamp(flightLamp, color);
            }
            if (repairLamp != null)
                PaintLamp(repairLamp, State.Stage != P1Stage.Diagnosis ? Color.green :
                    State.PanelPowered ? new Color(1f, .48f, .04f) : Color.red);
            string title = State.Stage == P1Stage.Ending ? $"ENDING {(int)State.Ending:00}" :
                $"SEQ {State.SeqNumber:00} / {State.Stage}";
            string sync = State.SyncArmed ? (State.SyncCount > 0 ? $"SYNC {State.SyncCount}" : "GO - RESTART") : "";
            string system = pcPage == "FAULT" ? $"FAULT: {State.Fault}" :
                $"FLIGHT: {State.FlightStatus}\nACTIVE FAULT: {State.Fault}";
            if (State.Stage == P1Stage.Emergency)
                system += $"\nTOTAL {State.Total} / 20   VIOLATIONS {State.Overloads}/{P1MissionState.MaxOverloads}" +
                    $"\nLIFE {State.Slider(0)}  NAV {State.Slider(1)}  COMM {State.Slider(2)}  ENG {State.Slider(3)}";
            Label(systemText, $"{title}\n{system}\n{State.Prompt} {sync}\n{State.Message}");
            Label(sampleText, State.SurveyLog);
            Label(feedbackText, State.Message);
            Label(repairText, RepairReadout());
            if (codeInput != null)
            {
                codeInput.interactable = (State.AYeon ? State.NeedsCode : State.Stage == P1Stage.Diagnosis) || State.Stage == P1Stage.Emergency;
                if (State.AYeon && !codeInput.interactable) ClearInput();
            }
            Changed?.Invoke();
            if (State.Ending == P1Ending.None && State.AYeon) shownEnding = P1Ending.None;
            if (State.Ending == P1Ending.None || State.Ending == shownEnding) return;
            shownEnding = State.Ending;
            switch (shownEnding)
            {
                case P1Ending.Returned: onReturned.Invoke(); break;
                case P1Ending.Overload: onOverload.Invoke(); break;
                case P1Ending.ContactLost: onContactLost.Invoke(); break;
            }
        }

        private string RepairReadout()
        {
            string wires = State.Stage == P1Stage.Diagnosis ?
                (State.PanelPowered ? "PANEL R-3  POWER ON\n" : "PANEL R-3  POWER OFF\n") : "PANEL R-3  OK\n";
            for (int i = 0; i < P1MissionState.WireCount; i++)
            {
                int terminal = State.Wire(i);
                wires += $"{(selectedWire == i ? ">" : " ")}{P1MissionState.WireNames[i]}: " +
                    (terminal == 0 ? "LOOSE" : terminal.ToString()) + "\n";
            }
            return $"{wires}SW2 {Bit(1)}   SW3 {Bit(2)}\n" +
                $"SLIDE: {State.Slider(0)} {State.Slider(1)} {State.Slider(2)} {State.Slider(3)}";
        }

        private string Bit(int i) => State.Switch(i) ? "ON" : "OFF";

        private void PaintLamp(Renderer lamp, Color color)
        {
            lamp.GetPropertyBlock(lampProperties);
            lampProperties.SetColor("_BaseColor", color);
            lampProperties.SetColor("_Color", color);
            lamp.SetPropertyBlock(lampProperties);
        }
    }
}
