using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    public sealed class SanctuaryAudio : MonoBehaviour
    {
        const int Rate = 24000;
        enum Cue { Slash, Skill, Hit, Critical, Break, Warning, Chest, Click, Count }

        static SanctuaryAudio bus;
        readonly AudioClip[] clips = new AudioClip[(int)Cue.Count];
        readonly AudioSource[] voices = new AudioSource[6];
        readonly double[] nextPlay = new double[(int)Cue.Count];

        public static void PlaySlash(int combo) => Play(Cue.Slash, combo switch { 1 => 1.12f, 2 => .78f, _ => 1f });
        public static void PlaySkillCast(int slot) => Play(Cue.Skill, slot switch { 2 => 1.25f, 3 => 1.5f, 4 => .75f, _ => 1f });
        public static void PlayHit(bool crit) => Play(crit ? Cue.Critical : Cue.Hit);
        public static void PlayStaggerBreak() => Play(Cue.Break);
        public static void PlayBossTelegraph() => Play(Cue.Warning);
        public static void PlayChestOpen() => Play(Cue.Chest);
        public static void PlayUiClick() => Play(Cue.Click);

        static void Play(Cue cue, float pitch = 1f)
        {
            if (!Application.isPlaying || AudioListener.pause || AudioListener.volume <= 0f) return;
            if (!bus) bus = new GameObject("Sanctuary Audio").AddComponent<SanctuaryAudio>();
            int index = (int)cue;
            double now = AudioSettings.dspTime;
            if (now < bus.nextPlay[index]) return;

            // WHY: Keep a dedicated warning voice audible through a flurry of hits.
            int start = cue == Cue.Warning ? 0 : 1;
            int end = cue == Cue.Warning ? 1 : bus.voices.Length;
            for (int i = start; i < end; i++)
            {
                var source = bus.voices[i];
                if (source && source.isPlaying) continue;
                if (!source)
                {
                    source = bus.voices[i] = bus.gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 0f;
                }
                if (!bus.clips[index]) bus.clips[index] = Synthesize(cue);
                source.pitch = pitch;
                source.clip = bus.clips[index];
                source.Play();
                bus.nextPlay[index] = now + .035;
                break;
            }
        }

        static AudioClip Synthesize(Cue cue)
        {
            float duration = cue switch
            {
                Cue.Click => .055f, Cue.Slash => .19f, Cue.Hit => .13f, Cue.Critical => .21f,
                Cue.Skill => .37f, Cue.Warning => .49f, Cue.Break => .38f, _ => .64f
            };
            var pcm = new float[Mathf.RoundToInt(Rate * duration)];
            var noise = new System.Random(71 + (int)cue);
            float air = 0f;
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = i / (float)Rate;
                float u = i / (float)(pcm.Length - 1);
                air += .32f * ((float)noise.NextDouble() * 2f - 1f - air);
                float tone = cue switch
                {
                    Cue.Slash => (.31f * air + .034f * Wave(510f - 185f*u, t)) * Mathf.Sin(Mathf.PI*u),
                    Cue.Skill => .09f * Wave(294f + 220f*u, t) + .045f * Wave(440f + 330f*u, t) + .09f * air,
                    Cue.Hit => .135f * Wave(156f - 68f*u, t) + .15f * air,
                    Cue.Critical => .13f * Wave(132f - 58f*u, t) + .043f * Wave(988f, t) + .17f * air,
                    Cue.Break => .11f * Wave(215f - 85f*u, t) + .055f * Wave(1318f, t) + .22f * air,
                    Cue.Warning => .098f * Wave(147f + 42f*u, t) + .068f * Wave(220f + 63f*u, t),
                    Cue.Chest => .078f * (Bell(587f, t) + Bell(740f, t-.085f) + Bell(880f, t-.17f)),
                    _ => .065f * Wave(960f - 280f*u, t) + .024f * Wave(1440f, t)
                };
                float envelope = Mathf.Min(1f, t * 400f) * Mathf.Min(1f, (1f-u) * 9f);
                if (cue != Cue.Chest) envelope *= Mathf.Exp((cue is Cue.Warning or Cue.Slash ? -1.4f : -4f) * u);
                pcm[i] = tone * envelope;
            }
            var clip = AudioClip.Create(cue.ToString(), pcm.Length, 1, Rate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        static float Wave(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Bell(float hz, float t) => t <= 0f ? 0f :
            Wave(hz, t) * Mathf.Min(1f, t * 250f) * Mathf.Exp(-8f * t);

        void OnDestroy()
        {
            if (bus == this) bus = null;
            foreach (var clip in clips)
                if (clip) Destroy(clip);
        }
    }
}
