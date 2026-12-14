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
            levelDone = Fanfare();
            levelOpen = Opening();
            // Müzik uzun olduğu için ayrı iş parçacığında üretilir; oyun beklemeden açılır
            musicTask = System.Threading.Tasks.Task.Run(MusicSamples);

            pool = new AudioSource[10];
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
            }

            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.volume = 0.28f; // meyve ve kapak seslerini bastırmasın
            music.mute = !MusicOn;
        }

        private System.Threading.Tasks.Task<float[]> musicTask;
        private bool musicPaused;

        private void Update()
        {
            if (musicTask == null || !musicTask.IsCompleted) return;
            if (musicTask.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
            {
                ambience = Make("muzik", musicTask.Result);
                music.clip = ambience;
                music.Play();
                if (musicPaused) music.Pause();
            }
            else Debug.LogException(musicTask.Exception);
            musicTask = null;
        }

        // ------------------------------------------------------------------ ayarlar

        private const string MusicKey = "ayar_muzik", SfxKey = "ayar_efekt";
        private AudioSource music;

        /// <summary>Arka plan müziği açık mı? Seçim kaydedilir, oyun yeniden açılınca hatırlanır.</summary>
        public bool MusicOn
        {
            get => PlayerPrefs.GetInt(MusicKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(MusicKey, value ? 1 : 0);
                PlayerPrefs.Save();
                if (music != null) music.mute = !value;
            }
        }

        /// <summary>Oyun duraklatılınca müzik yerinde durur, devam edince kaldığı yerden sürer.</summary>
        public void SetPaused(bool paused)
        {
            musicPaused = paused;
            if (music == null) return;
            if (paused) music.Pause();
            else music.UnPause();
        }

        /// <summary>Meyve, kavanoz ve kapak sesleri açık mı? Seçim kaydedilir.</summary>
        public bool SfxOn
        {
            get => PlayerPrefs.GetInt(SfxKey, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(SfxKey, value ? 1 : 0);
                PlayerPrefs.Save();
                if (!value && pool != null) foreach (var p in pool) p.Stop();
            }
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

        /// <summary>Bölüm bitti: parlak, yükselen kutlama melodisi. Müzik bu sırada hafifçe kısılır.</summary>
        public void LevelComplete()
        {
            if (levelDone == null) levelDone = Fanfare();
            Play(levelDone, 0.9f, 1f);
            if (SfxOn) duckUntil = Time.unscaledTime + levelDone.length * 0.8f;
        }

        /// <summary>Yeni bölüm açıldı: yumuşak bir esinti ve iki notalı "hazır" çanı.</summary>
        public void LevelStart()
        {
            if (levelOpen == null) levelOpen = Opening();
            Play(levelOpen, 0.75f, 1f);
        }

        private AudioClip levelDone, levelOpen;
        private float duckUntil;

        private void LateUpdate()
        {
            if (music == null) return;
            // Kutlama sesi çalarken müzik geri çekilir, sonra yavaşça eski seviyesine döner
            float want = Time.unscaledTime < duckUntil ? 0.10f : 0.28f;
            music.volume = Mathf.MoveTowards(music.volume, want, Time.unscaledDeltaTime * 0.35f);
        }

        /// <summary>
        /// Bölüm sonu kutlaması (yaklaşık 3 sn): Do majörde hızla yükselen çan arpeji,
        /// ardından sıcak bir akor, üstünde ışıltılı yüksek tınılar. Müzikle aynı tonda.
        /// </summary>
        private static AudioClip Fanfare()
        {
            int n = (int)(Rate * 3.2f);
            var data = new float[n];
            // Yükselen arpej: C5 E5 G5 C6 E6, son nota uzun
            int[] run = { 72, 76, 79, 84, 88 };
            for (int i = 0; i < run.Length; i++)
            {
                float start = i * 0.11f;
                bool last = i == run.Length - 1;
                AddOnce(data, start, last ? 2.6f : 1.2f, Midi(run[i]), Bell, last ? 0.30f : 0.22f);
                AddOnce(data, start, 0.8f, Midi(run[i] - 12), Kalimba, 0.12f);
            }
            // Sıcak çözüm akoru (Cmaj9): ped + kalimba
            float chordAt = run.Length * 0.11f;
            foreach (int m in new[] { 48, 55, 64, 67, 71, 74 })
                AddOnce(data, chordAt, 2.6f, Midi(m), Pad, 0.06f);
            AddOnce(data, chordAt, 1.2f, Midi(36), Bass, 0.22f);
            // Işıltı: rastgele çok yüksek, kısa çan tınıları (pentatonik)
            var rng = new System.Random(77);
            int[] sparkle = { 91, 93, 96, 98, 100, 103 };
            for (int i = 0; i < 14; i++)
            {
                float at = chordAt + 0.05f + i * 0.09f + (float)rng.NextDouble() * 0.05f;
                AddOnce(data, at, 0.6f, Midi(sparkle[rng.Next(sparkle.Length)]), Bell, 0.05f * (1f - i / 16f));
            }
            Normalize(data, 0.8f);
            Fade(data);
            return Make("bolum_bitti", data);
        }

        /// <summary>
        /// Bölüm açılışı (yaklaşık 1.6 sn): yükselen yumuşak bir esinti (filtreli gürültü)
        /// ve onun ucunda G5 → C6 iki notalı cam çanı.
        /// </summary>
        private static AudioClip Opening()
        {
            int n = (int)(Rate * 1.6f);
            var data = new float[n];
            var rng = new System.Random(5);
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)(rng.NextDouble() * 2 - 1);
                // Filtre zamanla açılır: esinti yükseliyormuş gibi
                float k = Mathf.Lerp(0.01f, 0.12f, Mathf.Clamp01(t / 0.45f));
                lp += (noise - lp) * k;
                lp2 += (lp - lp2) * k;
                float env = Mathf.Clamp01(t / 0.35f) * Mathf.Exp(-Mathf.Max(0f, t - 0.35f) * 6f);
                data[i] = lp2 * env * 1.6f;
            }
            AddOnce(data, 0.30f, 1.2f, Midi(79), Bell, 0.22f);
            AddOnce(data, 0.30f, 1.0f, Midi(67), Kalimba, 0.10f);
            AddOnce(data, 0.48f, 1.1f, Midi(84), Bell, 0.26f);
            AddOnce(data, 0.48f, 1.1f, Midi(72), Kalimba, 0.10f);
            Normalize(data, 0.7f);
            Fade(data);
            return Make("bolum_acildi", data);
        }

        /// <summary>Yumuşak cam/çelik çan: hızlı vuruş, uzun parlak sönüm, uyumsuz olmayan üst tonlar.</summary>
        private static float Bell(float f, float t, float len)
        {
            float env = Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 2.4f) * Mathf.Clamp01((len - t) / 0.2f);
            return (Sine(f, t) + 0.45f * Sine(f * 2f, t) * Mathf.Exp(-t * 3f)
                    + 0.25f * Sine(f * 3f, t) * Mathf.Exp(-t * 6f) + 0.12f * Sine(f * 4.2f, t) * Mathf.Exp(-t * 12f)) * env;
        }

        /// <summary>Döngüsüz tampona nota ekler (taşan kısım kesilir).</summary>
        private static void AddOnce(float[] data, float start, float len, float f, Voice voice, float amp)
        {
            int s0 = Mathf.RoundToInt(start * Rate), count = (int)(len * Rate);
            for (int i = 0; i < count && s0 + i < data.Length; i++)
                if (s0 + i >= 0) data[s0 + i] += voice(f, i / (float)Rate, len) * amp;
        }

        private static void Normalize(float[] data, float level)
        {
            float peak = 0f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            if (peak <= 0f) return;
            float g = level / peak;
            for (int i = 0; i < data.Length; i++) data[i] = (float)System.Math.Tanh(data[i] * g * 1.1f) * 0.92f;
        }

        private void Play(AudioClip clip, float volume, float pitch)
        {
            if (!SfxOn) return;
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
        /// Rahatlatıcı yaz müziği: 72 BPM, 8 ölçülük kesintisiz döngü (yaklaşık 27 saniye).
        /// Yumuşak ped akorları, kalimba benzeri arpejler, sakin bir melodi ve hafif bas.
        /// Akorlar Do majör içinde kalır; meyve sesleri de aynı pentatonik dizide olduğu
        /// için oyun sesleri müzikle uyumludur. Notalar döngü sonunda başa sarılarak yazılır,
        /// böylece döngü noktasında kesinti ya da çıt sesi olmaz. Tamamen kodla üretilir.
        /// </summary>
        private static float[] MusicSamples()
        {
            const float bpm = 72f;
            const float beat = 60f / bpm, bar = beat * 4f;
            const int bars = 8;
            int n = (int)(Rate * bar * bars);
            var data = new float[n];

            // Akor kökleri ve tonları (MIDI): Cmaj7, Am7, Fmaj7, G6, Cmaj7, Em7, Fmaj7, Gsus/G
            int[][] chords =
            {
                new[] { 48, 55, 59, 64 }, new[] { 45, 52, 55, 60 }, new[] { 41, 53, 57, 64 }, new[] { 43, 55, 59, 64 },
                new[] { 48, 55, 59, 64 }, new[] { 40, 55, 59, 62 }, new[] { 41, 53, 57, 64 }, new[] { 43, 55, 60, 62 },
            };
            int[] pentatonic = { 72, 74, 76, 79, 81, 84 }; // C5 D5 E5 G5 A5 C6
            var rng = new System.Random(2024);

            for (int b = 0; b < bars; b++)
            {
                float t0 = b * bar;
                var ch = chords[b];

                // Ped: yavaş açılıp kapanan, hafif akortsuz iki sinüs (sıcak koro hissi)
                for (int k = 1; k < ch.Length; k++)
                    AddNote(data, t0 - 0.3f, bar + 1.2f, Midi(ch[k]), Pad, 0.055f);

                // Bas: 1. ve 3. vuruşta kök nota
                AddNote(data, t0, beat * 2f, Midi(ch[0]), Bass, 0.16f);
                AddNote(data, t0 + beat * 2f, beat * 2f, Midi(ch[0] + (b % 2 == 1 ? 7 : 0)), Bass, 0.12f);

                // Kalimba arpeji: sekizlik notalarla akor tonları, yukarı-aşağı
                int[] pattern = { 1, 2, 3, 2, 1, 2, 3, 2 };
                for (int e = 0; e < 8; e++)
                {
                    if (e % 4 == 3 && rng.NextDouble() < 0.4) continue; // biraz nefes
                    float swing = (e % 2 == 1) ? beat * 0.06f : 0f;
                    AddNote(data, t0 + e * beat * 0.5f + swing, 1.6f, Midi(ch[pattern[e]] + 12), Kalimba, e == 0 ? 0.11f : 0.08f);
                }

                // Melodi: ölçü başına 2-3 uzun nota, pentatonik ve akorla uyumlu
                int notes = b % 4 == 3 ? 1 : 2 + (rng.NextDouble() < 0.5 ? 1 : 0);
                float[] slots = notes == 1 ? new[] { 0f } : notes == 2 ? new[] { 0f, 2f } : new[] { 0f, 1.5f, 3f };
                for (int m = 0; m < notes; m++)
                {
                    int pick = pentatonic[rng.Next(pentatonic.Length)];
                    if (m == 0) pick = NearestChordTone(pick, ch);
                    float len = (m + 1 < notes ? slots[m + 1] - slots[m] : 4f - slots[m]) * beat;
                    AddNote(data, t0 + slots[m] * beat + beat * 0.25f, len + 0.8f, Midi(pick), Flute, 0.07f);
                }
            }

            // Yumuşak sınırlayıcı ve seviye
            float peak = 0f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            float gain = peak > 0f ? 0.7f / peak : 1f;
            for (int i = 0; i < n; i++) data[i] = (float)System.Math.Tanh(data[i] * gain * 1.2f) * 0.8f;
            return data;
        }

        private static AudioClip Music() => Make("muzik", MusicSamples());

        private delegate float Voice(float f, float t, float len);

        private static float Midi(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

        private static int NearestChordTone(int note, int[] chord)
        {
            int best = note, dist = 99;
            foreach (var c in chord)
                for (int o = -2; o <= 3; o++)
                {
                    int cand = c + o * 12;
                    int d = Mathf.Abs(cand - note);
                    if (d < dist && cand >= 67 && cand <= 86) { dist = d; best = cand; }
                }
            return best;
        }

        /// <summary>Notayı tampona yazar; döngü sonunu aşan kısım başa sarılır.</summary>
        private static void AddNote(float[] data, float start, float len, float f, Voice voice, float amp)
        {
            int n = data.Length;
            int s0 = Mathf.RoundToInt(start * Rate), count = (int)(len * Rate);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                int idx = ((s0 + i) % n + n) % n;
                data[idx] += voice(f, t, len) * amp;
            }
        }

        private static float Pad(float f, float t, float len)
        {
            float env = Mathf.Clamp01(t / 0.9f) * Mathf.Clamp01((len - t) / 1.1f);
            env = env * env * (3f - 2f * env);
            float s = Sine(f * 0.998f, t) + Sine(f * 1.003f, t) + 0.25f * Sine(f * 2f, t);
            return s * env * (0.85f + 0.15f * Mathf.Sin(2 * Mathf.PI * 0.3f * t));
        }

        private static float Bass(float f, float t, float len)
        {
            float env = Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 1.6f) * Mathf.Clamp01((len - t) / 0.15f);
            return (Sine(f, t) + 0.35f * Sine(f * 2f, t) + 0.1f * Sine(f * 3f, t)) * env;
        }

        private static float Kalimba(float f, float t, float len)
        {
            float env = Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 3.2f) * Mathf.Clamp01((len - t) / 0.1f);
            return (Sine(f, t) + 0.25f * Sine(f * 5.4f, t) * Mathf.Exp(-t * 18f) + 0.1f * Sine(f * 2f, t)) * env;
        }

        private static float Flute(float f, float t, float len)
        {
            float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((len - t) / 0.6f);
            float vib = 0.25f * Mathf.Sin(2 * Mathf.PI * 5f * t) * Mathf.Clamp01((t - 0.3f) / 0.4f); // faz vibratosu
            float p = 2 * Mathf.PI * f * t + vib;
            return (Mathf.Sin(p) + 0.2f * Mathf.Sin(2f * p) + 0.05f * Mathf.Sin(3f * p)) * env;
        }

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
