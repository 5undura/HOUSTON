using System.Collections.Generic;
using UnityEngine;

namespace Houston.P1
{
    /// <summary>항법 콘솔의 경사진 책상 위에 기존 재질로 조작판과 키를 조립한다.</summary>
    public sealed class P1NavDeck : MonoBehaviour
    {
        // build_p1_nav.py 기준 미터 단위. 세 판의 위아래와 판 사이 간격을 공유한다.
        const float Left = -.750f, Wide = .404f, Narrow = .228f, Gap = .048f;
        const float Numbers = Left + Wide / 2, Letters = Left + Wide + Gap + Narrow / 2;
        const float Compass = Left + Wide + Narrow + 2 * Gap + Wide / 2;
        const float Pitch = .09f, RowTop = .12f, CompassY = -.013f;
        const string Keys = "1234567890";
        public const string Sectors = "ABCDEFGH";

        // T_P1_NavConsole_01_Text 아틀라스에서 가져온 부위 (512px, 왼쪽 위 기준).
        static readonly Rect Rust = new Rect(258, 426, 59, 59);
        static readonly Rect Metal = new Rect(387, 427, 26, 25);
        static readonly Rect Recess = new Rect(51, 16, 111, 104);
        static readonly Rect Ink = new Rect(419, 429, 24, 20);
        static readonly Rect KeyTop = new Rect(259, 364, 5, 23);
        static readonly Rect KeySide = new Rect(451, 459, 24, 23);
        static readonly Rect Rim = new Rect(385, 458, 27, 25);
        static readonly Rect Screw = new Rect(4, 4, 11, 11);

        readonly List<Mesh> owned = new List<Mesh>();
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> faces = new List<int>();
        Matrix4x4 desk, local;
        Transform one;

        public void Assemble(Transform first, Transform second, Transform fifth)
        {
            one = first;
            // 1, 2, 5번 피벗에서 책상 좌표계를 복원한다. 모델의 배치, 회전, 축척을 따른다.
            Vector3 right = (second.position - one.position) / .087f;
            Vector3 up = (one.position - fifth.position) / .09f;
            Vector3 front = Vector3.Cross(up, right).normalized * right.magnitude;
            Vector3 center = one.position + right * .58f - up * .06f;
            desk = new Matrix4x4(right, up, front, new Vector4(center.x, center.y, center.z, 1));
            BuildPlates();

            for (int i = 0; i < 12; i++)
            {
                string id = i < 10 ? Keys[i].ToString() : i == 10 ? "Clear" : "Enter";
                var key = transform.Find("NavKey_" + id);
                if (!key) continue;
                Place(key, Numbers + (i % 4 - 1.5f) * Pitch, RowTop - i / 4 * Pitch);
                if (i >= 10) PrintKey(key, i == 10 ? "CLR" : "ENT");
            }
            for (int i = 0; i < Sectors.Length; i++)
            {
                string letter = Sectors[i].ToString();
                var key = Part("NavKey_" + letter);
                key.localRotation = one.localRotation;
                key.localScale = one.localScale;
                Place(key, Letters + (i % 2 - .5f) * Pitch, RowTop - i / 2 * Pitch);
                PrintKey(key, letter);
            }

            Place(transform.Find("Button_N"), Compass, CompassY + .12f);
            Place(transform.Find("Button_S"), Compass, CompassY - .12f);
            Place(transform.Find("Button_W"), Compass - .12f, CompassY);
            Place(transform.Find("Button_E"), Compass + .12f, CompassY);
            // P1NotionFlight가 나중에 붙으면 이동한 방향키의 중앙에 직접 생성한다.
            Place(transform.Find("Button_Move"), Compass, CompassY);
        }

        void Place(Transform key, float x, float y)
        {
            if (key) key.position = desk.MultiplyPoint3x4(new Vector3(x, y, 0));
        }

        Transform Part(string id)
        {
            var part = new GameObject(id, typeof(MeshFilter), typeof(MeshRenderer)) { layer = one.gameObject.layer };
            part.transform.SetParent(transform, false);
            part.GetComponent<MeshRenderer>().sharedMaterial = one.GetComponent<MeshRenderer>().sharedMaterial;
            return part.transform;
        }

