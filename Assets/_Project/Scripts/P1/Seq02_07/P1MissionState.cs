using System;
using System.Collections.Generic;

namespace Houston.P1
{
    public enum P1Stage { Location = 1, Diagnosis, FlightToA, SurveyA, CourseCorrection, SurveyB, Emergency, Ending }
    public enum P1Direction { North, East, South, West }
    public enum P1Ending { None, Returned, Overload, ContactLost }

    public sealed class P1MissionState
    {
        public const int MaxOverloads = 3;
        public const int MaxLoad = 10;
        public static readonly string[] WireNames = { "RED", "BLUE", "YELLOW", "ORANGE", "WHITE", "BLACK" };
        public static readonly string[] BusNames = { "LIFE", "NAV", "COMM", "ENG" };
        // P2's 2051 chart in display order, top row y=8. The pilot observes one shifted rock.
        private static readonly string[] Belt = {
            ".#...#.G", "#...#.#.", "#.#...#.", "...#..#.", "..#.###.", ".######.", ".....##.", "S......."
        };
        private static readonly string[] PlotFields = { "PLANET ID", "ALTITUDE KM", "BURN SEC", "BEARING DEG" };
        private readonly P1Scenario scenario;
        private readonly int[] wires = { 4, 1, 2, 0, 0, 0 };
        // Notion SEQ02 (manual R-3): power button, then blue 3 / yellow 1 / red 2 / orange 5.
        private static readonly int[] WireTarget = { 2, 3, 1, 5 };
        public const int WireCount = 4, TerminalCount = 5;
        // Notion SEQ04: outage on the way to planet A, knob 300 then 180 degrees.
        public const int KnobStep1 = 300, KnobStep2 = 180;
        private int knobAngle, knobStage;
        private bool outageTriggered;
        private readonly bool[] switches = { true, false, false };
        private readonly bool[] fuses = { true, true };
        private readonly int[] loads = new int[4];
        private int beltX = 1, beltY = 1, col, row, pendingX, pendingY;
        private int repairSteps, plotStep;
        private string sector = "--";
        private float remaining, elapsed;
        private bool restoredA;

        public P1MissionState(P1Scenario scenario = null)
        {
            this.scenario = scenario ?? new P1Scenario();
        }

