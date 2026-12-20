using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// P2 관제실 컴퓨터 화면이 답하는 내용. 2026-12-13부터 노션 "HOUSTON — 퍼즐 및 게임 진행 확정안" 기준.
    /// 노션에 아직 없는 값(좌표 숫자 등)은 비워 두면 화면에 [DATA PENDING]으로 나온다.
    /// </summary>
    [CreateAssetMenu(menuName = "HOUSTON/P2 Screen Data", fileName = "P2_ScreenData")]
    public sealed class P2ScreenData : ScriptableObject
    {
        [System.Serializable]
        public sealed class Entry
        {
            [Tooltip("입력과 비교할 글자 (대소문자·공백 무시). 예: HX-12 WREN, SX6543")]
            public string key;
            [TextArea(2, 8)] public string response;
            [Tooltip("이어서 물어볼 게 있을 때(노션 SEQ04: 오류 코드 → 기체 모델 입력) 두 번째 답. 비워 두면 묻지 않는다")]
            [TextArea(2, 8)] public string followUpResponse;
            [Tooltip("두 번째로 입력해야 하는 값 (SEQ04: 기체 모델). 비워 두면 어떤 입력이든 받는다")]
            public string followUpKey;
        }

        [Header("관리자 터미널 (SEQ01 검색, SEQ04 오류 코드)")]
        public Entry[] vessels;
        public Entry[] errors;

        [Header("관리자 터미널 (SEQ05 행성 A 최종 탐사 식별 코드)")]
        [Tooltip("P1 정밀 탐사에서 나오는 식별 코드. 비워 두면 SURVEY 뒤 어떤 입력이든 받는다")]
        public string surveyCode;
        [TextArea(2, 8)] public string surveyResult =
            "PLANET A SURVEY RESULT\nSOME CONDITIONS MET\nHABITABILITY: UNSUITABLE\nNEXT TARGET: PLANET B\n> CHECK ROUTE NAVIGATION";

        [Header("관리자 터미널 SURVEY (확정안: [0] 행성 A A44202, [1] 행성 B B447D1). 비어 있으면 위 surveyCode 하나만 씀")]
        public Entry[] surveys;
        [Header("관리자 터미널 SEARCH 행성 데이터베이스 (확정안 SEQ06 KE-447C / KE-447D)")]
        public Entry[] planets;
        [Header("관리자 터미널 RETURN (확정안 SEQ08 최종 귀환 코드)")]
        public string returnCode;
        [TextArea(2, 8)] public string returnResponse;
        [Tooltip("이 오류 코드를 조회하면 내비가 비상 귀환 경로 입력으로 바뀐다 (확정안 SEQ07)")]
        public string fuelFaultCode;

        [Header("항로 내비 (확정안 SEQ03·05·08)")]
        [Tooltip("행성 A 목적지와 함께 보여 줄 정밀 탐사 후보 지점")]
        [TextArea(2, 6)] public string planetASites;
        [Tooltip("행성 A 탐사 후 경로 이탈 좌표를 넣으면 보여 줄 우회 경로")]
        [TextArea(2, 8)] public string detourRoute;
        [Tooltip("비상 귀환 경로 계산에 넣어야 하는 탐사 식별 코드 (확정안 SEQ08: A44202, B447D1)")]
        public string[] emergencyCodes;
        [TextArea(2, 8)] public string emergencyRoute;

        [Header("항로 내비게이션 (SEQ03 좌표 입력, SEQ05 경로 새로고침)")]
        [Tooltip("P1 현재 좌표. 비워 두면 어떤 입력이든 받는다")]
        public string pilotCoordinate;
        [Tooltip("경로가 뜬 뒤 보여 줄 목적지(행성 A) 좌표")]
        public string destinationCoordinate;
        [TextArea(2, 6)] public string routeNote = "ROUTE LOCKED. RELAY DESTINATION TO PILOT.";
        [TextArea(2, 6)] public string collisionDetail = "OBSTACLE ON CURRENT ROUTE.\nPILOT MUST CHANGE COURSE.";
        [Tooltip("경로 이탈 후 P1의 현재 좌표 (새로고침할 때 P2가 입력해야 함). 비워 두면 어떤 입력이든 받는다")]
        public string driftedCoordinate;
        [Tooltip("경로 새로고침 뒤 P1에게 알려 줄 새 좌표")]
        public string revisedCoordinate;
        [Tooltip("SEQ05 탐사 결과 뒤 내비에 뜨는 다음 목적지(행성 B) 좌표")]
        public string nextDestinationCoordinate;

        public static string Normalize(string s) =>
            string.IsNullOrEmpty(s) ? "" : s.Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");

        public static Entry Find(Entry[] list, string input)
        {
            if (list == null) return null;
            string n = Normalize(input);
            foreach (var e in list)
                if (e != null && Normalize(e.key) == n) return e;
            return null;
        }

        public static string OrPending(string v) => string.IsNullOrWhiteSpace(v) ? "[DATA PENDING]" : v;
    }

    /// <summary>P2 화면끼리 공유하는 진행 상태 (터미널 → 내비 → 업링크). 확정안 SEQ05~08</summary>
    public static class P2Progress
    {
        public static int Surveys;             // 비트: 1 = 행성 A, 2 = 행성 B
        public static bool FuelFaultSeen;      // ERROR SX3852 조회
        public static bool ReturnAuthorized;   // RETURN RT-2751
        public static bool ReturnSignalSent;   // 업링크 레버로 귀환 신호 전송
        public static bool PilotLost;          // 터미널 PILOT LOST (조종사가 무전으로 기체를 잃었다고 알림 → 엔딩 02)
        // 생체 모니터 SHIP SYSTEMS 칸용 (2026-12-20 플레이테스트: 끝까지 "--") — 관제실이 터미널·항로 화면으로 알게 된 것만
        public static bool PowerFault;         // 전원 오류(기체 모델을 묻는 오류) 조회
        public static bool PowerGuided;        // 기체 모델 확인 → 복구 절차 전달
        public static bool RouteSet;           // 항로 화면에 조종사 좌표 → 항로
        public static bool EmergencyRoute;     // E-07 비상 항로 계산
        public static event System.Action Changed;
        public static void Notify() => Changed?.Invoke();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Reset(); Changed = null; }

        /// <summary>R 재시작 때 진행을 처음으로 (2026-12-18 리뷰: 재시작해도 PILOT LOST·귀환 신호가 남아 바로 엔딩이 떴음)</summary>
        public static void Reset() { Surveys = 0; FuelFaultSeen = ReturnAuthorized = ReturnSignalSent = PilotLost = PowerFault = PowerGuided = RouteSet = EmergencyRoute = false; P2Uplink.OpenUntil = -1f; }
    }
}
