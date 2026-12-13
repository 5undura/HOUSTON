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
        // Notion SEQ05. Site cells are temporary (Notion: coordinates from P2's route navigation, not decided yet).
        // Site 02 readings are Notion's example screen (A-02, 0.94 G, 12 C, LOW, UNKNOWN); the rest are pending.
        public P1SurveySite[] planetASites =
        {
            new P1SurveySite("01 CRATERS", 5, 5, "A-01"),
            new P1SurveySite("02 FLAT PLAIN", 6, 4, "A-02", "0.94 G", "12 C", "LOW", "UNKNOWN"),
            new P1SurveySite("03 FISSURES", 5, 3, "A-03"),
        };
        [UnityEngine.Tooltip("-1 = any site accepted (Notion manual conditions not decided)")]
        public int precisionSite = -1;
        public float precisionHoldSeconds = 10f;
        [UnityEngine.Tooltip("Final survey ID code (same as P2_ScreenData.surveyCode). Empty = [DATA PENDING]")]
        public string surveyCode = "";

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