        public P1Stage Stage { get; private set; } = P1Stage.Location;
        public P1Ending Ending { get; private set; }
        public string Message { get; private set; } = "WAITING FOR POSITION FIX";
        public bool ErrorRead { get; private set; }
        public bool Authorized { get; private set; }
        public bool PanelPowered { get; private set; }
        public bool Outage { get; private set; }
        public int SystemKnobAngle => knobAngle;
        public bool KnobStepOneDone => knobStage == 1;
        public bool Scanned { get; private set; }
        public bool HasPhoto { get; private set; }
        public bool LoggedA { get; private set; }
        public bool LoggedB { get; private set; }
        public bool SyncArmed { get; private set; }
        public bool Committed { get; private set; }
        public int Overloads { get; private set; }
        public bool Moving => remaining > 0;
        public bool InFlight => Stage == P1Stage.FlightToA || Stage == P1Stage.CourseCorrection;
        public bool InSurvey => Stage == P1Stage.SurveyA || Stage == P1Stage.SurveyB;
        public bool PowerLost => scenario.outageAfterFirstScan && Stage == P1Stage.SurveyA && LoggedA && !restoredA;
        public int SyncCount => Math.Max(0, (int)Math.Ceiling(scenario.countdownSeconds - elapsed));
        public string Position => Stage == P1Stage.FlightToA ? $"{sector} / BELT ({beltX},{beltY})" : sector;
        public string FlightStatus => Outage ? "POWER CUT" : Moving ? "MOVING" : InFlight ? "READY" : "LOCKED";
        public string Fault => Stage == P1Stage.Diagnosis ? "SEE PANEL R-3" : Outage ? "SX6543" : PowerLost ? "POWER LOST" :
            Stage == P1Stage.Emergency ? "PWR-07 / PR-20" : "--";
        public string Lamp => scenario.redFaultLamp ? "RED" : "AMBER";
        public string SurveyLog => (LoggedA ? "A: " + scenario.ke442b.Reading : "A: --") + "\n" +
            (LoggedB ? $"B: {scenario.PlanetB.Reading} / {scenario.approachKms} km/s" : "B: --");
        public string Prompt
        {
            get
            {
                if (Outage) return KnobStepOneDone ? "KNOB STEP 2 - RESTART TO CONFIRM" : "KNOB STEP 1 - RESTART TO CONFIRM";
                if (Stage == P1Stage.SurveyA && LoggedA && !PowerLost) return "HABITABILITY A-D (1-4)";
                if (Stage == P1Stage.SurveyB) return PlotFields[plotStep];
                if (Stage == P1Stage.Emergency) return Committed ? "CONFIRM P2 LEVER READY" : "COMMIT LOADS";
                return "";
            }
        }
        public int Wire(int i) => wires[i];
        public bool Switch(int i) => switches[i];
        public int Knob(int i) => loads[i]; // fine adjustment of the same bus as its slider
        public int Slider(int i) => loads[i];
        public bool Fuse(int i) => fuses[i];
        private int FaultFuse => scenario.redFaultLamp ? 0 : 1;
        private bool WiringDone { get { for (int i = 0; i < WireCount; i++) if (wires[i] != WireTarget[i]) return false; return true; } }
        public bool CircuitReady => PanelPowered && WiringDone;
        public int Total => loads[0] + loads[1] + loads[2] + loads[3];
        public bool PowerReady => Total == 20 && loads[0] >= 6 && loads[3] == 6 &&
            loads[2] >= 3 && loads[1] >= loads[2] + 2;

        public void Begin(string confirmedSector)
        {
            if (Stage != P1Stage.Location || string.IsNullOrWhiteSpace(confirmedSector)) return;
            sector = confirmedSector;
            Stage = P1Stage.Diagnosis;
            Message = "FLIGHT CONTROLS OFFLINE - SEE PANEL R-3";
        }

        public void ReadError()
        {
            if (Stage == P1Stage.Ending) return;
            ErrorRead = Fault != "--";
            Message = ErrorRead ? $"FAULT {Fault} - REPORT TO CONTROL" : "NO ACTIVE FAULT";
        }

        public void SubmitCode(string input)
        {
            string value = (input ?? "").Trim().ToUpperInvariant();
            switch (Stage)
            {
                case P1Stage.Diagnosis:
                    if (!ErrorRead) { Message = "READ FAULT FIRST"; return; }
                    if (value != "3" && value != "R3" && value != "R-3") { Message = "MANUAL ID REJECTED"; return; }
                    Authorized = true;
                    Message = "NAV BUS MAINTENANCE ENABLED";
                    break;
                case P1Stage.SurveyA:
                case P1Stage.SurveyB:
                    if (!HasPhoto || !Scanned) { Message = "PHOTO AND SCAN REQUIRED"; return; }
                    if (PowerLost) { Message = "POWER LOST - DIAGNOSE AND RESTART"; return; }
                    if (Stage == P1Stage.SurveyA)
                    {
                        int grade = scenario.ke442b.Grade;
                        if (value != grade.ToString() && value != ((char)('A' + grade - 1)).ToString())
                        { Message = "GRADE REJECTED"; return; }
                        Stage = P1Stage.CourseCorrection;
                        SetSector(4, scenario.driftToD5InsteadOfD4 ? 5 : 4);
                        Message = "DRIFT - CHECK DEBRIS AND REQUEST REVISED ROUTE";
                        Scanned = HasPhoto = false;
                    }
                    else SubmitPlot(value);
                    break;
                case P1Stage.Emergency:
                    if (value.Length != 0) { Message = "CLEAR INPUT - USE COMMIT / UPLINK"; return; }
                    if (Committed) ConfirmUplink(); else CommitPower();
                    break;
            }
        }

