using System;
using System.Collections.Generic;

namespace Houston.P1
{
    // Emergency = 예전 SEQ07 전력 슬라이더 퍼즐 (확정안에서 기본 진행에 쓰지 않음, 코드만 남김).
    // ReturnFault = 확정안 SEQ07 귀환 연료 부족(SX3852), EmergencyRoute = SEQ08 중력 도움 비상 귀환(수동),
    // AutoReturn = 관제 승인 뒤 B-1까지 자동 귀환.
    public enum P1Stage { Location = 1, Diagnosis, FlightToA, SurveyA, CourseCorrection, SurveyB, Emergency, Ending, ReturnFault, EmergencyRoute, AutoReturn }
    public enum P1Direction { North, East, South, West }
    public enum P1Ending { None, Returned, Overload, ContactLost }

    public sealed partial class P1MissionState
    {
        public const int MaxOverloads = 3;
        public const int MaxLoad = 10;
        public static readonly string[] WireNames = { "RED", "BLUE", "YELLOW", "ORANGE", "WHITE", "BLACK" };
        public static readonly string[] BusNames = { "LIFE", "NAV", "COMM", "ENG" };
        // 확정안 SEQ03 소행성대 내부 지도 (X 1~8 오른쪽, Y 1~8 위쪽). 시작 (1,1), 정전 (5,4), 도착 (8,8). P2 지도와 같은 18칸.
        private static readonly HashSet<(int, int)> BeltRocks = new HashSet<(int, int)>
        {
            (3,1),(1,2),(3,2),(4,2), (5,3),(1,4),(2,4),(6,4), (2,5),(4,5),(6,5),(7,5),(3,6),(8,6), (4,7),(6,7),(5,8),(7,8)
        };
        public const int OutageX = 5, OutageY = 4;
        // 확정안 SEQ05~08 전체 항로 장애물 20칸 (A~H = 1~8). 차단 통로 D-4↔E-4는 Passage에서 따로 막는다.
        private static readonly HashSet<(int, int)> ChartHazards = new HashSet<(int, int)>
        {
            (5,1),(4,2),(5,2),(6,2), (2,3),(6,3),(7,3),(1,4),(7,4), (1,5),(2,5),(4,5),(8,5),(2,6),(8,6), (3,7),(4,7),(5,7),(6,7),(7,7)
        };
        // 확정안 SEQ08: 관제 승인 뒤 자동 귀환 E-4→E-3→D-3→C-3→C-2→B-2→B-1
        private static readonly (int x, int y)[] AutoPath = { (5,3),(4,3),(3,3),(3,2),(2,2),(2,1) };
        public const int MaxHazards = 3;
        public const float AutoStepSeconds = .8f, AutoPauseSeconds = .25f, EngineFadeSeconds = 2.5f, FaultSeconds = 3f;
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
        private int repairSteps;
        private float moveTotal = MoveSeconds;
        // SEQ07~08
        private float faultLeft, joltLeft, joltTotal = 1f, joltPower, boostLeft, autoWait, fadeLeft;
        private int autoIndex;
        private string sector = "--";
        private float remaining, elapsed;
        private bool restoredA;
        // Notion SEQ02~04: arrows set the nose direction, MOVE flies forward, coordinates update live.
        public const float TurnSeconds = .5f, MoveSeconds = 1.4f;
        private float turnRemaining;
        private float startX, startY;
        // Notion SEQ05: planet A survey sites, surface scan, 10 s precision scan.
        private int lastScanSite = -1;

