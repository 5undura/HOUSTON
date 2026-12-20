using System;

namespace Houston.P1
{
    public enum P1Recovery { None, MainOff, AuxOn, CommOn, Knobs, Loads, MainOn, AuxOff, Code, Reboot }

    // Test_AYeon 전용 프로필에서만 사용하는 노션 v2.0 규칙.
    public sealed partial class P1MissionState
    {
        public bool AYeon => scenario.useAYeonRules;
        // 충돌 횟수는 SEQ별로 공유한다. SEQ05는 탐사를 끝냈으면 우회 시작점에서 재개한다.
        private P1Stage impactStage;
        public const float ImpactDuration = 1.2f;
        public float ImpactLeft { get; private set; }
        public int ImpactSerial { get; private set; }
        public bool CanRetryImpact => AYeon && Ending == P1Ending.Overload && Hazards >= MaxHazards;
        public string ImpactRetryLabel => impactStage == P1Stage.FlightToA
            ? (outageTriggered ? "전력 복구 후부터 다시" : "소행성대부터 다시")
            : impactStage == P1Stage.SurveyA ? "행성 A부터 다시"
            : impactStage == P1Stage.CourseCorrection ? "우회 항로부터 다시" : "비상 귀환부터 다시";

        private void BeginImpact()
        {
            impactStage = Stage;
            ImpactSerial++;
            ImpactLeft = ImpactDuration;
            Shake(Hazards >= MaxHazards ? .09f : .07f, ImpactDuration);
        }

        public void RetryImpact()
        {
            if (!CanRetryImpact) return;
            ImpactLeft = 0;
            Heading = P1Direction.North;
            if (impactStage == P1Stage.EmergencyRoute)
            {
                RetryEmergencyRoute();
                return;
            }

            Ending = P1Ending.None;
            Stage = impactStage;
            Hazards = 0;
            joltLeft = 0;
            ErrorRead = false;
            if (Stage == P1Stage.FlightToA)
            {
                if (outageTriggered) CenterOn(OutageX, OutageY);
                else CenterOn(2, 2);
            }
            else if (Stage == P1Stage.SurveyA)
            {
                CenterOn(3, 6);
                observationCode = null;
                DeleteSitePhoto();
                scanFired = false;
            }
            else
            {
                CenterOn(6, 6);
            }
            Message = "READY";
        }

        private readonly int[] angles = new int[3];
        public P1Recovery Recovery { get; private set; }
        public bool Calibrated => angles[0] == 300 && angles[1] == 180 && angles[2] == 90;
        public bool AdjustingLoads => AYeon && Outage && Recovery == P1Recovery.Loads && !switches[0];
        public bool NeedsCode => Stage == P1Stage.Diagnosis && (!Authorized || CircuitReady)
            || Outage && Recovery == P1Recovery.Code;
        public bool WiringVerified { get; private set; }
        public bool ConfigVerified => Recovery == P1Recovery.Reboot;

        public int Angle(int i) => angles[i];
        // 카메라 화면은 해금된 값만 읽는다. 정밀 스캔 중에도 이미 얻은 표면 수치는 유지한다.
        private string observationCode;
        internal P1SurveySite RecordedSite => PrecisionDone || (Scanned && lastScanSite == CurrentSite) ? Site(lastScanSite) : null;
        internal P1SurveyData RecordedB => LoggedB ? scenario.ke447d : null;
        internal string RecordedCodeA => LoggedA ? Pending(scenario.surveyCode) : observationCode ?? "--";
        internal string RecordedCodeB => LoggedB ? Pending(scenario.planetBCode) : "--";


        private string AYeonPrompt()
        {
            if (Stage == P1Stage.Diagnosis)
                return !Authorized ? "NAV BUS ERROR / MANUAL R-3" : !PanelPowered ? "MAINTENANCE MODE ENABLED" :
                    !WiringDone ? "MANUAL R-3" : !CircuitReady ? "WIRING: OK\nFUSE 1: NORMAL\nFUSE 2: FAULT" :
                    "NAV BUS READY\nENTER WIRING CONFIG CODE\nORDER: BLUE / YELLOW / RED / ORANGE";
            if (Outage) return NeedsCode ? "POWER BUS STABLE\nENTER 4-DIGIT CONFIG CODE\nORDER: LIFE / NAV / COMM / ENG" :
                ConfigVerified ? "CONFIG VERIFIED\nPOWER RESTORED\nREBOOT AVAILABLE" : "SX6543 / MAIN POWER CUTOFF";
            return "E-07 / GO TO CONFIRM";
        }