        private void SubmitPlot(string value)
        {
            bool accepted;
            switch (plotStep)
            {
                case 0:
                    string suffix = scenario.visitKe447d ? "D" : "C";
                    accepted = value == "KE-447" + suffix || value == "447" + suffix ||
                        value == (scenario.visitKe447d ? "4474" : "4473");
                    break;
                case 1: accepted = value == scenario.Altitude.ToString(); break;
                case 2: accepted = value == scenario.Burn.ToString(); break;
                default: accepted = value == "225"; break; // F-5 to Earth at B-1
            }
            if (!accepted) { Message = PlotFields[plotStep] + " REJECTED"; return; }
            if (plotStep < PlotFields.Length - 1) { plotStep++; Message = "ENTER " + PlotFields[plotStep]; return; }
            Stage = P1Stage.Emergency;
            ErrorRead = false;
            loads[0] = scenario.initialLife; loads[1] = scenario.initialNav;
            loads[2] = scenario.initialComm; loads[3] = 6;
            Message = "RETURN BURN ACTIVE - READ POWER FAULT";
        }

        public void PressPanelPower()
        {
            if (Stage != P1Stage.Diagnosis) { Message = "PANEL R-3 POWER ON"; return; }
            if (PanelPowered) { Message = "PANEL R-3 ALREADY POWERED"; return; }
            PanelPowered = true;
            Message = "PANEL R-3 POWERED - REWIRE PER MANUAL";
        }

        public void OperateWire(int i, int terminal)
        {
            if (Stage != P1Stage.Diagnosis) { Message = "WIRING LOCKED"; return; }
            if (!PanelPowered) { Message = "PANEL R-3 UNPOWERED"; return; }
            if (i < 0 || i >= WireCount || terminal < 0 || terminal > TerminalCount)
            { Message = "INVALID TERMINAL"; return; }
            if (wires[i] == terminal) { Message = "WIRING UNCHANGED"; return; }
            // A terminal holds one wire; the wire already on it comes loose.
            for (int k = 0; k < WireCount; k++) if (k != i && terminal != 0 && wires[k] == terminal) wires[k] = 0;
            wires[i] = terminal;
            repairSteps++;
            Message = terminal == 0 ? $"{WireNames[i]} DISCONNECTED" : $"{WireNames[i]} -> {terminal}";
            if (WiringDone)
            {
                Stage = P1Stage.FlightToA;
                Message = "NAV BUS RESTORED - FLIGHT CONTROLS ONLINE";
            }
        }

        // SEQ04 knob on the system PC. Each click turns it 30 degrees clockwise.
        public void TurnSystemKnob()
        {
            knobAngle = (knobAngle + 30) % 360;
            Message = Outage ? $"KNOB {knobAngle:000}" : "KNOB " + knobAngle.ToString("000");
        }

        private void ConfirmKnob()
        {
            int want = knobStage == 0 ? KnobStep1 : KnobStep2;
            if (knobAngle != want)
            {
                knobStage = 0;
                Message = "SX6543 - SEQUENCE REJECTED, START OVER";
                return;
            }
            if (knobStage == 0) { knobStage = 1; Message = "STEP 1 ACCEPTED"; return; }
            Outage = false;
            knobStage = 0;
            Message = "MAIN POWER RESTORED - RESUME COURSE";
        }

        public void ToggleSwitch(int i)
        {
            if (i < 0 || i >= switches.Length) return;
            if (Stage == P1Stage.Diagnosis && Authorized)
            {
                if (i == 0 && !switches[0] && (!WiringDone || !fuses[FaultFuse]))
                { Message = "SERVICE INCOMPLETE - MAIN HELD OFF"; return; }
            }
            else if (Stage != P1Stage.Emergency || !ErrorRead || Committed || i != 1)
            { Message = "SWITCH LOCKED"; return; }
            switches[i] = !switches[i];
            Message = i == 1 && Stage == P1Stage.Emergency ? (switches[i] ? "LOAD ADJUST: UP" : "LOAD ADJUST: DOWN") :
                $"SWITCH {i + 1}: {(switches[i] ? "ON" : "OFF")}";
        }

