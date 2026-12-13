using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Prototip seslerini kodla sentezler: her meyveye kendine özgü, pentatonik dizide
    /// bir konma sesi (rastgele hamleler bile kulağa hoş gelir), vidalı kapak kapanışı
    /// ve yumuşak bir ambiyans. Gerçek ses tasarımı gelince bu klipler dosyalarla değiştirilir.
    /// </summary>
    public sealed class SoundSynth : MonoBehaviour
    {
        private const int Rate = 44100;

        // Do majör pentatonik: C4 D4 E4 G4 A4 C5 D5 E5 G5 A5
        private static readonly float[] Pentatonic =
            { 261.63f, 293.66f, 329.63f, 392.00f, 440.00f, 523.25f, 587.33f, 659.25f, 783.99f, 880.00f };

        private AudioClip[] notes;
        private AudioClip lidClick, softBump, ambience;
        private AudioSource[] pool;
        private int next;

        public static SoundSynth Create(Transform parent)
        {
            var go = new GameObject("Sesler");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<SoundSynth>();
            s.Build();
            return s;
        }

        private void Build()
        {
            notes = new AudioClip[Pentatonic.Length];
            for (int i = 0; i < notes.Length; i++)
                notes[i] = FruitSound(i, Pentatonic[i]);
            lidClick = LidClose();
            softBump = GlassNote("tumsek", 130.81f, 0.35f, 0.35f);
            ambience = Ambience();

            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
            }

            var amb = gameObject.AddComponent<AudioSource>();
            amb.clip = ambience;
            amb.loop = true;
            amb.volume = 0.35f;
            amb.Play();
        }

        public void Note(int color, float volume = 0.6f, float pitch = 1f) =>
            Play(notes[color % notes.Length], volume, pitch);

        public void Lid() => Play(lidClick, 0.85f, Random.Range(0.97f, 1.03f));

        /// <summary>Kapak sesinin içindeki vida "tık"larının zamanları (saniye). JarView animasyonu bunlara uyar.</summary>
        public static readonly float[] LidTicks = { 0.10f, 0.17f, 0.24f };
        public const float LidThunk = 0.32f;

        // ------------------------------------------------------------------ meyve sesleri

        /// <summary>
        /// Her meyvenin kavanoza konarken çıkardığı kendine özgü ses. Hepsi aynı pentatonik
        /// dizide kaldığı için art arda çalınca da kulağa hoş gelir.
        /// 0 çilek, 1 portakal, 2 üzüm, 3 karpuz, 4 limon, 5 kiraz, 6 kivi, 7 şeftali, 8 yaban mersini, 9 armut
        /// </summary>
        private static AudioClip FruitSound(int fruit, float f)
        {
            float seconds = fruit == 7 ? 0.9f : 0.7f;
            int n = (int)(Rate * seconds);
            var data = new float[n];
            var rng = new System.Random(100 + fruit);
            float lp = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                float s;
                switch (fruit)
                {
                    case 0: // çilek: sulu, aşağı kayan yumuşak "plop"
                    {
                        float pf = f * (1.6f - 0.6f * Mathf.Clamp01(t / 0.06f));
                        phase += 2 * Mathf.PI * pf / Rate;
                        s = Mathf.Sin(phase) * Env(t, 0.004f, 9f) + 0.25f * Sine(f * 2f, t) * Env(t, 0.004f, 14f);
                        break;
                    }
                    case 1: // portakal: yuvarlak, lastiksi "bonk"
                    {
                        float pf = f * 0.5f * (1.25f - 0.25f * Mathf.Clamp01(t / 0.04f));
                        phase += 2 * Mathf.PI * pf / Rate;
                        s = Mathf.Sin(phase) * Env(t, 0.003f, 10f) + 0.45f * Sine(f, t) * Env(t, 0.003f, 7f);
                        break;
                    }
                    case 2: // üzüm: taneler gibi art arda üç minik damla
                        s = Pluck(f, t, 16f) + 0.8f * Pluck(f * 1.5f, t - 0.05f, 18f) + 0.6f * Pluck(f * 2f, t - 0.10f, 20f);
                        break;
                    case 3: // karpuz: kabuğa vurulmuş tok, ahşabımsı "tok"
                    {
                        lp += (noise - lp) * 0.08f;
                        s = Sine(f * 0.5f, t) * Env(t, 0.002f, 12f) + 0.5f * Sine(f * 0.5f * 2.7f, t) * Env(t, 0.002f, 25f)
                            + lp * 2.5f * Env(t, 0.001f, 60f);
                        break;
                    }
                    case 4: // limon: parlak, ekşi "zing"
                        s = (Sine(f * 2f, t) + 0.5f * Sine(f * 4f, t) + 0.3f * Sine(f * 6.01f, t)) * Env(t, 0.002f, 7f)
                            * (1f + 0.3f * Mathf.Sin(2 * Mathf.PI * 18f * t));
                        break;
                    case 5: // kiraz: iki kiraz gibi "pıt-pıt"
                        s = Pluck(f * 2f, t, 22f) + 0.9f * Pluck(f * 2f * 1.122f, t - 0.07f, 22f);
                        break;
                    case 6: // kivi: tüylü kabuk, hafif hışırtılı tını
                    {
                        lp += (noise - lp) * 0.35f;
                        s = Sine(f, t) * Env(t, 0.004f, 8f) + lp * 0.35f * Env(t, 0.002f, 20f)
                            + 0.3f * Sine(f * 3f, t) * Env(t, 0.004f, 15f);
                        break;
                    }
                    case 7: // şeftali: kadifemsi, yumuşak "blup"
                        s = (Sine(f, t) + 0.4f * Sine(f * 0.5f, t) + 0.15f * Sine(f * 1.5f, t))
                            * Env(t, 0.03f, 4.5f) * (1f - 0.15f * Mathf.Sin(2 * Mathf.PI * 5f * t));
                        break;
                    case 8: // yaban mersini: minik, tiz marimba "blip"
                        s = Sine(f * 2f, t) * Env(t, 0.002f, 14f) + 0.4f * Sine(f * 2f * 3.93f, t) * Env(t, 0.002f, 40f);
                        break;
                    default: // armut: ahşap marimba
                        s = Sine(f, t) * Env(t, 0.002f, 6f) + 0.5f * Sine(f * 3.93f, t) * Env(t, 0.002f, 22f)
                            + 0.2f * Sine(f * 9.2f, t) * Env(t, 0.002f, 50f);
                        break;
                }
                // Her konuşa kavanozun cam tınısı eşlik eder
                s += 0.18f * Sine(f * 4f, t) * Env(t, 0.003f, 12f);
                data[i] = s * 0.38f;
            }
            Fade(data);
            return Make("meyve" + fruit, data);
        }

        private static float Sine(float f, float t) => Mathf.Sin(2 * Mathf.PI * f * t);

        private static float Env(float t, float attack, float decay) =>
            t < 0f ? 0f : Mathf.Clamp01(t / attack) * Mathf.Exp(-t * decay);

        private static float Pluck(float f, float t, float decay) =>
            t < 0f ? 0f : (Sine(f, t) + 0.3f * Sine(f * 2f, t) * Mathf.Exp(-t * 20f)) * Env(t, 0.002f, decay);

        private static void Fade(float[] data)
        {
            int k = Mathf.Min(data.Length, Rate / 50);
            for (int i = 0; i < k; i++) data[data.Length - 1 - i] *= i / (float)k;
        }

        /// <summary>
        /// Vidalı metal kapağın kapanışı: cama değme şıngırtısı, çevrilirken üç vida tıkı
        /// ve sonunda kapağın sıkıca oturduğu tok bir ses.
        /// </summary>
        private static AudioClip LidClose()
        {
            int n = (int)(Rate * 0.6f);
            var data = new float[n];
            var rng = new System.Random(21);
            float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                lp += (noise - lp) * 0.15f;
                hp = noise - prev; prev = noise;

                // Metal kapak cama değer: metalik kısmi tonlar
                float clink = (Sine(1580f, t) + 0.7f * Sine(2370f, t) + 0.5f * Sine(3810f, t)) * Env(t, 0.001f, 35f) * 0.35f
                              + hp * Env(t, 0.0005f, 120f) * 0.4f;

                // Vida dişi tıkları
                float ticks = 0f;
                for (int k = 0; k < LidTicks.Length; k++)
                {
                    float tt = t - LidTicks[k];
                    if (tt >= 0f) ticks += (hp * 0.6f + Sine(2900f - k * 150f, tt) * 0.4f) * Env(tt, 0.0005f, 140f) * 0.7f;
                }

                // Sıkıca oturma: alçak, tok "tunk"
                float th = t - LidThunk;
                float thunk = th >= 0f
                    ? Sine(190f, th) * Env(th, 0.002f, 22f) * 0.9f + lp * Env(th, 0.001f, 70f) * 1.2f
                      + Sine(1180f, th) * Env(th, 0.001f, 30f) * 0.15f
                    : 0f;

                data[i] = (clink + ticks + thunk) * 0.6f;
            }
            Fade(data);
            return Make("kapak", data);
        }
        public void Bump() => Play(softBump, 0.35f, 1f);

        private void Play(AudioClip clip, float volume, float pitch)
        {
            var src = pool[next];
            next = (next + 1) % pool.Length;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        /// <summary>Cam çanı: temel ton + hafif üst harmonikler, yumuşak sönüm.</summary>
        private static AudioClip GlassNote(string name, float f, float seconds, float bright = 1f)
        {
            int n = (int)(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float attack = Mathf.Clamp01(t / 0.006f);
                float env = attack * Mathf.Exp(-t * 4.2f);
                float s = Mathf.Sin(2 * Mathf.PI * f * t)
                          + 0.30f * bright * Mathf.Sin(2 * Mathf.PI * f * 2f * t) * Mathf.Exp(-t * 6f)
                          + 0.18f * bright * Mathf.Sin(2 * Mathf.PI * f * 2.76f * t) * Mathf.Exp(-t * 11f)
                          + 0.08f * bright * Mathf.Sin(2 * Mathf.PI * f * 5.40f * t) * Mathf.Exp(-t * 18f);
                data[i] = s * env * 0.42f;
            }
            return Make(name, data);
        }

        /// <summary>
        /// 8 saniyelik kesintisiz döngü: yumuşak ped akoru ve ara sıra cırcır böceği.
        /// Frekanslar 8 saniyede tam devir yapacak şekilde seçildi, döngüde çıt sesi olmaz.
        /// </summary>
        private static AudioClip Ambience()
        {
            const float seconds = 8f;
            int n = (int)(Rate * seconds);
            var data = new float[n];
            float[] pad = { 130.875f, 196.0f, 329.625f, 392.0f }; // C3 G3 E4 G4 (1/8 Hz'e yuvarlandı)
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float s = 0f;
                for (int k = 0; k < pad.Length; k++)
                {
                    float lfo = 0.6f + 0.4f * Mathf.Sin(2 * Mathf.PI * (0.125f * (k + 1)) * t + k);
                    s += Mathf.Sin(2 * Mathf.PI * pad[k] * t) * lfo / (k + 1.5f);
                }
                // Cırcır böceği: 4.5 kHz civarı kısa titreşimler, 2 saniyede bir küçük öbek
                float phase = t % 2f;
                float chirp = 0f;
                if (phase > 1.2f && phase < 1.5f)
                {
                    float gate = Mathf.Sin(2 * Mathf.PI * 30f * t) > 0.3f ? 1f : 0f;
                    chirp = Mathf.Sin(2 * Mathf.PI * 4500f * t) * gate * 0.03f;
                }
                data[i] = s * 0.10f + chirp;
            }
            return Make("ambiyans", data);
        }

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