        private void BeginAYeonRecovery()
        {
            ErrorRead = false;
            Recovery = P1Recovery.MainOff;
            switches[0] = true; switches[1] = switches[2] = false;
            Array.Clear(angles, 0, angles.Length);
            loads[0] = 8; loads[1] = 7; loads[2] = 5; loads[3] = 4;
        }

        public void TurnKnob(int i)
        {
            if (!AYeon || i < 0 || i >= angles.Length || !Outage || Recovery != P1Recovery.Knobs)
            { Message = "KNOB LOCKED"; return; }
            angles[i] = (angles[i] + 30) % 360;
            Message = $"KNOB {i + 1}: {angles[i]}";
            if (!Calibrated) return;
            Recovery = P1Recovery.Loads;
            Message = "CALIBRATION COMPLETE";
        }

        private void AYeonSubmitCode(string input)
        {
            string value = (input ?? "").Trim().ToUpperInvariant();
            if (Outage)
            {
                if (!NeedsCode) { Message = ConfigVerified ? "REBOOT AVAILABLE" : "POWER CONFIG LOCKED"; return; }
                if (value != "6536") { Message = "CONFIG CODE ERROR"; return; }
                Recovery = P1Recovery.Reboot;
                Message = "CONFIG VERIFIED\nPOWER RESTORED\nREBOOT AVAILABLE";
                return;
            }
            if (!Authorized)
            {
                if (value != "3") { Message = "MANUAL ID REJECTED"; return; }
                Authorized = true;
                Message = "MAINTENANCE MODE ENABLED";
                return;
            }
            if (!CircuitReady) { Message = "NAV BUS NOT READY"; return; }
            if (value != "3125") { Message = "WIRING CODE ERROR"; return; }
            WiringVerified = true;
            ErrorRead = false;
            Stage = P1Stage.FlightToA;
            Message = "WIRING VERIFIED\nFUSE STATUS: NORMAL\nFLIGHT CONTROL RESTORED";
        }

        private void AYeonToggleSwitch(int i)
        {
            if (i < 0 || i >= switches.Length) return;
            if (!Outage) { Message = "SWITCH LOCKED"; return; }
            switch (Recovery)
            {
                case P1Recovery.MainOff when i == 0:
                    switches[0] = false; Recovery = P1Recovery.AuxOn; break;
                case P1Recovery.AuxOn when i == 1:
                    switches[1] = true; Recovery = P1Recovery.CommOn; break;
                case P1Recovery.CommOn when i == 2:
                    switches[2] = true; Recovery = P1Recovery.Knobs; break;
                case P1Recovery.MainOn when i == 0 && Calibrated && PowerReady:
                    switches[0] = true; Recovery = P1Recovery.AuxOff; break;
                case P1Recovery.AuxOff when i == 1:
                    switches[1] = false; Recovery = P1Recovery.Code; break;
                default:
                    Message = i == 0 && !switches[0] ? "MAIN RESTORE DENIED" : "SWITCH ORDER ERROR";
                    return;
            }
            Message = Recovery == P1Recovery.Code ? "POWER BUS STABLE" :
                $"SWITCH {i + 1}: {(switches[i] ? "ON" : "OFF")}";
        }

        private void AYeonReplaceFuse(int i)
        {
            if (Stage != P1Stage.Diagnosis || !PanelPowered || !WiringDone)
            { Message = "COMPLETE WIRING FIRST"; return; }
            if (i != 1) { Message = "FUSE SELECTION ERROR"; return; }
            fuses[1] = true;
            Message = "NAV BUS READY";
        }

        private void AYeonSetLoad(int bus, int level)
        {
            if (!AdjustingLoads) { Message = bus == 3 && switches[0] ? "ENG LOCKED" : "POWER ADJUSTMENT LOCKED"; return; }
            if (bus < 0 || bus >= loads.Length || level < 0 || level > MaxLoad) return;
            loads[bus] = level;
            Message = $"{BusNames[bus]} LOAD {level}";
            if (PowerReady)
            {
                Recovery = P1Recovery.MainOn;
                Message = "PR-20 STABLE";
            }
        }

        private void AYeonRestart()
        {
            if (!ConfigVerified || !Calibrated || !PowerReady || !switches[0] || switches[1] || !switches[2])
            { Message = "REBOOT LOCKED"; return; }
            Outage = false;
            Recovery = P1Recovery.None;
            ErrorRead = false;
            Message = "MAIN POWER RESTORED - RESUME COURSE";
        }
    }
}