        public void ReplaceFuse(int i)
        {
            if (Stage != P1Stage.Diagnosis || !Authorized || switches[0] || !WiringDone)
            { Message = "ISOLATE BUS AND COMPLETE WIRING FIRST"; return; }
            if (i != FaultFuse) { Message = "CHECK FAULT LAMP"; return; }
            fuses[i] = true;
            Message = $"F{i + 1} READY";
        }

        public void SetLoad(int bus, int level)
        {
            if (Stage != P1Stage.Emergency || !ErrorRead || Committed)
            { Message = "POWER ADJUSTMENT LOCKED"; return; }
            if (bus < 0 || bus >= loads.Length || level < 0 || level > MaxLoad || level == loads[bus]) return;
            if (bus == 3 || (Total > 20 && level > loads[bus]))
            {
                Overloads++;
                if (Overloads == MaxOverloads) Finish(P1Ending.Overload, "02 - POWER BUS TRIPPED / SHIP LOST");
                else Message = $"PR-20 VIOLATION {Overloads}/3 - " +
                    (bus == 3 ? "ENGINE LOCKED DURING BURN" : "REDUCE LOAD FIRST");
                return;
            }
            loads[bus] = level;
            Message = $"{BusNames[bus]} LOAD {level}";
        }

        public void CommitPower()
        {
            if (Stage != P1Stage.Emergency || Committed) return;
            if (!ErrorRead || !PowerReady) { Message = "COMMIT REJECTED - CHECK BUS MODEL"; return; }
            Committed = true;
            Message = "COMMITTED - CONFIRM UPLINK WHEN CONTROL IS READY";
        }

        public void ConfirmUplink()
        {
            if (Stage != P1Stage.Emergency || !Committed || SyncArmed) return;
            elapsed = 0;
            SyncArmed = true;
            Message = "COUNT WITH CONTROL - RESTART ON GO";
        }

        public void Restart()
        {
            if (Outage) ConfirmKnob();
            else if (Stage == P1Stage.Diagnosis) Message = "SEE PANEL R-3";
            else if (PowerLost)
            {
                if (!ErrorRead) { Message = "READ POWER FAULT FIRST"; return; }
                restoredA = true;
                ErrorRead = false;
                Message = "POWER RESTORED - REPORT SURVEY";
            }
            else if (Stage == P1Stage.Emergency)
            {
                if (!SyncArmed) { Message = "COMMIT LOADS AND CONFIRM UPLINK"; return; }
                if (elapsed < scenario.countdownSeconds) { SyncArmed = false; Message = "EARLY - CONFIRM UPLINK AGAIN"; return; }
                SetSector(2, 1);
                Finish(P1Ending.Returned, "01 - RETURNED TO EARTH");
            }
        }

        public void ReportContactLost()
        {
            if (Stage != P1Stage.Location && Stage != P1Stage.Ending &&
                (!scenario.restrictContactLossToFinalBurn || Stage == P1Stage.Emergency))
                Finish(P1Ending.ContactLost, "03 - CONTROL SIGNAL LOST");
            else if (Stage != P1Stage.Ending) Message = "CONTACT LOSS REPORT UNAVAILABLE";
        }

        private void Finish(P1Ending ending, string message)
        {
            Ending = ending;
            Stage = P1Stage.Ending;
            SyncArmed = false;
            remaining = 0;
            Message = message;
        }

        private void SetSector(int column, int number)
        {
            col = column; row = number;
            sector = $"{(char)('A' + col - 1)}-{row}";
        }