        void BuildPlates()
        {
            var deck = Part("NavPlates");
            local = deck.worldToLocalMatrix * desk;
            // 가려야 하는 기존 인쇄 부분만 덮고, 하단 경고띠와 오른쪽 STATUS 표시는 살린다.
            Face(-.164f, .006f, 1.192f, .438f, .0015f, Rust);
            // 원본 NAV 글자 하단이 경고띠까지 걸쳐 있어 글자가 없는 오른쪽 패턴을 이어 붙인다.
            Face(-.4f, -.229f, .8f, .032f, .0016f, new Rect(256, 148, 256, 10));
            float divider = Compass + Wide / 2 + Gap;
            Face(divider, 0, .008f, .408f, .002f, Ink);
            Plate(Numbers, Wide);
            Plate(Letters, Narrow);
            Plate(Compass, Wide);
            Face(Numbers, -.146f, .142f, .066f, .006f, new Rect(99, 133, 49, 22));
            Finish(deck);
        }

        void Plate(float x, float width)
        {
            Face(x, 0, width, .412f, .002f, Ink);
            Face(x, .002f, width - .008f, .400f, .003f, Metal);
            Face(x, 0, width - .024f, .380f, .004f, Recess);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Face(x + i * (width / 2 - .019f), j * .183f, .023f, .023f, .005f, Screw);
        }

        // 숫자와 같은 메시 높이와 5행 도트 인쇄. UI나 별도 발광색 없이 조명과 누름 효과를 공유한다.
        void PrintKey(Transform key, string text)
        {
            Matrix4x4 basis = desk;
            Vector3 origin = key.position;
            basis.SetColumn(3, new Vector4(origin.x, origin.y, origin.z, 1));
            local = key.worldToLocalMatrix * basis;
            const float r = .033f, depth = .026f;
            var a = new Vector3(-r, -r, 0); var b = new Vector3(r, -r, 0);
            var c = new Vector3(r, r, 0); var d = new Vector3(-r, r, 0);
            var rise = Vector3.forward * depth;
            Quad(a, b, b + rise, a + rise, KeySide);
            Quad(b, c, c + rise, b + rise, KeySide);
            Quad(c, d, d + rise, c + rise, KeySide);
            Quad(d, a, a + rise, d + rise, KeySide);
            Face(0, 0, 2 * r, 2 * r, depth, Rim);
            Face(0, .001f, .061f, .060f, depth + .0003f, KeyTop);
            int cells = text.Length - 1;
            foreach (char letter in text) cells += Glyph(letter).Length / 5;
            float w = Mathf.Min(.009f, .055f / cells);
            float start = -cells * .5f;
            float h = text.Length == 1 ? .0084f : .0066f;
            for (int n = 0; n < text.Length; n++)
            {
                string bits = Glyph(text[n]);
                int columns = bits.Length / 5;
                float x = (start + columns * .5f) * w;
                start += columns + 1;
                for (int i = 0; i < bits.Length; i++)
                    if (bits[i] == '1')
                        Face(x + (i % columns - (columns - 1) * .5f) * w,
                            .001f + (2 - i / columns) * h, w, h, depth + .0007f, Ink);
            }
            Finish(key);
        }

        static string Glyph(char c) => c switch
        {
            'A' => "010101111101101", 'B' => "11101001111010011110",
            'C' => "111100100100111", 'D' => "11101001100110011110",
            'E' => "111100111100111", 'F' => "111100111100100",
            'G' => "11111000101110011111", 'H' => "101101111101101",
            'L' => "100100100100111", 'R' => "110101110101101",
            'N' => "10011101101110111001", 'T' => "111010010010010",
            _ => ""
        };

        void Face(float x, float y, float width, float height, float z, Rect tile)
        {
            float l = x - width / 2, r = x + width / 2, b = y - height / 2, t = y + height / 2;
            Quad(new Vector3(l,b,z), new Vector3(r,b,z), new Vector3(r,t,z), new Vector3(l,t,z), tile);
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect tile)
        {
            int i = vertices.Count;
            vertices.Add(local.MultiplyPoint3x4(a)); vertices.Add(local.MultiplyPoint3x4(b));
            vertices.Add(local.MultiplyPoint3x4(c)); vertices.Add(local.MultiplyPoint3x4(d));
            uv.Add(new Vector2(tile.xMin, 512 - tile.yMax) / 512);
            uv.Add(new Vector2(tile.xMax, 512 - tile.yMax) / 512);
            uv.Add(new Vector2(tile.xMax, 512 - tile.yMin) / 512);
            uv.Add(new Vector2(tile.xMin, 512 - tile.yMin) / 512);
            faces.Add(i); faces.Add(i + 2); faces.Add(i + 1);
            faces.Add(i); faces.Add(i + 3); faces.Add(i + 2);
        }

        void Finish(Transform part)
        {
            var mesh = new Mesh { name = part.name };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(faces, 0);
            mesh.RecalculateNormals();
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            owned.Add(mesh);
            vertices.Clear(); uv.Clear(); faces.Clear();
        }

        void OnDestroy()
        {
            foreach (var mesh in owned) if (mesh) Destroy(mesh);
        }
    }
}
