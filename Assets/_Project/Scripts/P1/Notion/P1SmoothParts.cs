using System.Reflection;
using UnityEngine;

namespace Houston.P1
{
    /// <summary>
    /// 수리판 스위치·노브·슬라이더·전선이 순간이동하지 않고 부드럽게 움직이게 한다.
    /// P1RepairPart가 위치를 바꾸면 그걸 새 목표로 보고 따라간다(원본 코드는 그대로).
    /// </summary>
    public sealed class P1SmoothParts : MonoBehaviour
    {
        static readonly FieldInfo MeshField = typeof(P1RepairPart).GetField("movingMesh", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo CableField = typeof(P1RepairPart).GetField("cable", BindingFlags.NonPublic | BindingFlags.Instance);

        public static void Attach()
        {
            foreach (var p in FindObjectsByType<P1RepairPart>(FindObjectsInactive.Include))
            {
                if (MeshField?.GetValue(p) is Transform m && m && !m.GetComponent<P1SmoothTransform>()) m.gameObject.AddComponent<P1SmoothTransform>();
                if (CableField?.GetValue(p) is LineRenderer l && l && !l.GetComponent<P1SmoothCable>()) l.gameObject.AddComponent<P1SmoothCable>();
            }
        }
    }

    /// <summary>바깥 코드가 정한 위치·회전을 목표로 삼아 스프링처럼 따라간다.</summary>
    public sealed class P1SmoothTransform : MonoBehaviour
    {
        Vector3 shownPos, targetPos; Quaternion shownRot, targetRot;
        bool init;

        void LateUpdate()
        {
            var t = transform;
            if (!init) { shownPos = targetPos = t.localPosition; shownRot = targetRot = t.localRotation; init = true; return; }
            if (t.localPosition != shownPos) targetPos = t.localPosition;
            if (t.localRotation != shownRot) targetRot = t.localRotation;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
            shownPos = Vector3.Lerp(shownPos, targetPos, k);
            shownRot = Quaternion.Slerp(shownRot, targetRot, k);
            t.localPosition = shownPos; t.localRotation = shownRot;
        }
    }

    /// <summary>전선 끝이 새 단자로 휘어지며 옮겨 간다.</summary>
    public sealed class P1SmoothCable : MonoBehaviour
    {
        LineRenderer line;
        Vector3 start, shownEnd, targetEnd;
        bool init, wasEnabled;
        const int Seg = 10;

        void Awake() { line = GetComponent<LineRenderer>(); }

        void LateUpdate()
        {
            if (!line || !line.enabled) { wasEnabled = false; return; }
            if (line.positionCount == 2)
            {
                start = line.GetPosition(0);
                targetEnd = line.GetPosition(1);
                if (!init || !wasEnabled) { shownEnd = targetEnd; init = true; }
            }
            wasEnabled = true;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 10f);
            shownEnd = Vector3.Lerp(shownEnd, targetEnd, k);
            // 처지는 곡선 (전선이 늘어진 느낌)
            line.positionCount = Seg + 1;
            float sag = 0.025f + Vector3.Distance(shownEnd, targetEnd) * 0.5f;
            // 패널 앞면 쪽으로 띄워서 그린다(단자 중심이 패널 안쪽에 있어 그냥 그리면 묻힘)
            Vector3 n = transform.parent ? transform.parent.forward : Vector3.zero;
            for (int i = 0; i <= Seg; i++)
            {
                float u = i / (float)Seg, arc = Mathf.Sin(u * Mathf.PI);
                line.SetPosition(i, Vector3.Lerp(start, shownEnd, u) + n * (0.035f + arc * 0.03f) + Vector3.down * arc * sag);
            }
        }
    }
}
