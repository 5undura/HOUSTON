using UnityEngine;

namespace Houston.P1
{
    /// <summary>P1 반복 소리(경보·엔진·방송). Resources/Audio 에 파일이 있으면 그걸 쓰고, 없으면 조용한 대체음.</summary>
    public static class P1Sounds
    {
        public static AudioClip Alarm() => Load("SFX_P1_Alarm_Loop");
        public static AudioClip Engine() => Load("SFX_P1_Engine_Loop");
        public static AudioClip Chatter() => Load("SFX_P1_Announce_Loop");

        static AudioClip Load(string name)
        {
            var c = Resources.Load<AudioClip>("Audio/" + name);
            if (c) return c;
            var e = AudioClip.Create(name, 4410, 1, 44100, false);
            e.SetData(new float[4410], 0);
            return e;
        }
    }
}