        public P1MissionState(P1Scenario scenario = null)
        {
            this.scenario = scenario ?? new P1Scenario();
            if (AYeon)
            {
                fuses[1] = false;
                CenterOn(2, 2);
            }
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
        public bool Moving => GoHeld || remaining > 0 || turnRemaining > 0 ||
            (AYeon && Stage == P1Stage.AutoReturn && !AtEarth);
        public bool InFlight => Stage == P1Stage.FlightToA || Stage == P1Stage.CourseCorrection ||
            (Stage == P1Stage.EmergencyRoute && !Waypoint2Done);
        public bool CanSteer => (!AYeon || !Outage) && (InFlight || Stage == P1Stage.SurveyA);
        // 확정안 SEQ08 상태
        public bool Waypoint1Done { get; private set; }
        public bool Waypoint2Done { get; private set; }
        public bool Rebooted { get; private set; }
        public int Hazards { get; private set; }
        public bool AwaitingApproval => Stage == P1Stage.EmergencyRoute && Rebooted;
        public bool AtEarth { get; private set; }
        // P2 runs independently. Only the pilot can acknowledge the post-treatment radio reply.
        public bool ControlStable { get; private set; }
        public string CrewReport => ControlStable
            ? "PILOT STATUS: ALIVE\nCONTROL STATUS: STABLE\nMISSION: COMPLETE\nCOLONIZATION DATA: SECURED"
            : "";
        public void ConfirmControlStable()
        {
            if (Ending == P1Ending.Returned) ControlStable = true;
        }
        /// <summary>SX3852 경고음·붉은 경고등 (SEQ07 귀환 가동 ~ SEQ08 E-4 도착까지).</summary>
        public bool EmergencyAlarm => (Stage == P1Stage.ReturnFault || Stage == P1Stage.EmergencyRoute) && !Waypoint2Done;
        /// <summary>순간 흔들림 세기(미터). 귀환 가동·경유지 통과 때 잠깐.</summary>
        public float Jolt => joltLeft > 0 ? joltPower * (joltLeft / joltTotal) : 0f;
        /// <summary>엔진 가속 (경유지 01 중력 도움) 0~1.</summary>
        public float EngineBoost => boostLeft > 0 ? Math.Min(1f, boostLeft) : 0f;
        /// <summary>자동 귀환 중 엔진이 계속 돈다 (B-1 도착 뒤 잦아듦).</summary>
        public bool EngineRunning => (Stage == P1Stage.AutoReturn && !AtEarth) || boostLeft > 0;
        /// <summary>노션 SEQ 번호 (화면 제목).</summary>
        public int SeqNumber
        {
            get
            {
                switch (Stage)
                {
                    case P1Stage.FlightToA: return Outage || (AYeon && outageTriggered) ? 4 : 3;
                    case P1Stage.SurveyA: case P1Stage.CourseCorrection: return 5;
                    case P1Stage.SurveyB: return 6;
                    case P1Stage.Emergency: case P1Stage.ReturnFault: return 7;
                    case P1Stage.EmergencyRoute: case P1Stage.AutoReturn: return 8;
                    case P1Stage.Ending: return 9;
                    default: return (int)Stage;
                }
            }
        }
        /// <summary>시스템 PC에 통째로 띄울 보고 (REBOOT 뒤 귀환 코드, 자동 귀환). 없으면 null.</summary>
        public string EarthSector => AYeon ? "A-1" : "B-1";
        public string RouteReport =>
            AwaitingApproval ? "EMERGENCY ROUTE COMPLETE\nRETURN CODE: " + scenario.returnCode + "\nAWAITING CONTROL APPROVAL" :
            Stage == P1Stage.AutoReturn ? (AtEarth ? $"EARTH ORBIT {EarthSector}\nENGINE SHUTDOWN" : $"RETURN AUTHORIZED\nAUTO RETURN TO {EarthSector}\nSECTOR {sector}") : null;
        /// <summary>엔딩 화면 문구 (확정안 SEQ09).</summary>
        public string EndingText =>
            Ending == P1Ending.Returned ? (AYeon ? "EARTH RETURN CONFIRMED\nP1 EXPEDITION RECORD READY" :
                "MISSION HOUSTON\nPILOT RETURNED\nHABITABLE PLANET DISCOVERED\nMISSION SUCCESS") :
            Ending == P1Ending.Overload ? "PILOT SIGNAL LOST" :
            Ending == P1Ending.ContactLost ? "CONTROL SIGNAL LOST" : "";
        public P1Direction Heading { get; private set; } = P1Direction.North;
        // 관측 코드 발급과 임무 진행은 별개다. 세 지점 모두 같은 완료 표시를 사용한다.
        public bool PrecisionDone => LoggedA || observationCode != null;
        public float PrecisionHold { get; private set; }
        public int CurrentSite
        {
            get
            {
                if (Stage != P1Stage.SurveyA || Moving || scenario.planetASites == null) return -1;
                for (int i = 0; i < scenario.planetASites.Length; i++)
                    if (scenario.planetASites[i] != null && scenario.planetASites[i].column == col && scenario.planetASites[i].row == row) return i;
                return -1;
            }
        }
        public P1SurveySite Site(int i) => scenario.planetASites != null && i >= 0 && i < scenario.planetASites.Length ? scenario.planetASites[i] : null;
        // Live coordinate panel (Notion: "움직일 때마다 좌표가 실시간으로 바뀜")
        public string Coordinates
        {
            get
            {
                if (AYeon) return $"X {X:000}  Y {Y:000}  {Heading.ToString()[0]}";
                float x = Stage == P1Stage.FlightToA ? beltX : col, y = Stage == P1Stage.FlightToA ? beltY : row;
                if (remaining > 0)
                {
                    float t = 1f - remaining / moveTotal;
                    x = startX + (pendingX - startX) * t; y = startY + (pendingY - startY) * t;
                }
                return $"X {x:00.0}  Y {y:00.0}  HDG {Heading.ToString().Substring(0, 1)}";
            }
        }
        public bool InSurvey => Stage == P1Stage.SurveyA || Stage == P1Stage.SurveyB;
        public bool PowerLost => scenario.outageAfterFirstScan && Stage == P1Stage.SurveyA && LoggedA && !restoredA;
        public int SyncCount => Math.Max(0, (int)Math.Ceiling(scenario.countdownSeconds - elapsed));
        public string Position => !AYeon && Stage == P1Stage.FlightToA ? $"{sector} / BELT ({beltX},{beltY})" : sector;
        public string FlightStatus => Outage ? "POWER CUT" : Stage == P1Stage.AutoReturn ? "AUTO" :
            turnRemaining > 0 ? "TURNING" : Moving ? "MOVING" : CanSteer ? "READY" : "LOCKED";
        public string Fault => Stage == P1Stage.Diagnosis ? (AYeon ? "NAV BUS ERROR / MANUAL R-3" : "SEE PANEL R-3") : Outage ? "SX6543" : PowerLost ? "POWER LOST" :
            Stage == P1Stage.Emergency ? "PWR-07 / PR-20" : EmergencyAlarm ? scenario.fuelFaultCode : "--";
        public string Lamp => scenario.redFaultLamp ? "RED" : "AMBER";
        public string SurveyLog
        {
            get
            {
                if (Stage == P1Stage.SurveyA || (LoggedA && !LoggedB && Stage == P1Stage.CourseCorrection)) return SurveyALog;
                if (Stage == P1Stage.SurveyB) return SurveyBLog;
                return (LoggedA ? "A: ID " + Pending(scenario.surveyCode) : "A: --") + "\n" +
                    (LoggedB ? "B: ID " + Pending(scenario.planetBCode) : "B: --");
            }
        }
        static string Pending(string v) => string.IsNullOrWhiteSpace(v) ? "[DATA PENDING]" : v;
        // Notion SEQ05 monitor format: PLANET SURFACE SCAN / SECTOR / GRAVITY / TEMPERATURE / RADIATION / SURFACE
        private string SurveyALog
        {
            get
            {
                if (PrecisionDone)
                {
                    var result = Site(lastScanSite);
                    string readings = result == null ? "" :
                        $"SECTOR : {Pending(result.sector)}\nGRAVITY : {result.gravity}\nTEMPERATURE : {result.temperature}\nRADIATION : {result.radiation}\nSURFACE : {result.surface}\n";
                    return "PLANET A FINAL DATA\n" + readings + "ID CODE : " + RecordedCodeA + "\nRELAY TO CONTROL";
                }
                var site = Site(CurrentSite);
                string sector = site != null ? site.sector : Position;
                return "PLANET SURFACE SCAN\nSECTOR : " + Pending(sector);
            }
        }
        // 확정안 SEQ06: 행성 B F-5 촬영 → SCAN 10초 → 측정값(P2가 KE-447C/D 구분)과 식별 코드 전달
        private string SurveyBLog
        {
            get
            {
                var b = scenario.ke447d;
                if (LoggedB)
                    return "PRECISION SCAN COMPLETE\nPLANET B FINAL DATA\n" +
                        string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "GRAVITY : {0:0.00} G\nTEMPERATURE : {1} C\nRADIATION : {2}\n", b.gravity, b.temperature, b.radiation) +
                        "ID CODE : " + Pending(scenario.planetBCode) + "\nRELAY TO CONTROL";
                return "PLANET SURFACE SCAN\nSECTOR : " + Position;
            }
        }
        public string Prompt
        {
            get
            {
                if (AYeon && (Stage == P1Stage.Diagnosis || Outage || Stage == P1Stage.ReturnFault))
                    return AYeonPrompt();
                if (Outage) return KnobStepOneDone ? "KNOB STEP 2 - RESTART TO CONFIRM" : "KNOB STEP 1 - RESTART TO CONFIRM";
                if (Stage == P1Stage.SurveyA) return CurrentSite >= 0 ? "PHOTO, SCAN, HOLD SCAN 10 S FOR PRECISION" : "FLY TO A SURVEY SITE";
                if (Stage == P1Stage.SurveyB) return LoggedB ? "RELAY CODE, THEN MOVE TO START RETURN" : "PHOTO, THEN HOLD SCAN 10 S";
                if (Stage == P1Stage.Emergency) return Committed ? "CONFIRM P2 LEVER READY" : "COMMIT LOADS";
                if (Stage == P1Stage.EmergencyRoute && !Rebooted)
                    return Waypoint2Done ? "PRESS REBOOT" : AYeon ? "GRAVITY ASSIST / C-6" : Waypoint1Done ? "WAYPOINT 02 NEXT" : "FOLLOW CONTROL WAYPOINTS";
                return "";
            }
        }
        public int Wire(int i) => wires[i];
        public bool Switch(int i) => switches[i];
        public int Knob(int i) => AYeon && Stage != P1Stage.Emergency ? angles[i] / 30 : loads[i];
        public int Slider(int i) => loads[i];
        public bool Fuse(int i) => fuses[i];
        private int FaultFuse => scenario.redFaultLamp ? 0 : 1;
        public bool WiringDone { get { for (int i = 0; i < WireCount; i++) if (wires[i] != WireTarget[i]) return false; return true; } }
        public bool CircuitReady => PanelPowered && WiringDone && (!AYeon || (Authorized && fuses[1]));
        public int Total => loads[0] + loads[1] + loads[2] + loads[3];
        public bool PowerReady => Total == 20 && loads[0] >= 6 && loads[3] == 6 &&
            loads[2] >= 3 && loads[1] >= loads[2] + 2;

