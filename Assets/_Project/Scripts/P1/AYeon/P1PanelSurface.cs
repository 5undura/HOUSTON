using System.Collections.Generic;
using UnityEngine;

namespace Houston.P1
{
    /// <summary>512px 원본 아틀라스를 공유하는 경사 모서리 판들을 하나의 메시로 만든다.</summary>
    internal static class P1PanelSurface
    {
        public delegate void Plate(float x, float y, float width, float height, float z, Rect tile, float depth = 0);

        public static Mesh Build(Transform root, string name, Matrix4x4 local, Material material,
            Rect dark, Rect trim, System.Action<Plate> draw)
        {
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect tile)
            {
                int i = vertices.Count;
                vertices.Add(local.MultiplyPoint3x4(a)); vertices.Add(local.MultiplyPoint3x4(b));
                vertices.Add(local.MultiplyPoint3x4(c)); vertices.Add(local.MultiplyPoint3x4(d));
                uv.Add(new Vector2(tile.xMin, 512 - tile.yMax) / 512);
                uv.Add(new Vector2(tile.xMax, 512 - tile.yMax) / 512);
                uv.Add(new Vector2(tile.xMax, 512 - tile.yMin) / 512);
                uv.Add(new Vector2(tile.xMin, 512 - tile.yMin) / 512);
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+1);
                triangles.Add(i); triangles.Add(i+3); triangles.Add(i+2);
            }

            // z는 새 상판에서 플레이어 쪽으로 나온 높이. 두께가 있는 부분에는 경사진 옆면을 붙인다.
            void Add(float x, float y, float w, float h, float z, Rect tile, float depth = 0)
            {
                float l = x - w / 2, r = x + w / 2, b = y - h / 2, t = y + h / 2;
                Vector3 a = new Vector3(l,b,z), p = new Vector3(r,b,z);
                Vector3 q = new Vector3(r,t,z), d = new Vector3(l,t,z);
                Quad(a,p,q,d,tile);
                if (depth <= 0) return;
                float s = Mathf.Min(.005f,depth);
                Vector3 bl = new Vector3(l-s,b-s,z-depth), br = new Vector3(r+s,b-s,z-depth);
                Vector3 tr = new Vector3(r+s,t+s,z-depth), tl = new Vector3(l-s,t+s,z-depth);
                Quad(bl,br,p,a,dark); Quad(br,tr,q,p,dark);
                Quad(tr,tl,d,q,trim); Quad(tl,bl,a,d,dark);
            }

            draw(Add);
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)) { layer = root.gameObject.layer };
            part.transform.SetParent(root, false);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return mesh;
        }
    }
}
