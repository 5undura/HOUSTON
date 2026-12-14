using UnityEngine;

namespace Houston.P1
{
    /// <summary>기존 시스템 PC의 키와 콜라이더를 유지하고 경사 상판만 재배치한다.</summary>
    [DisallowMultipleComponent]
    public sealed class P1SystemDeck : MonoBehaviour
    {
        const float DisplayX = -.506f, PadX = .044f, RestartX = .576f;
        // 본체에 합쳐진 옛 화면 테두리(30 mm)와 상태등 인쇄를 덮는다.
        const float Top = .032f;
        static readonly string[] Keys = { "1","2","3","4", "5","6","7","8", "9","0","Clear","Enter" };
        static readonly string[] Lamps = { "Light_Power", "Light_Comm", "Light_Camera", "Light_Move" };

        // T_P1_SystemPC_01_Text의 픽셀 영역 (좌상단 기준).
        static readonly Rect Steel = new Rect(386,162,60,60);
        static readonly Rect Trim = new Rect(385,225,30,30);
        static readonly Rect Dark = new Rect(417,225,30,30);
        static readonly Rect Well = new Rect(149,59,121,84);
        static readonly Rect Screw = new Rect(4,164,13,13);
        Mesh fascia;

        public static void Install()
        {
            var pc = GameObject.Find("P1_SystemPC_01");
            if (!pc || pc.GetComponent<P1SystemDeck>()) return;
            Transform root = pc.transform;
            var keys = System.Array.ConvertAll(Keys, id => root.Find("Key_" + id));
            var screen = root.Find("Screen_Error");
            var restart = root.Find("Button_Restart");
            if (!screen || !restart || System.Array.Exists(keys, key => !key)
                || !keys[0].TryGetComponent<MeshRenderer>(out var renderer) || !renderer.sharedMaterial) return;

            // build_p1_syspc.py 원본 키 피치와 피벗을 기준으로 경사면의 좌표계를 복원한다.
            Vector3 right = (keys[1].position - keys[0].position) / .1f;
            Vector3 up = (keys[0].position - keys[4].position) / .1f;
            Vector3 front = Vector3.Cross(up, right).normalized * right.magnitude;
            if (front.sqrMagnitude == 0) return;
            Vector3 center = keys[0].position + right * .30f - up * .02f;
            var desk = new Matrix4x4(right, up, front, new Vector4(center.x, center.y, center.z, 1));
            var deck = pc.AddComponent<P1SystemDeck>();
            deck.Build(root.worldToLocalMatrix * desk * Matrix4x4.Translate(Vector3.forward * Top), renderer.sharedMaterial);

            foreach (string name in Lamps)
            {
                var lamp = root.Find(name);
                if (lamp) lamp.gameObject.SetActive(false);
            }

            screen.localScale *= 1.55f;
            screen.position = desk.MultiplyPoint3x4(new Vector3(DisplayX, 0, Top + .009f));
            for (int i = 0; i < keys.Length; i++)
            {
                float x = PadX + (i % 4 - 1.5f) * .1f;
                keys[i].position = desk.MultiplyPoint3x4(new Vector3(x, .04f - i / 4 * .095f, Top + .009f));
                if (i >= 4) continue;
                var digit = root.Find("CodeDigit_0" + (i + 1));
                if (digit) digit.position = desk.MultiplyPoint3x4(new Vector3(x, .146f, Top + .009f));
            }
            restart.position = desk.MultiplyPoint3x4(new Vector3(RestartX, .023f, Top + .008f));
            restart.localScale *= 1.15f;
        }

        void Build(Matrix4x4 local, Material material)
        {
            fascia = P1PanelSurface.Build(transform, "SystemDeck", local, material, Dark, Trim, Draw);
        }

        static void Draw(P1PanelSurface.Plate Plate)
        {
            Plate(0,0,1.69f,.49f,0,Steel,Top);
            for (int n = -1; n <= 1; n++)
                Plate(n*.56f,-.226f,.56f,.034f,.001f,new Rect(2,450,250,21));
            Plate(DisplayX,0,.514f,.395f,.008f,Trim,.008f);
            Plate(DisplayX,0,.455f,.347f,.009f,Dark);
            Plate(PadX,0,.46f,.415f,.004f,Dark,.004f);
            Plate(PadX,0,.45f,.405f,.008f,Trim,.004f);
            Plate(PadX,0,.414f,.383f,.009f,Well);
            Plate(PadX,.094f,.414f,.009f,.010f,Dark);
            foreach (int side in new[] { -1, 1 })
            {
                Plate(DisplayX + side*.24f,.181f,.026f,.026f,.009f,Screw);
                Plate(DisplayX + side*.24f,-.181f,.026f,.026f,.009f,Screw);
                Plate(side*.818f,.216f,.036f,.036f,.001f,Screw);
            }
            Plate(.337f,0,.014f,.393f,.001f,Dark);
            Plate(.348f,0,.006f,.393f,.001f,Trim);
            Plate(RestartX,.046f,.26f,.248f,.008f,new Rect(410,39,83,81),.008f);
            Plate(RestartX,-.144f,.305f,.072f,.001f,new Rect(405,123,90,23));
        }

        void OnDestroy()
        {
            if (fascia) Destroy(fascia);
        }
    }
}