        public void Begin(string confirmedSector)
        {
            if (Stage != P1Stage.Location || string.IsNullOrWhiteSpace(confirmedSector)) return;
            if (AYeon && confirmedSector != sector) return;
            sector = confirmedSector;
            Stage = P1Stage.Diagnosis;
            Message = AYeon ? "NAV BUS ERROR / MANUAL R-3" : "FLIGHT CONTROLS OFFLINE - SEE PANEL R-3";
        }

        public void ReadError()
        {
            if (Stage == P1Stage.Ending) return;
            ErrorRead = Fault != "--";
            Message = ErrorRead ? $"FAULT {Fault} - REPORT TO CONTROL" : "NO ACTIVE FAULT";
        }

        public void SubmitCode(string input)
        {
            if (AYeon && (Stage == P1Stage.Diagnosis || Outage)) { AYeonSubmitCode(input); return; }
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
                    if (PowerLost) { Message = "POWER LOST - DIAGNOSE AND RESTART"; return; }
                    // 확정안 SEQ05·06: P2가 관리자 터미널에 식별 코드를 넣는다. 조종사는 여기서 입력하지 않는다.
                    Message = "NO INPUT NEEDED - HOLD SCAN AT THE SITE CONTROL SELECTED";
                    break;
                case P1Stage.Emergency:
                    if (value.Length != 0) { Message = "CLEAR INPUT - USE COMMIT / UPLINK"; return; }
                    if (Committed) ConfirmUplink(); else CommitPower();
                    break;
            }
        }

