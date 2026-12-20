using System;
using System.Collections.Generic;

namespace Houston.P1
{
    // Test_AYeon 전용. 구역 번호는 1부터, 실제 좌표는 000부터 시작한다.
    public sealed partial class P1MissionState
    {
        const int CellSize = 100, MapSize = 10;
        static readonly HashSet<(int, int)> Obstacles = new HashSet<(int, int)>
        {
            (3,1), (10,1),
            (1,2), (3,2), (4,2), (8,2),
            (5,3), (9,3),
            (1,4), (2,4), (3,4), (7,4),
            (2,5), (4,5), (6,5), (7,5), (9,5),
            (7,6), (10,6),
            (2,7), (4,7), (5,7), (6,7), (10,7),
            (1,8), (5,8),
            (1,9), (2,9), (5,9), (7,9),
            (2,10), (3,10), (7,10),
        };

        // C-6에서 시작. 각 목표의 중심을 지난 뒤에만 다음 방향으로 전환한다.
        static readonly (int x, int y)[] EarthRoute =
        {
            (4,6), (5,6), (5,5), (5,4), (4,4), (4,3),
            (3,3), (2,3), (2,2), (2,1), (1,1)
        };

        public int X { get; private set; }
        public int Y { get; private set; }
        public bool GoHeld { get; private set; }
        double fraction;

        public static bool IsObstacle(int column, int number) => Obstacles.Contains((column, number));
        static bool OutsideMap(int x, int y) => x < 1 || y < 1 || x > MapSize || y > MapSize;
        static int Center(int cell) => cell * CellSize - CellSize / 2;

        void CenterOn(int x, int y)
        {
            X = Center(x);
            Y = Center(y);
            fraction = 0;
            SetSector(x, y);
        }

        public void ReleaseGo()
        {
            if (!GoHeld) return;
            GoHeld = false;
            fraction = 0;
            if (Message == "IN TRANSIT") Message = "THRUST COMPLETE";
        }

        void HoldGo(P1Direction direction)
        {
            if (GoHeld) return;
            Heading = direction;
            GoHeld = true;
            Message = "IN TRANSIT";
        }

        bool TickNavigation(float seconds)
        {
            bool automatic = Stage == P1Stage.AutoReturn;
            if (automatic && AtEarth) return TickAutoReturn(seconds);
            if (!automatic && (!CanSteer || Outage))
            {
                ReleaseGo();
                return true;
            }

            if (turnRemaining > 0)
            {
                float turn = Math.Min(turnRemaining, seconds);
                turnRemaining -= turn;
                seconds -= turn;
            }

            // 소수 좌표는 다음 프레임으로 이월한다. 한 프레임에 여러 구역을 지나도 경계마다 판정한다.
            fraction += (double)scenario.navigationSpeed * seconds;
            int distance = (int)Math.Min(2000, Math.Floor(fraction + 1e-6));
            if (distance <= 0) return false;
            fraction = Math.Max(0, fraction - distance);
            while (distance > 0)
            {
                int leg = distance;
                if (automatic)
                {
                    var target = EarthRoute[autoIndex];
                    int dx = Center(target.x) - X, dy = Center(target.y) - Y;
                    Heading = dx > 0 ? P1Direction.East : dx < 0 ? P1Direction.West :
                        dy > 0 ? P1Direction.North : P1Direction.South;
                    leg = Math.Abs(dx) + Math.Abs(dy);
                }

                int sx = Heading == P1Direction.East ? 1 : Heading == P1Direction.West ? -1 : 0;
                int sy = Heading == P1Direction.North ? 1 : Heading == P1Direction.South ? -1 : 0;
                int offset = (sx != 0 ? X : Y) % CellSize;
                int crossing = sx + sy > 0 ? CellSize - offset : offset + 1;
                int step = Math.Min(distance, Math.Min(leg, crossing));
                bool enters = step == crossing;
                int nx = col + sx, ny = row + sy;
                if (enters && (OutsideMap(nx, ny) || IsObstacle(nx, ny)))
                {
                    X += sx * (step - 1);
                    Y += sy * (step - 1);
                    ReleaseGo();
                    if (OutsideMap(nx, ny)) Message = "EDGE OF CHART - HOLD POSITION";
                    else HitObstacle();
                    return true;
                }

                X += sx * step;
                Y += sy * step;
                distance -= step;
                if (enters)
                {
                    SetSector(nx, ny);
                    if (!automatic && EnterSector()) return true;
                }
                if (automatic && step == leg && ++autoIndex == EarthRoute.Length)
                {
                    AtEarth = true;
                    fadeLeft = EngineFadeSeconds;
                    Message = "EARTH ORBIT A-1 - ENGINE SHUTDOWN";
                    return true;
                }
            }
            return true;
        }

        bool EnterSector()
        {
            if (Stage == P1Stage.FlightToA && !outageTriggered && col == OutageX && row == OutageY)
            {
                ReleaseGo();
                CenterOn(OutageX, OutageY);
                outageTriggered = Outage = true;
                Hazards = 0;
                BeginAYeonRecovery();
                Message = "MAIN POWER CUTOFF - FAULT SX6543";
                return true;
            }
            if (Stage == P1Stage.FlightToA && outageTriggered && col == 3 && row == 6)
            {
                ReleaseGo();
                CenterOn(3, 6);
                Hazards = 0;
                Stage = P1Stage.SurveyA;
                Message = "PLANET A IN RANGE - FLY TO SURVEY SITES";
                return true;
            }
            if (Stage == P1Stage.SurveyA)
            {
                observationCode = null;
                HasPhoto = Scanned = false;
                lastScanSite = -1;
                PrecisionHold = 0;
                scanFired = false;
            }
            if (Stage == P1Stage.CourseCorrection && col == 8 && row == 7)
            {
                ReleaseGo();
                CenterOn(8, 7);
                Hazards = 0;
                Stage = P1Stage.SurveyB;
                ErrorRead = false;
                Message = "ORBIT ACQUIRED - PHOTO AND SCAN";
                return true;
            }
            if (Stage == P1Stage.EmergencyRoute && col == 3 && row == 6)
            {
                ReleaseGo();
                CenterOn(3, 6);
                Waypoint1Done = Waypoint2Done = true;
                Shake(.035f, 2.5f);
                boostLeft = 2.5f;
                Message = "GRAVITY ASSIST COMPLETE - REBOOT AVAILABLE";
                return true;
            }
            return false;
        }
    }
}
