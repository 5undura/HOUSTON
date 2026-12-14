using UnityEngine;

namespace Houston.P1
{
    /// <summary>사진과 조작부는 왼쪽, 탐사 기록은 오른쪽 세로 화면에 배치한다.</summary>
    [DisallowMultipleComponent]
    public sealed class P1CameraPanel : MonoBehaviour
    {
        // build_p1_camera.py 원본의 앞면 기준 미터 단위
        const float PhotoX = -.32f, DataX = .384f, DataY = .015f;
        const float Width = .536f, Height = 1.054f;
        static readonly Rect Metal = new Rect(386, 2, 124, 124);
        static readonly Rect Trim = new Rect(385, 129, 62, 62);
        static readonly Rect Dark = new Rect(450, 130, 60, 60);
        Mesh fascia;

        public static void Install()
        {
            var panel = GameObject.Find("P1_CameraPanel_01");
            if (!panel || panel.GetComponent<P1CameraPanel>()) return;
            var root = panel.transform;
            var shoot = root.Find("Button_Shoot");
            var delete = root.Find("Button_Delete");
            var scan = root.Find("Button_Scan");
            var data = root.Find("Screen_ScanData");
            var sensor = root.Find("Screen_Sensor");
            if (!shoot || !delete || !scan || !data || !sensor ||
                !shoot.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.sharedMaterial) return;

            // 버튼 두 개와 위·아래 화면의 피벗으로 패널의 실제 방향과 배율을 구한다.
            Vector3 right = (delete.position - shoot.position) / .30f;
            Vector3 up = (sensor.position - data.position) / .76f;
            Vector3 front = Vector3.Cross(up, right).normalized * right.magnitude;
            if (front.sqrMagnitude == 0) return;
            Vector3 origin = (shoot.position + delete.position) / 2 - right * PhotoX + up * .05f;
            var deck = new Matrix4x4(right, up, front, new Vector4(origin.x, origin.y, origin.z, 1));
            var panelView = panel.AddComponent<P1CameraPanel>();
            panelView.fascia = P1PanelSurface.Build(root, "CameraDeck", root.worldToLocalMatrix * deck,
                renderer.sharedMaterial, Dark, Trim, Draw);

            sensor.gameObject.SetActive(false);
            for (int i = 1; i <= 3; i++)
            {
                var lamp = root.Find("Light_Sensor_0" + i);
                if (lamp) lamp.gameObject.SetActive(false);
            }
            shoot.position += front * .036f;
            delete.position += front * .036f;
            scan.position = origin + right * PhotoX - up * .285f + front * .038f;
            scan.localScale *= 1.28f;

            // FBX의 세로축이 로컬 Y 또는 Z일 수 있다. 캔버스를 붙이기 전에 화면 자체를 늘린다.
            data.position = origin + right * DataX + up * DataY + front * .048f;
            Vector3 scale = data.localScale;
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 unit = Vector3.zero;
                unit[axis] = 1;
                Vector3 dir = data.TransformDirection(unit);
                if (Mathf.Abs(Vector3.Dot(dir, right.normalized)) > .9f) scale[axis] *= Width / .4f;
                if (Mathf.Abs(Vector3.Dot(dir, up.normalized)) > .9f) scale[axis] *= Height / .24f;
            }
            data.localScale = scale;
        }

        static void Draw(P1PanelSurface.Plate plate)
        {
            // 옛 센서와 하단 화면의 돌출 테두리, CAM 인쇄와 방향키 중앙부는 본체에 합쳐져 있다.
            plate(DataX,DataY,.636f,1.154f,.036f,Dark,.036f);
            plate(DataX,DataY,.620f,1.138f,.045f,Trim,.009f);
            plate(DataX,DataY,Width+.024f,Height+.024f,.047f,Dark,.002f);
            plate(-.334f,-.261f,.775f,.597f,.034f,Metal,.034f);
            plate(PhotoX,-.05f,.607f,.146f,.036f,Dark,.002f);
            plate(PhotoX,-.285f,.221f,.220f,.038f,new Rect(276,155,48,48),.004f);
            plate(PhotoX,-.463f,.263f,.092f,.036f,new Rect(215,170,60,22));
        }

        void OnDestroy()
        {
            if (fascia) Destroy(fascia);
        }
    }
}