        // 예전 SEQ07 전력 슬라이더 퍼즐 진입 (확정안 기본 진행에서는 쓰지 않음)
        private void BeginPowerPuzzle()
        {
            Stage = P1Stage.Emergency;
            ErrorRead = false;
            loads[0] = scenario.initialLife; loads[1] = scenario.initialNav;
            loads[2] = scenario.initialComm; loads[3] = 6;
            Message = "RETURN BURN ACTIVE - READ POWER FAULT";
        }

        // 확정안 SEQ07: 행성 B 스캔 뒤 귀환 가동 → 경고음·흔들림, SX3852, REBOOT 비활성
        public void StartReturn()
        {
            if (Stage != P1Stage.SurveyB || !LoggedB) return;
            if (scenario.useLegacyPowerPuzzle) { BeginPowerPuzzle(); return; }
            Stage = P1Stage.ReturnFault;
            ErrorRead = false;
            faultLeft = FaultSeconds;
            Shake(.03f, 2.5f);
            Message = "RETURN ENGINE ENGAGED - FAULT " + scenario.fuelFaultCode;
        }

        // 확정안 SEQ08: 직접 귀환 불가 → 관제가 알려 주는 경유지대로 수동 비행 (F-5에서 출발)
        private void EnterEmergencyRoute()
        {
            if (AYeon) Hazards = 0;
            Stage = P1Stage.EmergencyRoute;
            faultLeft = 0;
            Message = "DIRECT RETURN UNAVAILABLE - MANUAL NAVIGATION";
        }

        /// <summary>엔딩 02 뒤 "비상 귀환부터 다시": F-5에서 SEQ08을 처음부터.</summary>
        public void RetryEmergencyRoute()
        {
            Ending = P1Ending.None;
            remaining = turnRemaining = 0;
            Hazards = 0;
            Waypoint1Done = Waypoint2Done = Rebooted = AtEarth = false;
            joltLeft = boostLeft = 0;
            if (AYeon) CenterOn(8, 7);
            else SetSector(6, 5);
            ErrorRead = false;
            EnterEmergencyRoute();
        }

