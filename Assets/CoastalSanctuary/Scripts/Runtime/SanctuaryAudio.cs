using UnityEngine;

namespace CoastalSanctuary.Runtime
{
    public sealed class SanctuaryAudio : MonoBehaviour
    {
        const int Rate = 24000;
        enum Cue
        {
            Slash, Skill, Hit, Critical, Break, Warning, Chest, Click, Hover, Error,
            Step, WetStep, Hurt, Heal, Ocean, Rain, Sanctuary, Boss, Count
        }

        static SanctuaryAudio bus;
        readonly AudioClip[] clips = new AudioClip[(int)Cue.Count];
        readonly AudioSource[] voices = new AudioSource[6];
        readonly double[] nextPlay = new double[(int)Cue.Count];

        readonly System.Random variation = new();
        SanctuaryWeatherManager weather;
        CampaignBossDirector director;
        AudioSource rain, sanctuary, boss;
        float battleMix;

        public static void SetVolume(float gain)
        {
            if (!Application.isPlaying || SanctuaryPlaytestCapture.Requested || Application.isBatchMode) return;
            gain = Mathf.Clamp01(gain);
            AudioListener.volume = gain * gain;
            if (!bus && gain > 0f) bus = new GameObject("Sanctuary Audio").AddComponent<SanctuaryAudio>();
        }

        public static void PlaySlash(int combo) => Play(Cue.Slash, combo switch { 1 => 1.12f, 2 => .78f, _ => 1f });
        public static void PlaySkillCast(int slot) => Play(Cue.Skill, slot switch { 2 => 1.25f, 3 => 1.5f, 4 => .75f, _ => 1f });
        public static void PlayHit(bool crit) => Play(crit ? Cue.Critical : Cue.Hit);
        public static void PlayStaggerBreak() => Play(Cue.Break);
        public static void PlayBossTelegraph() => Play(Cue.Warning);
        public static void PlayChestOpen() => Play(Cue.Chest);
        public static void PlayUiClick() => Play(Cue.Click);
        public static void PlayTravelChime() => Play(Cue.Heal, 1.25f, .85f);
        public static void PlayUiHover() => Play(Cue.Hover);
        public static void PlayError() => Play(Cue.Error);
        public static void PlayPlayerHurt() => Play(Cue.Hurt);
        public static void PlayHeal() => Play(Cue.Heal);
        public static void PlayFootstep(bool running, bool wet) =>
            Play(wet ? Cue.WetStep : Cue.Step, running ? 1.1f : .94f, running ? 1f : .76f);