        private bool Blocked(int x, int y)
        {
            if (x < 1 || y < 1 || x > 8 || y > 8) return true;
            if (Stage == P1Stage.FlightToA)
            {
                if (scenario.shiftUpperBeltRock)
                {
                    if (y == 7 && x == 8) return true;
                    if (y == 7 && x == 7) return false;
                }
                else
                {
                    if (y == 2 && x == 5) return true;
                    if (y == 2 && x == 6) return false;
                }
                return Belt[8 - y][x - 1] == '#';
            }
            // Debris blocks the D-4 / E-4 edge in either direction, not either planet's cell.
            return y == 4 && row == 4 && ((x == 5 && col == 4) || (x == 4 && col == 5));
        }

        private void Neighbor(P1Direction dir, out int x, out int y)
        {
            x = Stage == P1Stage.FlightToA ? beltX : col;
            y = Stage == P1Stage.FlightToA ? beltY : row;
            switch (dir)
            {
                case P1Direction.North: y++; break;
                case P1Direction.East: x++; break;
                case P1Direction.South: y--; break;
                case P1Direction.West: x--; break;
            }
        }

        public string Radar()
        {
            if (!InFlight) return "--";
            var hits = new List<string>();
            foreach (P1Direction dir in Enum.GetValues(typeof(P1Direction)))
            {
                Neighbor(dir, out int x, out int y);
                if (Blocked(x,y)) hits.Add(dir.ToString().ToUpperInvariant());
            }
            return hits.Count == 0 ? "CLEAR" : string.Join(" / ", hits);
        }

        public void Move(P1Direction dir)
        {
            if (!InFlight || Moving) return;
            if (Outage) { Message = "MAIN POWER CUTOFF - FAULT SX6543"; return; }
            Neighbor(dir, out int x, out int y);
            if (Blocked(x,y))
            {
                if (Stage == P1Stage.FlightToA && scenario.resetBeltOnCollision)
                {
                    beltX = beltY = 1;
                    Message = "PROXIMITY ALERT - RETURNED TO BELT ENTRANCE";
                }
                else Message = "PROXIMITY ALERT - HOLD POSITION";
                return;
            }
            pendingX = x; pendingY = y;
            remaining = .75f;
            Message = "IN TRANSIT";
        }

        public void RecordSitePhoto()
        {
            if (!InSurvey || PowerLost) return;
            HasPhoto = true;
            Message = "SITE IMAGE RECORDED";
        }

        public void Scan()
        {
            if (!InSurvey || PowerLost) return;
            Scanned = true;
            if (Stage == P1Stage.SurveyA)
            {
                LoggedA = true;
                Message = PowerLost ? "SCAN SAVED - POWER LOST - READ SYSTEM PC" : "SAMPLE LOGGED";
            }
            else { LoggedB = true; Message = "REPORT SAMPLE AND APPROACH SPEED"; }
        }

        public bool Tick(float seconds)
        {
            if (Moving)
            {
                remaining = Math.Max(0, remaining - seconds);
                if (Moving) return false;
                if (Stage == P1Stage.FlightToA)
                {
                    beltX = pendingX; beltY = pendingY;
                    if (beltX == 8 && beltY == 8) { SetSector(5, 4); Stage = P1Stage.SurveyA; }
                    else if (!outageTriggered && beltX + beltY >= 9)
                    {
                        outageTriggered = Outage = true;
                        knobStage = 0;
                        Message = "MAIN POWER CUTOFF - FAULT SX6543";
                        return true;
                    }
                }
                else
                {
                    SetSector(pendingX, pendingY);
                    if (col == 6 && row == 5) Stage = P1Stage.SurveyB;
                }
                Message = InSurvey ? "ORBIT ACQUIRED - PHOTO AND SCAN" : "THRUST COMPLETE";
                if (InSurvey) ErrorRead = false;
                return true;
            }
            if (!SyncArmed) return false;
            int count = SyncCount;
            elapsed += seconds;
            if (elapsed >= scenario.countdownSeconds + scenario.restartWindowSeconds)
            { SyncArmed = false; Message = "MISSED - CONFIRM UPLINK AGAIN"; return true; }
            return count != SyncCount;
        }
    }
}
