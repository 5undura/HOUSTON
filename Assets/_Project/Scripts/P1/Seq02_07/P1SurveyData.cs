using System;
using System.Globalization;

namespace Houston.P1
{
    [Serializable]
    public sealed class P1SurveyData
    {
        public float gravity;
        public int temperature;
        public float pressure;
        public string radiation = "LOW";

        public P1SurveyData(float gravity, int temperature, float pressure)
        {
            this.gravity = gravity;
            this.temperature = temperature;
            this.pressure = pressure;
        }

        public string Reading => string.Format(CultureInfo.InvariantCulture,
            "{0:0.00} g / {1} C / {2:0.00} atm", gravity, temperature, pressure);

        // Three limits and the grading scale printed on the control room whiteboard.
        public int Grade
        {
            get
            {
                int pass = 0;
                if (gravity >= .7f && gravity <= 1.3f) pass++;
                if (temperature >= -30 && temperature <= 40) pass++;
                if (pressure >= .5f && pressure <= 2f) pass++;
                return 4 - pass; // keypad 1..4 = A..D
            }
        }
    }

    // Notion SEQ05 planet A survey site. Values Notion has not decided stay empty ([DATA PENDING]).
    [System.Serializable]
    public sealed class P1SurveySite
    {
        public string label;
        public int column, row;      // flight grid cell (E-4 is the arrival orbit)
        public string sector, gravity, temperature, radiation, surface;
        [UnityEngine.Tooltip("Test_AYeon 보조 관측 지점의 식별 코드. 주 탐사 지점은 Survey Code를 사용한다.")]
        public string observationCode;
        public P1SurveySite() { }
        public P1SurveySite(string label, int column, int row, string sector, string gravity = "", string temperature = "",
            string radiation = "", string surface = "")
        {
            this.label = label; this.column = column; this.row = row; this.sector = sector;
            this.gravity = gravity; this.temperature = temperature; this.radiation = radiation; this.surface = surface;
        }
    }

    [Serializable]
    public sealed class P1Scenario
    {
        // 별도 Test_AYeon 프로필에서만 활성화. 공용 및 슬라이더 씬은 기존 동작을 유지한다.
        public bool useAYeonRules;
        [UnityEngine.Min(1f), UnityEngine.Tooltip("Test_AYeon GO 및 자동 귀환 이동 속도 (좌표/초)")]
        public float navigationSpeed = 150f;
        public bool yellowStartsOpen;
        public bool blackStartsInB;
        public bool redFaultLamp;
        // P2's screen art provides fields and a lookup table; these readings are demo data.
        public P1SurveyData ke442b = new P1SurveyData(.72f, -38, .30f);
        public P1SurveyData ke447c = new P1SurveyData(2.10f, 12, 2.40f);
        public P1SurveyData ke447d = new P1SurveyData(1.24f, -12, 1.10f);
        public bool visitKe447d;
        public int approachKms = 12;
        // Alternate 2071 chart: move the marked (7,7) rock east, across the old approach to G.
        public bool shiftUpperBeltRock;
        public bool resetBeltOnCollision;
        public bool outageAfterFirstScan = true;
        public bool driftToD5InsteadOfD4;
        public bool usePlanetAForRefuel;
        public bool boundaryGravityUsesClassII;
        public int initialLife = 8, initialNav = 7, initialComm = 3;
        public float countdownSeconds = 3f, restartWindowSeconds = 2f;
        public bool restrictContactLossToFinalBurn;
        // 확정안 SEQ05: A-01 분화구 E-5(높은 방사선) / A-02 평원 F-4(정답) / A-03 균열지대 E-3. P2 자료(P2_ScreenData.planetASites)와 같음.
        public P1SurveySite[] planetASites =
        {
            new P1SurveySite("01 CRATERS", 5, 5, "A-01", "0.94 G", "12 C", "HIGH", "CRATERS"),
            new P1SurveySite("02 FLAT PLAIN", 6, 4, "A-02", "0.94 G", "12 C", "LOW", "UNKNOWN"),
            new P1SurveySite("03 FISSURES", 5, 3, "A-03", "0.94 G", "12 C", "LOW", "FISSURES"),
        };
        [UnityEngine.Tooltip("행성 A 탐사를 진행시키는 지점 인덱스 (0부터). -1 = 아무 지점")]
        public int precisionSite = 1;
        public float precisionHoldSeconds = 10f;
        [UnityEngine.Tooltip("행성 A 식별 코드 (P2_ScreenData.surveyCode와 같음)")]
        public string surveyCode = "A44202";
        [UnityEngine.Tooltip("확정안 SEQ06 행성 B(KE-447D) 식별 코드")]
        public string planetBCode = "B447D1";
        [UnityEngine.Tooltip("확정안 SEQ07 귀환 연료 부족 오류 코드")]
        public string fuelFaultCode = "SX3852";
        [UnityEngine.Tooltip("확정안 SEQ08 REBOOT 뒤 귀환 코드")]
        public string returnCode = "RT-2751";
        [UnityEngine.Tooltip("예전 SEQ07 전력 슬라이더 퍼즐을 쓸지 (확정안: 쓰지 않음)")]
        public bool useLegacyPowerPuzzle;

        public P1SurveyData PlanetB => visitKe447d ? ke447d : ke447c;

        private static readonly int[,] Altitudes = {{900,1400,2000},{2400,3200,4100},{5200,6800,8500}};
        private static readonly int[,] BurnTimes = {{8,11,15},{12,18,25},{20,27,34}};
        // At the shared 1.5 g boundary use class III. The published table starts at 0.5 g.
        private int MassRow => PlanetB.gravity > 3f ? 2 :
            PlanetB.gravity > 1.5f || (PlanetB.gravity == 1.5f && !boundaryGravityUsesClassII) ? 1 : 0;
        private int SpeedColumn => approachKms < 10 ? 0 : approachKms <= 14 ? 1 : 2;
        public int Altitude => Altitudes[MassRow, SpeedColumn];
        public int Burn => BurnTimes[MassRow, SpeedColumn] + ((usePlanetAForRefuel ? ke442b : PlanetB).Grade >= 3 ? 2 : 0);
    }
}
