using UnityEngine;

namespace Houston.P2
{
    /// <summary>
    /// P2 관제실 컴퓨터 화면이 답하는 내용. 노션 "게임엔진 퍼즐 요소 정리" 기준.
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
        }

        [Header("관리자 터미널 (SEQ01 검색, SEQ04 오류 코드)")]
        public Entry[] vessels;
        public Entry[] errors;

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
}