        // 관제(P2)가 음성으로 승인을 알려 주면 조종사가 누른다 → B-1까지 자동 귀환
        public void ConfirmControlApproval()
        {
            if (!AwaitingApproval) { Message = "NO RETURN CODE ISSUED"; return; }
            Stage = P1Stage.AutoReturn;
            autoIndex = 0;
            autoWait = AutoPauseSeconds;
            Message = "CONTROL APPROVED - AUTO RETURN TO " + EarthSector;
        }

        private void Shake(float power, float seconds)
        {
            joltPower = power; joltLeft = joltTotal = seconds;
        }

        public void PressPanelPower()
        {
            if (Stage != P1Stage.Diagnosis) { Message = "PANEL R-3 POWER ON"; return; }
            if (AYeon && !Authorized) { Message = "MAINTENANCE ID REQUIRED"; return; }
            if (PanelPowered) { Message = "PANEL R-3 ALREADY POWERED"; return; }
            PanelPowered = true;
            Message = "PANEL R-3 POWERED - REWIRE PER MANUAL";
        }

        public void OperateWire(int i, int terminal)
        {
            if (Stage != P1Stage.Diagnosis) { Message = "WIRING LOCKED"; return; }
            if (AYeon && !Authorized) { Message = "MAINTENANCE ID REQUIRED"; return; }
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
                // 배선 순서와 임시 연결은 자유. AYeon은 퓨즈 교체와 PC 인증까지 마쳐야 출발한다.
                if (AYeon) { Message = "WIRING: OK"; return; }
                Stage = P1Stage.FlightToA;
                Message = "NAV BUS RESTORED - FLIGHT CONTROLS ONLINE";
            }
        }

        // SEQ04 knob on the system PC. Each click turns it 30 degrees clockwise.
        public void TurnSystemKnob()
        {
            knobAngle = (knobAngle + 30) % 360;
            if (AYeon) return;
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
            if (AYeon && Stage != P1Stage.Emergency) { AYeonToggleSwitch(i); return; }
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
            if (AYeon) { AYeonReplaceFuse(i); return; }
            if (Stage != P1Stage.Diagnosis || !Authorized || switches[0] || !WiringDone)
            { Message = "ISOLATE BUS AND COMPLETE WIRING FIRST"; return; }
            if (i != FaultFuse) { Message = "CHECK FAULT LAMP"; return; }
            fuses[i] = true;
            Message = $"F{i + 1} READY";
        }

        public void SetLoad(int bus, int level)
        {
            if (AYeon && Outage) { AYeonSetLoad(bus, level); return; }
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
            if (AYeon && Outage) { AYeonRestart(); return; }
            if (Outage) ConfirmKnob();
            else if (Stage == P1Stage.Diagnosis) Message = "SEE PANEL R-3";
            else if (Stage == P1Stage.ReturnFault || Stage == P1Stage.EmergencyRoute)
            {
                // 확정안 SEQ08: E-4(경유지 02)에 도착해야 REBOOT 활성 → 귀환 코드
                if (!Waypoint2Done) { Message = "REBOOT DISABLED - FAULT " + scenario.fuelFaultCode; return; }
                Rebooted = true;
                Message = "RETURN CODE " + scenario.returnCode + " - RELAY TO CONTROL";
            }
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
            // 확정안 ENDING 03: P2가 최종 승인 전에 쓰러짐. 승인 뒤 자동 귀환 중에는 신고할 수 없다.
            bool finalLeg = Stage == P1Stage.Emergency || Stage == P1Stage.ReturnFault || Stage == P1Stage.EmergencyRoute;
            if (Stage != P1Stage.Ending && Stage != P1Stage.AutoReturn &&
                (!scenario.restrictContactLossToFinalBurn || finalLeg))
                Finish(P1Ending.ContactLost, "CONTROL SIGNAL LOST");
            else if (Stage != P1Stage.Ending) Message = "CONTACT LOSS REPORT UNAVAILABLE";
        }

        private void Finish(P1Ending ending, string message)
        {
            ReleaseGo();
            Ending = ending;
            Stage = P1Stage.Ending;
            SyncArmed = false;
            Outage = false;
            remaining = turnRemaining = 0;
            boostLeft = 0;
            Message = message;
        }

        private void SetSector(int column, int number)
        {
            col = column; row = number;
            sector = $"{(char)('A' + col - 1)}-{row}";
        }

        private static bool OffChart(int x, int y) => x < 1 || y < 1 || x > 8 || y > 8;

        // 장애물 칸 또는 파손 통로 (지도 경계와 탐사 범위 제한은 충돌에서 제외)
        private bool Hazard(int x, int y)
        {
            if (Stage == P1Stage.FlightToA) return BeltRocks.Contains((x, y));
            if (ChartHazards.Contains((x, y))) return true;
            // 파손 통로 D-4↔E-4: 두 칸은 들어갈 수 있고, 그 사이만 지나갈 수 없다.
            return y == 4 && row == 4 && ((x == 5 && col == 4) || (x == 4 && col == 5));
        }

        private bool Blocked(int x, int y)
        {
            if (AYeon) return OutsideMap(x, y) || IsObstacle(x, y);
            if (OffChart(x, y) || Hazard(x, y)) return true;
            return Stage == P1Stage.SurveyA && !InSurveyZone(x, y);
        }

        private bool InSurveyZone(int x, int y)
        {
            if (x == 5 && y == 4) return true;   // arrival orbit E-4
            if (scenario.planetASites != null)
                foreach (var site in scenario.planetASites)
                    if (site != null && site.column == x && site.row == y) return true;
            return false;
        }

        private void Neighbor(P1Direction dir, out int x, out int y)
        {
            x = !AYeon && Stage == P1Stage.FlightToA ? beltX : col;
            y = !AYeon && Stage == P1Stage.FlightToA ? beltY : row;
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
            if (!CanSteer) return "--";
            var hits = new List<string>();
            foreach (P1Direction dir in Enum.GetValues(typeof(P1Direction)))
            {
                Neighbor(dir, out int x, out int y);
                if (Blocked(x,y)) hits.Add(dir.ToString().ToUpperInvariant());
            }
            return hits.Count == 0 ? "CLEAR" : string.Join(" / ", hits);
        }

        // Notion: the four arrows turn the nose; they do not move the ship.
        public void Turn(P1Direction dir)
        {
            if ((Stage == P1Stage.SurveyA && LoggedA) || (Stage == P1Stage.SurveyB && LoggedB)) return;
            if (Stage == P1Stage.ReturnFault || Stage == P1Stage.AutoReturn) return;
            if (!CanSteer) { Message = Waypoint2Done && Stage == P1Stage.EmergencyRoute ? (AYeon ? "PRESS REBOOT" : "HOLD AT E-4 - REBOOT SYSTEM") : "FLIGHT CONTROLS LOCKED"; return; }
            if (Moving) return;
            if (Outage) { Message = "MAIN POWER CUTOFF - FAULT SX6543"; return; }
            if (dir == Heading) { Message = "HEADING " + dir.ToString().ToUpperInvariant(); return; }
            Heading = dir;
            turnRemaining = TurnSeconds;
            Message = "TURNING " + dir.ToString().ToUpperInvariant();
        }

        // MOVE: fly forward along the current heading.
        public void Thrust()
        {
            if (Stage == P1Stage.SurveyA && LoggedA) { LeavePlanetA(); return; }
            if (Stage == P1Stage.SurveyB && LoggedB) { StartReturn(); return; }
            if (AYeon && Stage == P1Stage.ReturnFault) { EnterEmergencyRoute(); return; }
            Move(Heading);
        }

        public void Move(P1Direction dir)
        {
            if ((Stage == P1Stage.SurveyA && LoggedA) || (Stage == P1Stage.SurveyB && LoggedB)) return;
            if (Stage == P1Stage.ReturnFault || Stage == P1Stage.AutoReturn) return;
            if (!CanSteer) { Message = Waypoint2Done && Stage == P1Stage.EmergencyRoute ? (AYeon ? "PRESS REBOOT" : "HOLD AT E-4 - REBOOT SYSTEM") : "FLIGHT CONTROLS LOCKED"; return; }
            if (AYeon) { HoldGo(dir); return; }
            if (Moving) return;
            if (Outage) { Message = "MAIN POWER CUTOFF - FAULT SX6543"; return; }
            Neighbor(dir, out int x, out int y);
            if (Stage == P1Stage.EmergencyRoute && OffChart(x, y)) { Message = "EDGE OF CHART - HOLD POSITION"; return; }
            if (Stage == P1Stage.EmergencyRoute && Hazard(x, y)) { HitObstacle(); return; }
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
            startX = Stage == P1Stage.FlightToA ? beltX : col;
            startY = Stage == P1Stage.FlightToA ? beltY : row;
            BeginMove(x, y, MoveSeconds);
            Message = "IN TRANSIT";
        }

        private void HitObstacle()
        {
            Hazards++;
            if (AYeon) BeginImpact();
            else Shake(.02f, 1f);
            if (Hazards >= MaxHazards) Finish(P1Ending.Overload, "PILOT SIGNAL LOST");
            else Message = $"HAZARD {Hazards}/{MaxHazards} - PROXIMITY ALERT - HOLD POSITION";
        }

        private void BeginMove(int x, int y, float seconds)
        {
            pendingX = x; pendingY = y;
            remaining = moveTotal = seconds;
        }

        public void RecordSitePhoto()
        {
            if (!InSurvey || PowerLost || Moving) return;
            HasPhoto = true;
            Message = "SITE IMAGE RECORDED";
        }

        public void Scan()
        {
            if (!InSurvey || PowerLost || Moving) return;
            if (!HasPhoto && CanSurveyHere) { Message = "TAKE A SITE PHOTO FIRST"; return; }
            if (Stage == P1Stage.SurveyA)
            {
                if (PrecisionDone) return;
                if (CurrentSite < 0) { Message = "NO SURVEY SITE - FLY TO SITE COORDINATES"; return; }
                Scanned = true;
                lastScanSite = CurrentSite;
                Message = "SURFACE SCAN COMPLETE - REPORT IMAGE AND DATA";
                return;
            }
            // 확정안 SEQ06: 행성 B도 SCAN을 10초 이상 눌러야 측정값과 코드가 나온다
            if (LoggedB) return;
            Message = HasPhoto ? "HOLD SCAN 10 S FOR PLANET SCAN" : "TAKE A SITE PHOTO FIRST";
        }

        private bool CanSurveyHere => !PowerLost && !Moving &&
            ((Stage == P1Stage.SurveyA && !PrecisionDone && CurrentSite >= 0) ||
             (Stage == P1Stage.SurveyB && !LoggedB));
        public float ScanSeconds => scenario.precisionHoldSeconds > 0 ? scenario.precisionHoldSeconds : 10f;
        private bool scanFired;

        public void DeleteSitePhoto()
        {
            if (!InSurvey) return;
            HasPhoto = false;
            PrecisionHold = 0;
            if ((PrecisionDone && Stage == P1Stage.SurveyA) || LoggedB) return;
            Scanned = false;
            lastScanSite = -1;
            Message = "TAKE A SITE PHOTO FIRST";
        }

        // Progress belongs to the current photo. A release, movement or deletion cancels it.
        public bool AdvanceScan(bool holding, float delta)
        {
            if (!holding || !HasPhoto || !CanSurveyHere)
            {
                bool changed = PrecisionHold > 0;
                PrecisionHold = 0;
                scanFired = false;
                return changed;
            }
            if (scanFired || delta <= 0) return false;
            int previous = (int)(PrecisionHold * 4);
            PrecisionHold += delta;
            if (PrecisionHold < ScanSeconds) return (int)(PrecisionHold * 4) != previous;
            scanFired = true;
            PrecisionHold = 0;
            CompleteScan();
            return true;
        }

        private void CompleteScan()
        {
            if (Stage == P1Stage.SurveyB)
            {
                if (LoggedB || Moving) return;
                if (!HasPhoto) { Message = "TAKE A SITE PHOTO FIRST"; return; }
                Scanned = LoggedB = true;
                Message = "PLANET SCAN COMPLETE - RELAY DATA AND ID CODE";
                return;
            }
            if (Stage != P1Stage.SurveyA || PrecisionDone) return;
            int site = CurrentSite;
            if (site < 0) { Message = "NO SURVEY SITE - FLY TO SITE COORDINATES"; return; }
            if (!HasPhoto) { Message = "TAKE A SITE PHOTO FIRST"; return; }
            bool primary = scenario.precisionSite < 0 || site == scenario.precisionSite;
            if (!primary && !AYeon)
            { Message = "PRECISION SCAN FAILED - SITE NOT SUITABLE"; return; }
            lastScanSite = site;
            Scanned = true;
            LoggedA = primary;
            observationCode = primary ? null : Pending(Site(site).observationCode);
            Message = "PRECISION SCAN COMPLETE - RELAY ID CODE TO CONTROL";
        }

        // After the ID code is relayed, the pilot leaves for planet B (old SEQ05 route drift still follows).
        public void LeavePlanetA()
        {
            if (Stage != P1Stage.SurveyA || !LoggedA) return;
            Stage = P1Stage.CourseCorrection;
            if (AYeon) CenterOn(6, 6);
            else SetSector(4, scenario.driftToD5InsteadOfD4 ? 5 : 4);
            Message = "DRIFT - CHECK DEBRIS AND REQUEST REVISED ROUTE";
            Scanned = HasPhoto = false;
        }

        public bool Tick(float seconds)
        {
            if (ImpactLeft > 0) ImpactLeft = Math.Max(0, ImpactLeft - seconds);
            if (joltLeft > 0) joltLeft = Math.Max(0, joltLeft - seconds);
            if (boostLeft > 0) boostLeft = Math.Max(0, boostLeft - seconds);
            if (AYeon && (GoHeld || Stage == P1Stage.AutoReturn)) return TickNavigation(seconds);
            if (!AYeon && Stage == P1Stage.ReturnFault && !Moving)
            {
                faultLeft -= seconds;
                if (faultLeft > 0) return false;
                EnterEmergencyRoute();
                return true;
            }
            if (Stage == P1Stage.AutoReturn && !Moving) return TickAutoReturn(seconds);
            if (turnRemaining > 0)
            {
                turnRemaining = Math.Max(0, turnRemaining - seconds);
                if (turnRemaining > 0) return false;
                Message = "HEADING " + Heading.ToString().ToUpperInvariant();
                return true;
            }
            if (Moving)
            {
                remaining = Math.Max(0, remaining - seconds);
                if (Moving) return true;   // live coordinates
                if (Stage == P1Stage.FlightToA)
                {
                    beltX = pendingX; beltY = pendingY;
                    if (beltX == 8 && beltY == 8)
                    {
                        SetSector(5, 4);
                        Stage = P1Stage.SurveyA;
                    }
                    else if (!outageTriggered && beltX == OutageX && beltY == OutageY)   // 확정안 SEQ04: (5,4) 첫 도착
                    {
                        outageTriggered = Outage = true;
                        knobStage = 0;
                        Message = "MAIN POWER CUTOFF - FAULT SX6543";
                        return true;
                    }
                }
                else if (Stage == P1Stage.EmergencyRoute || Stage == P1Stage.AutoReturn)
                {
                    SetSector(pendingX, pendingY);
                    if (Stage == P1Stage.AutoReturn) ArriveAuto(); else ArriveRoute();
                    return true;
                }
                else
                {
                    SetSector(pendingX, pendingY);
                    if (col == 6 && row == 5)
                    {
                        Stage = P1Stage.SurveyB;
                    }
                    if (Stage == P1Stage.SurveyA) { Scanned = HasPhoto = false; lastScanSite = -1; }
                }
                Message = Stage == P1Stage.SurveyA
                    ? (CurrentSite >= 0 ? $"SURVEY SITE {CurrentSite + 1:00} - PHOTO AND SCAN" : "PLANET A IN RANGE - FLY TO SURVEY SITES")
                    : InSurvey ? "ORBIT ACQUIRED - PHOTO AND SCAN" : "THRUST COMPLETE";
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

        // 확정안 SEQ08: G-5(경유지 01) → E-4(경유지 02) 순서대로
        private void ArriveRoute()
        {
            if (col == 7 && row == 5 && !Waypoint1Done)
            {
                Waypoint1Done = true;
                boostLeft = 2.5f;              // 엔진 가속음
                Shake(.012f, 1.8f);
                Message = "WAYPOINT 01 COMPLETE";
                return;
            }
            if (col == 5 && row == 4)
            {
                if (!Waypoint1Done) { Message = "WAYPOINT ORDER - PASS WAYPOINT 01 FIRST"; return; }
                Waypoint2Done = true;          // 경고음 멈춤, 조명 복구, REBOOT 활성
                Shake(.035f, 2.5f);
                Message = "WAYPOINT 02 COMPLETE - REBOOT AVAILABLE";
                return;
            }
            Message = "THRUST COMPLETE";
        }

        private bool TickAutoReturn(float seconds)
        {
            if (AtEarth)
            {
                fadeLeft -= seconds;
                if (fadeLeft > 0) return false;
                Finish(P1Ending.Returned, "MISSION HOUSTON - MISSION SUCCESS");
                return true;
            }
            autoWait -= seconds;
            if (autoWait > 0 || autoIndex >= AutoPath.Length) return false;
            var next = AutoPath[autoIndex];
            startX = col; startY = row;
            Heading = next.x > col ? P1Direction.East : next.x < col ? P1Direction.West : next.y > row ? P1Direction.North : P1Direction.South;
            BeginMove(next.x, next.y, AutoStepSeconds);
            Message = "AUTO RETURN IN TRANSIT";
            return true;
        }

        private void ArriveAuto()
        {
            autoIndex++;
            autoWait = AutoPauseSeconds;
            if (autoIndex < AutoPath.Length) { Message = "AUTO RETURN IN TRANSIT"; return; }
            AtEarth = true;                    // 엔진 잦아듦
            fadeLeft = EngineFadeSeconds;
            Message = "EARTH ORBIT B-1 - ENGINE SHUTDOWN";
        }
    }
}