        static void Play(Cue cue, float pitch = 1f, float volume = 1f)
        {
            if (!bus || AudioListener.pause || AudioListener.volume <= 0f) return;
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
                if (cue is Cue.Slash or Cue.Skill or Cue.Hit or Cue.Critical or Cue.Hurt or Cue.Step or Cue.WetStep)
                {
                    pitch *= .94f + .12f * (float)bus.variation.NextDouble();
                    volume *= .90f + .20f * (float)bus.variation.NextDouble();
                }
                source.pitch = pitch;
                source.volume = .85f * volume;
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
                Cue.Step or Cue.WetStep => .14f, Cue.Hurt => .23f, Cue.Hover => .06f, Cue.Error => .16f,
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
                    Cue.Heal => .072f * (Bell(440f, t) + Bell(659f, t-.07f) + Bell(988f, t-.14f)),
                    Cue.Hurt => .14f * Wave(196f - 85f*u, t) + .13f * air,
                    Cue.Step => .062f * Wave(122f - 48f*u, t) + .067f * air,
                    Cue.WetStep => .045f * Wave(134f - 45f*u, t) + (.08f + .17f*u) * air + .03f * Bell(765f, t-.025f),
                    Cue.Hover => .034f * Wave(1175f, t),
                    Cue.Error => .065f * Wave(330f - 90f*u, t),
                    Cue.Click => .065f * Wave(960f - 280f*u, t) + .024f * Wave(1440f, t),
                    _ => throw new System.ArgumentOutOfRangeException(nameof(cue))
                };
                float envelope = Mathf.Min(1f, t * 400f) * Mathf.Min(1f, (1f-u) * 9f);
                if (cue != Cue.Chest && cue != Cue.Heal) envelope *= Mathf.Exp((cue is Cue.Warning or Cue.Slash ? -1.4f : -4f) * u);
                pcm[i] = tone * envelope;
            }
            return CreateClip(cue, pcm);
        }

        static AudioClip CreateClip(Cue cue, float[] pcm)
        {
            var clip = AudioClip.Create(cue.ToString(), pcm.Length, 1, Rate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        static float Wave(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Bell(float hz, float t) => t <= 0f ? 0f :
            Wave(hz, t) * Mathf.Min(1f, t * 250f) * Mathf.Exp(-8f * t);

        void Start()
        {
            weather = FindFirstObjectByType<SanctuaryWeatherManager>();
            director = FindFirstObjectByType<CampaignBossDirector>();
            const int samples = 8 * Rate;
            var surf = new float[samples];
            var drops = new float[samples];
            var calm = new float[samples];
            var tense = new float[samples];
            float[] bells = { 440f, 659f, 588f, 494f };
            float[] notes = { 147f, 220f, 294f, 147f, 175f, 220f, 311f, 220f };
            var noise = new System.Random(2204);
            float swell = 0f, foam = 0f, patter = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)Rate;
                float white = (float)noise.NextDouble() * 2f - 1f;
                swell += .018f * (white - swell);
                foam += .24f * (white - foam);
                patter += .6f * ((float)noise.NextDouble() * 2f - 1f - patter);
                float tide = .64f + .23f * Wave(.25f, t) + .13f * Wave(.125f, t);
                surf[i] = tide * (.18f * swell + .046f * foam);
                drops[i] = .055f * patter;

                // WHY: Sustain whole cycles over eight seconds so the harmony loops without a click.
                calm[i] = .019f * Wave(146.875f, t) + .014f * Wave(220f, t)
                    + .011f * tide * Wave(329.625f, t) + .018f * Bell(bells[(int)t / 2], t % 2f);
                float beat = t % .25f;
                float pluck = Bell(notes[(int)(t * 4f) % notes.Length], beat) * Mathf.Min(1f, (.25f - beat) * 100f);
                tense[i] = .029f * Wave(73.375f, t) + .059f * pluck + .016f * Wave(110f, t);
            }

            var ocean = Loop(Cue.Ocean, surf, 1f);
            rain = Loop(Cue.Rain, drops, 0f);
            sanctuary = Loop(Cue.Sanctuary, calm, 1f);
            boss = Loop(Cue.Boss, tense, 0f);
            double start = AudioSettings.dspTime + .1;
            ocean.PlayScheduled(start);
            rain.PlayScheduled(start);
            sanctuary.PlayScheduled(start);
            boss.PlayScheduled(start);
        }

        AudioSource Loop(Cue cue, float[] pcm, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = volume;
            source.clip = clips[(int)cue] = CreateClip(cue, pcm);
            return source;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float intensity = weather ? Mathf.Clamp01(weather.CurrentWeather.rain) : 0f;
            rain.volume = Mathf.MoveTowards(rain.volume, intensity, dt);
            battleMix = Mathf.MoveTowards(battleMix, director && director.IsActive ? 1f : 0f, dt * .65f);
            sanctuary.volume = Mathf.Cos(battleMix * Mathf.PI * .5f);
            boss.volume = Mathf.Sin(battleMix * Mathf.PI * .5f);
        }

        void OnDestroy()
        {
            if (bus == this) bus = null;
            foreach (var clip in clips)
                if (clip) Destroy(clip);
        }
    }
}
