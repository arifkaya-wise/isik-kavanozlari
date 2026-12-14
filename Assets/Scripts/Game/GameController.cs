using System.Collections;
using System.Collections.Generic;
using IsikKavanozlari.Core;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Prototipin beyni: bölümü kurar, dokunuşları okur, kuralları Core.Board'a
    /// sordurur ve her şeyi görsel, ses ve titreşimle karşılar.
    /// Sahne gerekmez: GameBootstrap oyunu açılışta kodla kurar.
    /// </summary>
    public sealed class GameController : MonoBehaviour
    {
        private const string LevelKey = "bolum";
        private const string LightKey = "isik";
        private const string HapticsKey = "titresim";
        private const float BugSize = 0.56f;
        private const float JarSpacing = 1.35f;

        private Camera cam;
        private SoundSynth sound;
        private SkyFireflies sky;
        private Transform boardRoot;

        private Board board;
        private int level;
        private readonly List<JarView> jars = new List<JarView>();
        private readonly List<List<BugView>> bugs = new List<List<BugView>>();

        private int selected = -1;
        private bool solved;
        private bool showNext;
        private bool usedExtraJar;
        private int completedThisLevel;

        private GUIStyle labelStyle, buttonStyle, bigButtonStyle;

        private void Start()
        {
            Application.targetFrameRate = 60;
            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Kamera");
                cam = go.AddComponent<Camera>();
                go.tag = "MainCamera";
            }
            // Sahnede kamera yoksa kodla oluşturulan kameranın kulağı da olmalı, yoksa hiç ses duyulmaz
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.transform.position = new Vector3(0, 0, -10);

            cam.backgroundColor = Palette.SkyEvening;
            // Geliştirme denemesi: "-season N" (0 otomatik, 1 yaz, 2 sonbahar, 3 kış)
            var args0 = System.Environment.GetCommandLineArgs();
            int si = System.Array.IndexOf(args0, "-season");
            if (si >= 0 && si + 1 < args0.Length && int.TryParse(args0[si + 1], out var forcedSeason)) Seasons.Choice = forcedSeason;
            backdrop = SummerBackdrop.Create(transform, cam);
            sound = SoundSynth.Create(transform);
            sky = SkyFireflies.Create(transform, cam);
            fx = JuiceFx.Create(transform);
            sky.SetCount(TargetSkyCount());

            level = PlayerPrefs.GetInt(LevelKey, 1);
            GardenData.MigrateFromLevel(level);
            Helpers.Init();
            // Geliştirme denemesi: "-level N" ile belirli bir bölümden başlat (kaydı değiştirmez)
            var cmd = System.Environment.GetCommandLineArgs();
            int li = System.Array.IndexOf(cmd, "-level");
            if (li >= 0 && li + 1 < cmd.Length && int.TryParse(cmd[li + 1], out var forced)) level = forced;
            LoadLevel(level, System.Array.IndexOf(cmd, "-daily") >= 0);
            sound.LevelStart();
            showStreak = Daily.PendingDay > 0; // bugünün giriş ödülü henüz alınmadı
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fxtest") >= 0) StartCoroutine(FxTest());
        }

        /// <summary>Geliştirme denemesi: efektleri hamle yapmadan sırayla gösterir (-fxtest).</summary>
        private IEnumerator FxTest()
        {
            yield return new WaitForSeconds(1f);
            while (true)
            {
                var jv = jars[0];
                var top = jv.transform.position + Vector3.up * (jv.Height + 0.1f);
                fx.Burst(top, Palette.Bugs[2]);
                if (jars.Count > 1)
                {
                    var t2 = jars[1].transform.position + Vector3.up * (jars[1].Height + 0.4f);
                    fx.ComboSparkle(t2, 4);
                    popups.Add(new Popup { Text = "Kombo x4!", World = t2, Start = Time.time });
                    fx.Splash(jars[jars.Count - 1].SlotPosition(0), Palette.Bugs[0]);
                }
                yield return new WaitForSeconds(2f);
            }
        }

        // ---------------------------------------------------------------- bölüm kurulumu

        private void LoadLevel(int lvl, bool daily = false)
        {
            dailyMode = daily;
            if (boardRoot != null) Destroy(boardRoot.gameObject);
            boardRoot = new GameObject("Tahta").transform;
            boardRoot.SetParent(transform, false);
            jars.Clear();
            bugs.Clear();
            selected = -1;
            solved = false;
            showNext = false;
            usedExtraJar = false;
            completedThisLevel = 0;
            combo = 0;
            popups.Clear();

            board = daily ? LevelGenerator.GenerateDaily(Daily.Today) : LevelGenerator.Generate(lvl);
            rule = daily ? LevelGenerator.DailyRule(Daily.Today) : LevelGenerator.RuleFor(lvl);
            outOfMovesShown = false;
            extraMovesUsed = false;
            var positions = Layout(board.Jars.Count, board.Capacity);
            for (int i = 0; i < board.Jars.Count; i++)
                AddJarView(positions[i]);

            for (int i = 0; i < board.Jars.Count; i++)
            {
                var list = bugs[i];
                var items = board.Jars[i].Items;
                for (int k = 0; k < items.Count; k++)
                {
                    // Böcekler yukarıdan sırayla kavanozlarına süzülerek girer
                    var start = jars[i].SlotPosition(k) + new Vector3(Random.Range(-2f, 2f), 6f + k, 0);
                    var bug = BugView.Create(boardRoot, items[k], BugSize, start);
                    bug.FlyTo(jars[i].SlotPosition(k), 0.9f, 0.5f, 0.05f * (i + k));
                    list.Add(bug);
                }
            }
            RefreshRules(false);
            // Yeni bir kural ilk kez geliyorsa kısa bir tanıtım kartı göster
            if (rule != LevelRule.None && PlayerPrefs.GetInt("kural_" + rule, 0) == 0) showRuleIntro = true;
        }

        private void AddJarView(Vector3 pos)
        {
            int index = jars.Count;
            int cap = index < board.Jars.Count ? board.Jars[index].Capacity : board.Capacity;
            jars.Add(JarView.Create(boardRoot, cap, pos));
            bugs.Add(new List<BugView>());
        }

        /// <summary>Kavanozları bir ya da iki sıraya dizer ve kamerayı sığdırır.</summary>
        private List<Vector3> Layout(int count, int capacity)
        {
            // Ekranın üstündeki etiketler ve altındaki düğmeler için ayrılan pay (ekran yüksekliğine oran)
            UiBands(out float topUi, out float bottomUi);
            // Seçilen meyvelerin kavanozun üstünde bekleyeceği boşluk (en fazla 3 meyve havada bekler).
            // En üst sıranın bekleme boşluğunun bir kısmı üst arayüz payına taşabilir (etiketler kenarda).
            const float hoverSpace = 1.8f, topOverlap = hoverSpace * 0.6f;
            const float sideMargin = 0.2f;

            float jarHeight = capacity * JarView.SlotHeight + JarView.BottomPad;
            float block = jarHeight + hoverSpace;
            float usable = 1f - topUi - bottomUi;

            // Kaç sıra olursa kavanozlar en büyük görünür? Ekran oranına göre en iyisini seç.
            int bestRows = 1;
            float bestSize = float.MaxValue;
            for (int r = 1; r <= Mathf.Min(4, count); r++)
            {
                int pr = Mathf.CeilToInt(count / (float)r);
                float needH = (r * block - topOverlap) / usable;
                float needW = (pr * JarSpacing + sideMargin * 2f) / cam.aspect;
                float size = Mathf.Max(needH, needW) * 0.5f;
                if (size < bestSize - 0.01f) { bestSize = size; bestRows = r; }
            }

            int rows = bestRows;
            int perRow = Mathf.CeilToInt(count / (float)rows);
            cam.orthographicSize = bestSize;

            // Kavanoz bloklarını arayüz payları arasındaki alana dikeyde ortala
            float view = bestSize * 2f;
            float areaTop = bestSize - topUi * view, areaBottom = -bestSize + bottomUi * view;
            float contentH = rows * block - topOverlap;
            float top = (areaTop + areaBottom) * 0.5f + contentH * 0.5f + topOverlap;

            var result = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                int row = i / perRow;
                int col = i % perRow;
                int inRow = Mathf.Min(perRow, count - row * perRow);
                float x = (col - (inRow - 1) * 0.5f) * JarSpacing;
                float y = top - (row + 1) * block; // kavanozun tabanı; üstünde bekleme boşluğu kalır
                result.Add(new Vector3(x, y, 0));
            }
            return result;
        }

        private void Relayout()
        {
            var positions = Layout(jars.Count, board.Capacity);
            for (int i = 0; i < jars.Count; i++)
            {
                jars[i].MoveTo(positions[i]);
                for (int k = 0; k < bugs[i].Count; k++)
                    bugs[i][k].SetHome(k >= bugs[i].Count - SelectedRun(i) ? jars[i].HoverPosition(k - (bugs[i].Count - SelectedRun(i))) : jars[i].SlotPosition(k));
            }
        }

        private int SelectedRun(int jar) => jar == selected ? board.MovableRun(jar) : 0;

        // ---------------------------------------------------------------- girdi

        private void Update()
        {
            // Esc (Android'de geri tuşu) menüyü açar/kapatır; çıkış onayı açıksa önce onu kapatır
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (garden != null) CloseGarden();
                else if (confirmQuit) confirmQuit = false;
                else SetPaused(!paused);
            }

            // Pencere boyutu ya da telefon yönü değişince kavanozları yeniden yerleştir
            var screenNow = new Vector2Int(Screen.width, Screen.height);
            if (screenNow != lastScreen)
            {
                bool first = lastScreen == Vector2Int.zero;
                lastScreen = screenNow;
                if (!first && !solved && board != null && jars.Count > 0) Relayout();
            }

            UpdateSky();
            if (solved || paused || garden != null || RuleCardOpen) return; // duraklatılmışken ya da bahçedeyken tahta dokunuş almaz
            if (!Input.GetMouseButtonDown(0)) return; // dokunuşlar da fare tıklaması olarak gelir
            if (OverGuiButton(Input.mousePosition)) return;

            var world = cam.ScreenToWorldPoint(Input.mousePosition);
            world.z = 0;
            int hit = -1;
            for (int i = 0; i < jars.Count; i++)
                if (jars[i].Contains(world)) { hit = i; break; }
            if (hit < 0) { Deselect(); return; }

            if (selected < 0) TrySelect(hit);
            else if (hit == selected) Deselect();
            else TryMove(selected, hit);
        }

        private void TrySelect(int jar)
        {
            var j = board.Jars[jar];
            int run = board.MovableRun(jar);
            if (j.IsEmpty || j.IsComplete || run == 0)
            {
                // Boş, kapalı, kilitli kavanoz ya da üstte buzlu meyve: nazik bir "olmaz"
                jars[jar].Nudge();
                sound.Bump();
                if (board.IsLocked(jar)) ShowHint(jars[jar].LockWorld, "Kilitli");
                else if (!j.IsEmpty && !j.IsComplete) ShowHint(jars[jar].transform.position + Vector3.up * (jars[jar].Height + 0.4f), "Buzlu!");
                return;
            }
            selected = jar;
            var list = bugs[jar];
            for (int r = 0; r < run; r++)
            {
                var bug = list[list.Count - 1 - r];
                bug.FlyTo(jars[jar].HoverPosition(r), 0.18f, 0.1f, r * 0.03f);
            }
            sound.Note(j.Top, 0.35f, 1f);
        }

        private void Deselect()
        {
            if (selected < 0) return;
            int jar = selected;
            selected = -1;
            var list = bugs[jar];
            for (int k = 0; k < list.Count; k++) list[k].FlyTo(jars[jar].SlotPosition(k), 0.18f, 0f);
        }

        private void TryMove(int from, int to)
        {
            if (!board.TryMove(from, to, out var move))
            {
                if (board.OutOfMoves) { outOfMovesShown = true; return; }
                // Geçersiz hamle: hedefte nazik bir sallanma; grup havada kalır. Kombo biter.
                combo = 0;
                jars[to].Nudge();
                sound.Bump();
                if (board.Jars[to].IsEmpty || board.Jars[to].Top != board.Jars[from].Top)
                {
                    // Başka bir kavanoza dokunduysa seçimi oraya taşı (dolu ve farklı renkse)
                    Deselect();
                    if (!board.Jars[to].IsEmpty && !board.Jars[to].IsComplete) TrySelect(to);
                }
                return;
            }

            selected = -1;
            // Art arda doğru hamleler kombo yapar (araya uzun bekleme girmezse)
            combo = Time.time - lastMoveTime < ComboWindow ? combo + 1 : 1;
            lastMoveTime = Time.time;
            AnimateMove(move, 0f, true);
            // Taşınamayan (yer kalmadığı için) böcekler kaynağa geri iner
            for (int k = 0; k < bugs[from].Count; k++) bugs[from][k].FlyTo(jars[from].SlotPosition(k), 0.22f, 0f);

            if (board.IsSolved) StartCoroutine(Celebrate());
            else if (board.OutOfMoves) StartCoroutine(ShowOutOfMovesSoon());
        }

        // ---------------------------------------------------------------- özel kurallar

        private LevelRule rule;
        private bool showRuleIntro, outOfMovesShown;

        private IEnumerator ShowOutOfMovesSoon()
        {
            yield return new WaitForSeconds(0.9f);
            if (board != null && board.OutOfMoves && !solved) outOfMovesShown = true;
        }

        /// <summary>Buzları ve kilitleri tahtanın durumuna göre günceller (eriyen buz, açılan kilit canlanır).</summary>
        private void RefreshRules(bool animate)
        {
            if (board == null) return;
            bool melted = false, opened = false;
            for (int i = 0; i < jars.Count && i < board.Jars.Count; i++)
            {
                bool locked = board.IsLocked(i);
                if (jars[i].Locked && !locked && animate)
                {
                    opened = true;
                    fx.Burst(jars[i].LockWorld, new Color(1f, 0.85f, 0.35f));
                }
                jars[i].SetLocked(locked, animate);
                var list = bugs[i];
                for (int k = 0; k < list.Count && k < board.Jars[i].Count; k++)
                {
                    bool frozen = board.IsFrozen(i, k);
                    if (list[k].Frozen && !frozen && animate)
                    {
                        melted = true;
                        fx.Splash(list[k].transform.position, new Color(0.8f, 0.93f, 1f), 0.8f);
                    }
                    list[k].SetFrozen(frozen, animate);
                }
            }
            if (melted) sound.Note(9, 0.45f, 2f);
            if (opened) { sound.Note(4, 0.5f, 1.5f); sound.Note(7, 0.4f, 2f); }
        }

        private void ShowHint(Vector3 world, string text) =>
            popups.Add(new Popup { Text = text, World = world, Start = Time.time });

        private static string RuleTitle(LevelRule r)
        {
            switch (r)
            {
                case LevelRule.SmallJars: return "Küçük kavanoz";
                case LevelRule.Ice: return "Buzlu meyve";
                case LevelRule.Lock: return "Kilitli kavanoz";
                case LevelRule.Challenge: return "Meydan okuma";
                default: return "";
            }
        }

        private static string RuleText(LevelRule r)
        {
            switch (r)
            {
                case LevelRule.SmallJars: return "Küçük kavanozlara yalnızca tek meyve sığar. Ara durak olarak kullan; bölüm bitince boş kalmalı.";
                case LevelRule.Ice: return "Buzlu meyveler yerinden oynamaz. Bir kavanoz kapandığında yayılan ışık buzları eritir.";
                case LevelRule.Lock: return "Kilitli kavanoz ne meyve verir ne alır. Başka bir kavanozu tamamlayınca kilidi açılır.";
                case LevelRule.Challenge: return "Bu bölümde hamle sayın sınırlı. Her hamleyi düşünerek yap!";
                default: return "";
            }
        }

        /// <summary>Yeni kural tanıtım kartı ya da "hamlen bitti" kartı.</summary>
        private void DrawRuleCards(float w, float h, float bh)
        {
            if (showStreak)
            {
                DrawStreakCard(w, h, bh);
                return;
            }
            if (showRuleIntro)
            {
                float pw = Mathf.Min(w * 0.86f, bh * 9f);
                panelRect = new Rect((w - pw) * 0.5f, h * 0.28f, pw, bh * 5.0f);
                GUI.Box(panelRect, GUIContent.none, panelStyle);
                float x = panelRect.x + pw * 0.08f, cw = pw * 0.84f, y = panelRect.y + bh * 0.5f;
                GUI.Label(new Rect(x, y, cw, bh), "Yeni: " + RuleTitle(rule), titleStyle);
                y += bh * 1.1f;
                GUI.Label(new Rect(x, y, cw, bh * 2.2f), RuleText(rule), wrapStyle);
                y += bh * 2.0f;
                if (IconButton(new Rect(x + cw * 0.15f, y, cw * 0.7f, bh * 1.05f), iconPlayWhite, "Anladım", bigButtonStyle))
                {
                    showRuleIntro = false;
                    PlayerPrefs.SetInt("kural_" + rule, 1);
                    PlayerPrefs.Save();
                }
                return;
            }
            if (outOfMovesShown && board != null && board.OutOfMoves && !solved)
            {
                float pw = Mathf.Min(w * 0.86f, bh * 9f);
                panelRect = new Rect((w - pw) * 0.5f, h * 0.3f, pw, extraMovesUsed ? bh * 5.2f : bh * 6.55f);
                GUI.Box(panelRect, GUIContent.none, panelStyle);
                float x = panelRect.x + pw * 0.08f, cw = pw * 0.84f, y = panelRect.y + bh * 0.5f;
                GUI.Label(new Rect(x, y, cw, bh), "Hamlen bitti!", titleStyle);
                y += bh * 1.0f;
                GUI.Label(new Rect(x, y, cw, bh * 1.2f), extraMovesUsed ? "Geri alarak hamle kazanabilir ya da baştan deneyebilirsin." : "5 hamle daha alabilir, geri alabilir ya da baştan deneyebilirsin.", wrapStyle);
                y += bh * 1.6f;
                if (!extraMovesUsed)
                {
                    // İleride ödüllü reklamla verilecek; şimdilik bölüm başına bir kez ücretsiz
                    if (IconButton(new Rect(x + cw * 0.1f, y, cw * 0.8f, bh * 1.05f), iconPlayWhite, "+5 hamle", bigButtonStyle))
                    {
                        extraMovesUsed = true;
                        outOfMovesShown = false;
                        board.AddMoves(5);
                        sound.Note(4, 0.45f, 1.5f);
                    }
                    y += bh * 1.35f;
                }
                float half = (cw - bh * 0.3f) * 0.5f;
                if (IconButton(new Rect(x, y, half, bh), iconUndo, "Geri al", buttonStyle)) { outOfMovesShown = false; Undo(); }
                if (IconButton(new Rect(x + half + bh * 0.3f, y, half, bh), iconRestart, "Baştan", buttonStyle)) LoadLevel(level, dailyMode);
            }
        }

        /// <summary>Kilitlerin altında kalan kavanoz sayısı ve bölümün özel kuralının kısa adı.</summary>
        private void DrawRuleLabels(float bh)
        {
            if (board == null || garden != null) return;
            for (int i = 0; i < jars.Count && i < board.Jars.Count; i++)
            {
                if (!board.IsLocked(i)) continue;
                var sp = cam.WorldToScreenPoint(jars[i].LockWorld + Vector3.down * 0.5f);
                var r = new Rect(sp.x - bh, Screen.height - sp.y - bh * 0.25f, bh * 2f, bh * 0.5f);
                ShadowLabel(r, board.LockRemaining(i) + " kavanoz", Color.white);
            }
            if (rule != LevelRule.None && !solved)
            {
                float top = Screen.height * 0.03f + bh * 0.85f + bh * 0.12f;
                float left = Mathf.Min(Screen.width * 0.04f, bh * 0.5f);
                if (ruleChipStyle == null || ruleChipStyle.fontSize != Mathf.RoundToInt(chipStyle.fontSize * 0.72f))
                    ruleChipStyle = new GUIStyle(chipStyle) { fontSize = Mathf.RoundToInt(chipStyle.fontSize * 0.72f) };
                var text = RuleTitle(rule);
                float tw = ruleChipStyle.CalcSize(new GUIContent(text)).x + bh * 0.6f;
                GUI.color = new Color(1f, 0.93f, 0.75f);
                GUI.Label(new Rect(left, top, tw, bh * 0.6f), text, ruleChipStyle);
                GUI.color = Color.white;
            }
        }

        private void ShadowLabel(Rect r, string text, Color color)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.Label(new Rect(r.x + 1, r.y + 2, r.width, r.height), text, plantLabelStyle);
            GUI.color = color;
            GUI.Label(r, text, plantLabelStyle);
            GUI.color = Color.white;
        }

        private bool RuleCardOpen => showStreak || showRuleIntro || (outOfMovesShown && board != null && board.OutOfMoves && !solved);

        private void AnimateMove(Move move, float baseDelay, bool byPlayer = false)
        {
            var src = bugs[move.From];
            var dst = bugs[move.To];
            // Kombo büyüdükçe konma sesleri pentatonik dizide yükselir
            float comboPitch = byPlayer ? ComboPitch(combo) : 1f;
            int comboNow = byPlayer ? combo : 0;
            var juice = Palette.Bugs[move.Color % Palette.Bugs.Length];
            for (int i = 0; i < move.Count; i++)
            {
                var bug = src[src.Count - 1];
                src.RemoveAt(src.Count - 1);
                int slot = dst.Count;
                dst.Add(bug);
                float delay = baseDelay + i * 0.07f;
                int noteIndex = i;
                bool last = i == move.Count - 1;
                int toJar = move.To;
                var landAt = jars[move.To].SlotPosition(slot);
                bug.FlyTo(landAt, 0.36f, 1.1f, delay, () =>
                {
                    // Her meyve konarken kendi notasını biraz yükselerek çalar, zıplar ve suyu sıçrar
                    sound.Note(move.Color, 0.5f, comboPitch * (1f + noteIndex * 0.06f));
                    bug.Land(byPlayer ? 1f : 0.6f);
                    fx.Splash(landAt - new Vector3(0, JarView.SlotHeight * 0.3f, 0), juice, byPlayer ? 1f : 0.5f);
                    if (last)
                    {
                        if (comboNow >= 3 && toJar < jars.Count)
                        {
                            var top = jars[toJar].transform.position + Vector3.up * (jars[toJar].Height + 0.4f);
                            fx.ComboSparkle(top, comboNow);
                            popups.Add(new Popup { Text = "Kombo x" + comboNow + "!", World = top, Start = Time.time });
                        }
                        RefreshCompletion(toJar);
                    }
                });
            }
            if (move.Count > 0) RefreshCompletion(move.From);
        }

        // ---------------------------------------------------------------- kombo ve yazılar

        private const float ComboWindow = 6f;
        private static readonly int[] ComboSteps = { 0, 2, 4, 7, 9, 12, 14, 16 }; // pentatonik yarım ton adımları
        private JuiceFx fx;
        private int combo;
        private float lastMoveTime = -100f;

        private static float ComboPitch(int c) =>
            Mathf.Pow(2f, ComboSteps[Mathf.Clamp(c - 1, 0, ComboSteps.Length - 1)] / 12f);

        private struct Popup
        {
            public string Text;
            public Vector3 World;
            public float Start;
        }

        private readonly List<Popup> popups = new List<Popup>();

        /// <summary>Kavanoz üstünde yükselip sönen "Kombo x3!" gibi yazılar.</summary>
        private void DrawPopups()
        {
            const float life = 1.2f;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var p = popups[i];
                float t = (Time.time - p.Start) / life;
                if (t >= 1f) { popups.RemoveAt(i); continue; }
                if (t < 0f) continue; // sırası henüz gelmedi
                var sp = cam.WorldToScreenPoint(p.World + Vector3.up * (t * 0.8f));
                float pop = t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01((t - 0.15f) / 0.2f));
                float w = Screen.height * 0.4f, h = UiUnit() * 1.2f;
                var r = new Rect(sp.x - w * 0.5f, Screen.height - sp.y - h * 0.5f, w, h);
                var keep = GUI.matrix;
                GUIUtility.ScaleAroundPivot(Vector2.one * pop, r.center);
                float a = 1f - Mathf.Clamp01((t - 0.65f) / 0.35f);
                GUI.color = new Color(0.25f, 0.15f, 0.05f, a * 0.7f);
                GUI.Label(new Rect(r.x + 2, r.y + 3, r.width, r.height), p.Text, popupStyle);
                GUI.color = new Color(1f, 0.86f, 0.3f, a);
                GUI.Label(r, p.Text, popupStyle);
                GUI.color = Color.white;
                GUI.matrix = keep;
            }
        }

        private void RefreshCompletion(int jar)
        {
            if (jar >= board.Jars.Count) return;
            var j = board.Jars[jar];
            bool complete = j.IsComplete;
            if (complete == jars[jar].Completed) return;
            // Kapak cama değdiği an kapanma sesi çalar ve telefon titrer
            var tint = Palette.Bugs[j.Top < 0 ? 0 : j.Top];
            var jv = jars[jar];
            jv.SetCompleted(complete, tint,
                            complete ? () =>
                            {
                                sound.Lid();
                                Haptic();
                                RefreshRules(true); // kapanan kavanozun ışığı buzları eritir, kilitleri açar
                                // Kapak oturduğu an parıltı patlaması
                                fx.Burst(jv.transform.position + Vector3.up * (jv.Height + 0.1f), tint);
                            } : (System.Action)null);
            if (complete) completedThisLevel++;
            else completedThisLevel = Mathf.Max(0, completedThisLevel - 1);
        }

        // ---------------------------------------------------------------- yardımlar

        private void Undo()
        {
            if (solved || !board.CanUndo) return;
            bool jarUndo = board.LastMoveAddedJar;
            if (!jarUndo && !Helpers.Use(Helper.Undo)) { OutOfHelper(Helper.Undo); return; }
            Deselect();
            combo = 0;
            board.Undo(out var m);
            if (m.AddedJar)
            {
                Helpers.Add(Helper.Jar, 1); // eklenen kavanoz geri alınınca hakkı iade edilir
                Destroy(jars[jars.Count - 1].gameObject);
                jars.RemoveAt(jars.Count - 1);
                bugs.RemoveAt(bugs.Count - 1);
                usedExtraJar = false;
                Relayout();
                return;
            }
            // Ters yönde aynı animasyon
            AnimateMove(new Move { From = m.To, To = m.From, Count = m.Count, Color = m.Color }, 0f);
            RefreshCompletion(m.To);
            RefreshRules(false);
        }

        private void AddJar()
        {
            if (solved || usedExtraJar) return;
            if (!Helpers.Use(Helper.Jar)) { OutOfHelper(Helper.Jar); return; }
            Deselect();
            usedExtraJar = true;
            board.AddEmptyJar();
            AddJarView(new Vector3(0, -20, 0));
            Relayout();
            sound.Note(4, 0.4f, 1.5f);
        }

        /// <summary>
        /// Karıştır: buzsuz, kilitsiz meyveler kavanozlar arasında yeniden dağıtılır (doluluklar aynı kalır,
        /// tablo çözülebilir kalır). Meyveler eski yerlerinden yeni yerlerine uçar.
        /// </summary>
        private void ShuffleBoard()
        {
            if (solved || board == null) return;
            if (Helpers.Count(Helper.Shuffle) <= 0) { OutOfHelper(Helper.Shuffle); return; }
            Deselect();
            if (!board.Shuffle(new System.Random())) { ShowToast("Karıştırılacak meyve kalmadı"); return; }
            Helpers.Use(Helper.Shuffle);
            combo = 0;

            var oldPositions = new List<Vector3>();
            foreach (var list in bugs)
            {
                foreach (var bug in list) { oldPositions.Add(bug.transform.position); Destroy(bug.gameObject); }
                list.Clear();
            }
            int n = 0;
            for (int i = 0; i < board.Jars.Count; i++)
            {
                var items = board.Jars[i].Items;
                for (int k = 0; k < items.Count; k++)
                {
                    var from = oldPositions.Count > 0 ? oldPositions[Random.Range(0, oldPositions.Count)] : jars[i].SlotPosition(k);
                    var bug = BugView.Create(boardRoot, items[k], BugSize, from);
                    bug.FlyTo(jars[i].SlotPosition(k), 0.55f, 0.9f, 0.02f * n++);
                    bugs[i].Add(bug);
                }
            }
            RefreshRules(false);
            sound.Note(2, 0.4f, 1f);
            sound.Note(5, 0.35f, 1.5f);
            sound.Note(9, 0.3f, 2f);
        }

        private string toastText;
        private float toastTime = -10f;

        private void ShowToast(string text)
        {
            toastText = text;
            toastTime = Time.unscaledTime;
        }

        private void OutOfHelper(Helper h)
        {
            sound.Bump();
            ShowToast(Helpers.Names[(int)h] + " hakkın bitti. Bölüm bitirince yenisi gelir!");
        }

        private void DrawToast(float w, float h, float bh)
        {
            float age = Time.unscaledTime - toastTime;
            if (age > 2.6f || string.IsNullOrEmpty(toastText)) return;
            float a = Mathf.Clamp01(age / 0.15f) * Mathf.Clamp01((2.6f - age) / 0.4f);
            float tw = Mathf.Min(w * 0.92f, chipStyle.CalcSize(new GUIContent(toastText)).x + bh);
            var r = new Rect((w - tw) * 0.5f, h - bh * 2.55f - h * 0.03f, tw, bh * 0.85f);
            GUI.color = new Color(1f, 1f, 1f, a);
            GUI.Label(r, toastText, chipStyle);
            GUI.color = Color.white;
        }

        /// <summary>Yardımcı düğmesinin köşesine kalan hak sayısı.</summary>
        private void DrawCount(Rect button, int count, float bh)
        {
            float d = bh * 0.46f;
            var r = new Rect(button.xMax - d * 0.75f, button.y - d * 0.3f, d, d);
            GUI.color = count > 0 ? Color.white : new Color(1f, 1f, 1f, 0.6f);
            GUI.Label(r, count.ToString(), count > 0 ? countStyle : countEmptyStyle);
            GUI.color = Color.white;
        }

        private void Haptic()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (PlayerPrefs.GetInt(HapticsKey, 1) == 1) Handheld.Vibrate();
#endif
        }

        // ---------------------------------------------------------------- bölüm sonu

        private IEnumerator Celebrate()
        {
            solved = true;
            yield return new WaitForSeconds(0.6f);

            // Bölüm bitti: kutlama melodisi
            sound.LevelComplete();
            yield return new WaitForSeconds(0.45f);

            // Böcekler gökyüzüne yükselir ve bahçeyi aydınlatır
            float top = cam.orthographicSize + 1f;
            int n = 0;
            foreach (var list in bugs)
                foreach (var bug in list)
                    bug.Release(new Vector3(Random.Range(-3f, 3f), top + Random.Range(0f, 2f), 0), 0.04f * n++);

            // Yaz bahçesi: dolan her kavanoz kendi meyvesinin bitkisini büyütür, bölüm bir çiçek açtırır
            var grown = new List<int>();
            for (int i = 0; i < board.Jars.Count; i++)
            {
                var bj = board.Jars[i];
                if (!bj.IsComplete || bj.Top < 0) continue;
                if (GardenData.AddJar(bj.Top)) grown.Add(i);
            }
            GardenData.AddFlower();
            float delayText = 0f;
            foreach (int i in grown)
            {
                var name = GardenData.PlantName(board.Jars[i].Top);
                var at = jars[i].transform.position + Vector3.up * (jars[i].Height + 0.5f);
                popups.Add(new Popup { Text = name + " büyüdü!", World = at, Start = Time.time + delayText });
                delayText += 0.35f;
            }

            var reward = dailyMode ? "Günün bulmacası çözüldü! " + Daily.SolvePuzzle() : Helpers.RewardForLevel(level);
            popups.Add(new Popup { Text = reward, World = new Vector3(0, cam.orthographicSize * 0.35f, 0), Start = Time.time + delayText + 0.3f });

            int gained = completedThisLevel;
            PlayerPrefs.SetInt(LightKey, PlayerPrefs.GetInt(LightKey, 0) + gained);
            if (!dailyMode) PlayerPrefs.SetInt(LevelKey, level + 1);
            PlayerPrefs.Save();
            sky.SetCount(TargetSkyCount());

            yield return new WaitForSeconds(1.6f);
            showNext = true;
        }

        private void NextLevel()
        {
            if (!dailyMode) level = PlayerPrefs.GetInt(LevelKey, level + 1);
            LoadLevel(level);
            sound.LevelStart();
        }

        private int TargetSkyCount() => Mathf.Min(70, 6 + PlayerPrefs.GetInt(LightKey, 0) / 3);

        /// <summary>Gece-gündüz döngüsü: kavanozlar doldukça gökyüzü kararır, ışık daha belirgin olur.</summary>
        private void UpdateSky()
        {
            if (board == null) return;
            int total = Mathf.Max(1, LevelGenerator.SpecFor(level).Colors);
            float t = Mathf.Clamp01(completedThisLevel / (float)total);
            var want = Color.Lerp(Palette.SkyEvening, Palette.SkyNight, t);
            cam.backgroundColor = Color.Lerp(cam.backgroundColor, want, 1f - Mathf.Exp(-2f * Time.deltaTime));
        }

        // ---------------------------------------------------------------- basit arayüz (prototip)

        private Rect undoRect, jarRect, shuffleRect, restartRect, nextRect;

        private void OnGUI()
        {
            EnsureStyles();
            if (!paused) DrawPopups();
            float w = Screen.width, h = Screen.height;
            float bh = UiUnit(), by = h - bh - h * 0.03f;
            // Yatay ekranda düğmeler yayılmasın: genişlik sınırlı, üçlü grup ortalanır
            float gapX = Mathf.Min(w * 0.025f, bh * 0.35f);
            float bw = Mathf.Min((w * 0.94f - gapX * 3f) / 4f, bh * 3.6f);
            float barX = (w - (bw * 4f + gapX * 3f)) * 0.5f;

            // Üst: yarı saydam etiketler ve yuvarlak duraklat düğmesi
            float chipH = bh * 0.85f, top = h * 0.03f;
            float chipW = Mathf.Min(w * 0.27f, bh * 3.2f), chipW2 = Mathf.Min(w * 0.23f, bh * 2.8f);
            float left = Mathf.Min(w * 0.04f, bh * 0.5f);
            if (garden == null) GUI.Label(new Rect(left, top, chipW, chipH), dailyMode ? "Günlük" : "Bölüm " + level, chipStyle);
            if (garden == null && board != null && board.MoveLimit > 0)
            {
                // Meydan okuma: kalan hamle (azalınca turuncuya döner)
                int movesLeft = Mathf.Max(0, board.MovesLeft);
                GUI.color = movesLeft <= 3 ? new Color(1f, 0.75f, 0.6f) : Color.white;
                GUI.Label(new Rect(left + chipW + bh * 0.2f, top, chipW2, chipH), "Hamle " + movesLeft, chipStyle);
                GUI.color = Color.white;
            }
            else if (garden == null) GUI.Label(new Rect(left + chipW + bh * 0.2f, top, chipW2, chipH), "Işık " + PlayerPrefs.GetInt(LightKey, 0), chipStyle);

            settingsRect = new Rect(w - left - bh, top - (bh - chipH) * 0.5f, bh, bh);
            if (garden != null)
            {
                DrawGardenUi(w, h, bh);
                return;
            }
            if (!paused && IconButton(settingsRect, iconPause, null, roundStyle, 0.42f)) SetPaused(true);
            gardenRect = new Rect(settingsRect.x - bh * 1.2f, settingsRect.y, bh, bh);
            dailyRect = new Rect(gardenRect.x - bh * 1.2f, settingsRect.y, bh, bh);
            if (!paused)
            {
                if (IconButton(dailyRect, iconCalendar, null, roundStyle, 0.5f)) OpenDaily();
                if (!Daily.PuzzleSolvedToday && !dailyMode)
                    GUI.Label(new Rect(dailyRect.xMax - bh * 0.34f, dailyRect.y + bh * 0.02f, bh * 0.3f, bh * 0.3f), GUIContent.none, badgeStyle);
                if (IconButton(gardenRect, iconFlower, null, roundStyle, 0.5f)) OpenGarden();
                if (GardenData.HasUnseen) // görülmemiş büyüme: küçük kırmızı nokta
                    GUI.Label(new Rect(gardenRect.xMax - bh * 0.34f, gardenRect.y + bh * 0.02f, bh * 0.3f, bh * 0.3f), GUIContent.none, badgeStyle);
            }
            else gardenRect = Rect.zero;
            if (paused)
            {
                DrawPauseMenu(w, h, bh);
                return; // menü açıkken diğer düğmeler gizlenir
            }

            undoRect = new Rect(barX, by, bw, bh);
            jarRect = new Rect(barX + bw + gapX, by, bw, bh);
            shuffleRect = new Rect(barX + (bw + gapX) * 2f, by, bw, bh);
            restartRect = new Rect(barX + (bw + gapX) * 3f, by, bw, bh);

            if (!solved && !RuleCardOpen)
            {
                GUI.enabled = board != null && board.CanUndo;
                if (IconButton(undoRect, iconUndo, "Geri al", smallButtonStyle)) Undo();
                DrawCount(undoRect, Helpers.Count(Helper.Undo), bh);
                GUI.enabled = !usedExtraJar;
                if (IconButton(jarRect, iconPlus, "Kavanoz", smallButtonStyle)) AddJar();
                DrawCount(jarRect, Helpers.Count(Helper.Jar), bh);
                GUI.enabled = true;
                if (IconButton(shuffleRect, iconShuffle, "Karıştır", smallButtonStyle)) ShuffleBoard();
                DrawCount(shuffleRect, Helpers.Count(Helper.Shuffle), bh);
                if (IconButton(restartRect, iconRestart, "Baştan", smallButtonStyle)) LoadLevel(level, dailyMode);
            }
            DrawToast(w, h, bh);

            float nw = Mathf.Min(w * 0.6f, bh * 6f);
            nextRect = new Rect((w - nw) * 0.5f, h * 0.44f, nw, bh * 1.3f);
            if (showNext && IconButton(nextRect, iconPlayWhite, dailyMode ? "Maceraya dön" : "Sonraki bölüm", bigButtonStyle)) NextLevel();
            gardenNextRect = new Rect((w - nw) * 0.5f, nextRect.yMax + bh * 0.35f, nw, bh);
            if (showNext && GardenData.HasUnseen && IconButton(gardenNextRect, iconFlower, "Bahçeme bak", buttonStyle, 0.5f)) OpenGarden();

            DrawRuleLabels(bh);
            if (RuleCardOpen) DrawRuleCards(w, h, bh);
        }

        // ---------------------------------------------------------------- yaz bahçesi

        private GardenView garden;
        private Rect gardenRect, gardenNextRect, gardenBackRect;
        private GUIStyle badgeStyle, plantLabelStyle, wrapStyle, ruleChipStyle, smallButtonStyle, countStyle, countEmptyStyle;
        private Texture2D iconShuffle, iconCalendar, iconGift;
        private GUIStyle dayStyle, dayTodayStyle, dayBoxStyle, valueStyle;
        private SummerBackdrop backdrop;
        private bool dailyMode, showStreak;
        private Rect dailyRect;

        // ---------------------------------------------------------------- günlük ödüller ve mevsim

        private void OpenDaily()
        {
            if (dailyMode) { ShowToast("Günün bulmacasındasın"); return; }
            if (Daily.PuzzleSolvedToday) { ShowToast("Bugünün bulmacasını çözdün! Yarın yenisi gelecek."); return; }
            if (solved) return;
            LoadLevel(level, true);
            sound.LevelStart();
        }

        /// <summary>Art arda giriş ödülü kartı: 7 günlük seri, bugünün kutusu turuncu.</summary>
        private void DrawStreakCard(float w, float h, float bh)
        {
            int today = Daily.PendingDay;
            if (today == 0) { showStreak = false; return; }
            float pw = Mathf.Min(w * 0.92f, bh * 10f);
            panelRect = new Rect((w - pw) * 0.5f, h * 0.26f, pw, bh * 6.2f);
            GUI.Box(panelRect, GUIContent.none, panelStyle);
            float x = panelRect.x + pw * 0.05f, cw = pw * 0.9f, y = panelRect.y + bh * 0.5f;
            GUI.Label(new Rect(x, y, cw, bh), "Günlük ödül", titleStyle);
            y += bh * 0.95f;
            GUI.Label(new Rect(x, y, cw, bh * 0.7f), today == 1 ? "Her gün gel, ödüller büyüsün!" : "Seri: " + today + ". gün", wrapStyle);
            y += bh * 0.9f;
            float gap = cw * 0.015f, bw = (cw - gap * 6f) / 7f, boxH = bh * 1.75f;
            for (int d = 1; d <= 7; d++)
            {
                var r = new Rect(x + (d - 1) * (bw + gap), y, bw, boxH);
                bool isToday = d == today, past = d < today;
                GUI.color = past ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
                string text = d + ". gün\n" + (past ? "✓" : Daily.RewardShort(d));
                GUI.Label(r, text, isToday ? dayTodayStyle : dayBoxStyle);
                GUI.color = Color.white;
            }
            y += boxH + bh * 0.45f;
            if (IconButton(new Rect(x + cw * 0.18f, y, cw * 0.64f, bh * 1.1f), iconGift, "Ödülü al", bigButtonStyle, 0.55f))
            {
                int day = Daily.Claim();
                showStreak = false;
                if (day > 0)
                {
                    ShowToast("Günlük ödül: " + Daily.RewardText(day));
                    sound.Note(0, 0.45f, 1f); sound.Note(4, 0.4f, 1.5f); sound.Note(7, 0.4f, 2f);
                    fx.Burst(new Vector3(0, 0, 0), new Color(1f, 0.8f, 0.3f));
                }
            }
        }

        private static string SeasonLabel()
        {
            int c = Seasons.Choice;
            return c == 0 ? "Otomatik (" + Seasons.Names[(int)Seasons.Current] + ")" : Seasons.ChoiceNames[c];
        }

        /// <summary>Mevsim değişti: manzarayı yeniden boya, meyveleri mevsimlik olanlarla değiştir.</summary>
        private void ApplySeason()
        {
            backdrop.RefreshSeason();
            foreach (var list in bugs)
                foreach (var bug in list)
                    if (bug != null) bug.RefreshArt();
        }

        /// <summary>Ayar satırı: solda ikon ve ad, sağda değer; dokununca değer değişir.</summary>
        private bool ValueRow(Rect r, Texture icon, string label, string value)
        {
            float ih = r.height * 0.62f;
            GUI.DrawTexture(new Rect(r.x, r.y + (r.height - ih) * 0.5f, ih, ih), icon);
            GUI.Label(new Rect(r.x + ih * 1.45f, r.y, r.width * 0.4f, r.height), label, rowStyle);
            if (valueStyle == null || valueStyle.fontSize != Mathf.RoundToInt(chipStyle.fontSize * 0.75f))
                valueStyle = new GUIStyle(chipStyle) { fontSize = Mathf.RoundToInt(chipStyle.fontSize * 0.75f) };
            float vw = Mathf.Min(r.width * 0.55f, valueStyle.CalcSize(new GUIContent(value)).x + r.height * 0.8f);
            var vr = new Rect(r.xMax - vw, r.y, vw, r.height);
            GUI.Label(vr, value, valueStyle);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }
        private bool extraMovesUsed;

        private void OpenGarden()
        {
            if (garden != null) return;
            Deselect();
            boardRoot.gameObject.SetActive(false);
            garden = GardenView.Create(transform, cam, fx, sound);
        }

        private void CloseGarden()
        {
            if (garden == null) return;
            if (garden.Animating) GardenData.MarkAllSeen(); // erken çıkışta da görülmüş say
            Destroy(garden.gameObject);
            garden = null;
            boardRoot.gameObject.SetActive(true);
        }

        private void DrawGardenUi(float w, float h, float bh)
        {
            float top = h * 0.03f, chipH = bh * 0.85f;
            float tw = Mathf.Min(w * 0.7f, bh * 6f);
            GUI.Label(new Rect((w - tw) * 0.5f, top, tw, chipH), Seasons.GardenTitle, chipStyle);
            float sw = Mathf.Min(w * 0.8f, bh * 7f);
            GUI.Label(new Rect((w - sw) * 0.5f, top + chipH + bh * 0.15f, sw, chipH * 0.8f),
                      "Büyüme " + GardenData.TotalStages + "/" + GardenData.MaxStages + "   ·   Çiçek " + GardenData.Flowers, plantLabelStyle);

            // Bitki isimleri ve aşamaları
            foreach (var l in garden.Labels())
            {
                float lw = Mathf.Min(w * 0.3f, bh * 3.2f), lh = bh * 0.42f;
                var r = new Rect(l.screen.x - lw * 0.5f, l.screen.y + bh * 0.08f, lw, lh);
                var shadow = new Rect(r.x + 1, r.y + 2, r.width, r.height);
                GUI.color = new Color(0f, 0f, 0f, 0.55f);
                GUI.Label(shadow, l.name, plantLabelStyle);
                GUI.Label(new Rect(shadow.x, shadow.y + lh * 0.85f, lw, lh), l.stage, plantLabelStyle);
                GUI.color = Color.white;
                GUI.Label(r, l.name, plantLabelStyle);
                GUI.color = l.st >= GardenData.MaxStage ? new Color(1f, 0.88f, 0.4f) : new Color(0.85f, 1f, 0.8f);
                GUI.Label(new Rect(r.x, r.y + lh * 0.85f, lw, lh), l.stage, plantLabelStyle);
                GUI.color = Color.white;
            }

            float bw = Mathf.Min(w * 0.6f, bh * 5f);
            gardenBackRect = new Rect((w - bw) * 0.5f, h - bh * 1.15f - h * 0.03f, bw, bh * 1.15f);
            if (IconButton(gardenBackRect, iconPlayWhite, "Oyuna dön", bigButtonStyle)) CloseGarden();
        }

        /// <summary>
        /// Gölgeli düğme + solda ikon + yazı. İkonu ve yazıyı kendimiz yerleştiriyoruz ki
        /// her ekran boyutunda ikon yeterince büyük, yazı ortalı ve taşmasız olsun.
        /// </summary>
        private bool IconButton(Rect r, Texture icon, string text, GUIStyle style, float iconScale = 0.38f)
        {
            bool clicked = GUI.Button(r, GUIContent.none, style);
            bool pressed = GUI.enabled && r.Contains(Event.current.mousePosition) && Input.GetMouseButton(0);
            const float shadow = 6f; // dokudaki gölge payı (9 parçalı kenarda sabit piksel)
            float cy = r.y + (r.height - shadow) * 0.5f + (pressed ? 2f : 0f);
            float ih = r.height * iconScale;
            var oldColor = GUI.color;
            if (!GUI.enabled) GUI.color = new Color(oldColor.r, oldColor.g, oldColor.b, oldColor.a * 0.45f);

            if (string.IsNullOrEmpty(text))
            {
                GUI.DrawTexture(new Rect(r.center.x - ih * 0.5f, cy - ih * 0.5f, ih, ih), icon);
            }
            else
            {
                var content = new GUIContent(text);
                var ts = TextStyleFor(style);
                float tw = ts.CalcSize(content).x;
                float gap = ih * 0.3f, total = ih + gap + tw;
                float x0 = r.center.x - total * 0.5f;
                GUI.DrawTexture(new Rect(x0, cy - ih * 0.5f, ih, ih), icon);
                GUI.Label(new Rect(x0 + ih + gap, cy - r.height * 0.5f, tw + 4f, r.height), content, ts);
            }
            GUI.color = oldColor;
            return clicked;
        }

        private readonly Dictionary<GUIStyle, GUIStyle> textStyles = new Dictionary<GUIStyle, GUIStyle>();

        private GUIStyle TextStyleFor(GUIStyle button)
        {
            if (textStyles.TryGetValue(button, out var s)) return s;
            s = new GUIStyle { fontSize = button.fontSize, fontStyle = button.fontStyle, alignment = TextAnchor.MiddleLeft };
            s.normal.textColor = button.normal.textColor;
            textStyles[button] = s;
            return s;
        }

        // ---------------------------------------------------------------- ayarlar

        private bool paused, confirmQuit;
        private Rect settingsRect, panelRect;
        private GUIStyle panelStyle, titleStyle;

        /// <summary>Oyunu durdurur ya da devam ettirir: animasyonlar ve müzik donar, tahta dokunuş almaz.</summary>
        private void SetPaused(bool value)
        {
            paused = value;
            confirmQuit = false;
            Time.timeScale = value ? 0f : 1f;
            sound.SetPaused(value);
        }

        // Uygulama arka plana geçince (telefonda ana ekrana dönünce) oyun kendiliğinden duraklar
        private void OnApplicationPause(bool pause)
        {
            if (pause && !paused && sound != null) SetPaused(true);
        }

        /// <summary>
        /// Duraklatma menüsü: devam et, müzik ve efekt seslerini ayrı ayrı aç/kapat,
        /// ve onay sorarak oyundan çık.
        /// </summary>
        private void DrawPauseMenu(float w, float h, float bh)
        {
            float pw = Mathf.Min(w * 0.82f, bh * 9f);
            panelRect = new Rect((w - pw) * 0.5f, h * 0.22f, pw, confirmQuit ? bh * 4.4f : bh * 8.7f);
            GUI.Box(panelRect, GUIContent.none, panelStyle);

            float x = panelRect.x + pw * 0.09f, cw = pw * 0.82f;
            float y = panelRect.y + bh * 0.55f;

            if (confirmQuit)
            {
                GUI.Label(new Rect(x, y, cw, bh), "Oyundan çıkılsın mı?", titleStyle);
                y += bh * 1.6f;
                float half = (cw - bh * 0.3f) * 0.5f;
                if (GUI.Button(new Rect(x, y, half, bh), "Hayır", buttonStyle)) confirmQuit = false;
                if (GUI.Button(new Rect(x + half + bh * 0.3f, y, half, bh), "Evet, çık", dangerStyle)) QuitGame();
                return;
            }

            GUI.Label(new Rect(x, y, cw, bh), "Oyun duraklatıldı", titleStyle);

            y += bh * 1.4f;
            if (IconButton(new Rect(x, y, cw, bh * 1.15f), iconPlayWhite, "Devam et", bigButtonStyle))
                SetPaused(false);

            // Kısa açık/kapalı anahtarları: solda ikon ve ad, sağda kaydırmalı anahtar
            y += bh * 1.65f;
            if (SwitchRow(new Rect(x, y, cw, bh * 0.85f), iconMusic, "Müzik", sound.MusicOn))
                sound.MusicOn = !sound.MusicOn;

            y += bh * 1.1f;
            if (SwitchRow(new Rect(x, y, cw, bh * 0.85f), iconSpeaker, "Efekt sesleri", sound.SfxOn))
            {
                sound.SfxOn = !sound.SfxOn;
                if (sound.SfxOn) sound.Note(0, 0.5f, 1f); // açılınca küçük bir örnek ses
            }

            y += bh * 1.1f;
            if (ValueRow(new Rect(x, y, cw, bh * 0.85f), iconFlower, "Mevsim", SeasonLabel()))
            {
                Seasons.Choice = (Seasons.Choice + 1) % 4;
                ApplySeason();
            }

            y += bh * 1.45f;
            float qw = cw * 0.62f;
            if (IconButton(new Rect(x + (cw - qw) * 0.5f, y, qw, bh * 0.95f), iconExit, "Oyundan çık", quitStyle))
                confirmQuit = true;
        }

        /// <summary>Bir ayar satırı çizer; satırın herhangi bir yerine dokunmak anahtarı çevirir.</summary>
        private bool SwitchRow(Rect r, Texture icon, string label, bool on)
        {
            float ih = r.height * 0.62f;
            GUI.DrawTexture(new Rect(r.x, r.y + (r.height - ih) * 0.5f, ih, ih), icon);
            GUI.Label(new Rect(r.x + ih * 1.45f, r.y, r.width * 0.6f, r.height), label, rowStyle);
            float sh = r.height * 0.82f, sw = sh * 120f / 68f;
            GUI.DrawTexture(new Rect(r.xMax - sw, r.y + (r.height - sh) * 0.5f, sw, sh), on ? switchOn : switchOff);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        private static void QuitGame()
        {
            PlayerPrefs.Save(); // ilerleme ve ayarlar kaybolmasın
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private bool OverGuiButton(Vector3 screen)
        {
            var p = new Vector2(screen.x, Screen.height - screen.y); // GUI y ekseni ters
            if (settingsRect.Contains(p) || gardenRect.Contains(p) || dailyRect.Contains(p) || ((paused || RuleCardOpen) && panelRect.Contains(p))) return true;
            return undoRect.Contains(p) || jarRect.Contains(p) || shuffleRect.Contains(p) || restartRect.Contains(p) || (showNext && nextRect.Contains(p));
        }

        private void EnsureStyles()
        {
            if (labelStyle != null && stylesForHeight == Screen.height) return;
            stylesForHeight = Screen.height;
            textStyles.Clear();
            int fs = Mathf.RoundToInt(UiUnit() * 0.43f);
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = fs, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = Palette.UiText;

            // Açık krem düğme (koyu yeşil yazı), turuncu ana düğme (beyaz yazı), mercan "çık" düğmesi
            var cream = MakeButtonStyle(Mathf.RoundToInt(fs * 0.85f), UiSkin.TextDark,
                new Color(1f, 1f, 0.97f), new Color(0.93f, 0.96f, 0.88f), new Color(0.55f, 0.70f, 0.48f));
            buttonStyle = cream;
            quitStyle = MakeButtonStyle(Mathf.RoundToInt(fs * 0.9f), UiSkin.TextDanger,
                new Color(1f, 1f, 0.97f), new Color(0.97f, 0.92f, 0.88f), new Color(0.85f, 0.62f, 0.55f));
            bigButtonStyle = MakeButtonStyle(Mathf.RoundToInt(fs * 1.25f), Color.white,
                new Color(1f, 0.66f, 0.30f), new Color(0.96f, 0.47f, 0.20f), new Color(0.80f, 0.36f, 0.12f));
            dangerStyle = MakeButtonStyle(fs, Color.white,
                new Color(0.98f, 0.50f, 0.42f), new Color(0.88f, 0.32f, 0.27f), new Color(0.70f, 0.22f, 0.18f));
            roundStyle = MakeButtonStyle(fs, UiSkin.TextDark,
                new Color(1f, 1f, 0.97f), new Color(0.93f, 0.96f, 0.88f), new Color(0.55f, 0.70f, 0.48f));
            roundStyle.padding = new RectOffset(fs / 2 + 2, fs / 2 + 2, fs / 2, fs / 2 + 4);

            chipStyle = new GUIStyle(labelStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, border = new RectOffset(18, 18, 18, 18) };
            chipStyle.normal.background = UiSkin.Chip();
            chipStyle.normal.textColor = UiSkin.TextDark;

            titleStyle = new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(fs * 1.3f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = UiSkin.TextDark;
            rowStyle = new GUIStyle(labelStyle) { fontStyle = FontStyle.Bold };
            rowStyle.normal.textColor = UiSkin.TextDark;
            badgeStyle = new GUIStyle { normal = { background = UiSkin.Surface(new Color(0.95f, 0.3f, 0.3f), new Color(0.85f, 0.2f, 0.2f), Color.white, false, 12) }, border = new RectOffset(13, 13, 13, 13) };
            plantLabelStyle = new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(fs * 0.72f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow };
            plantLabelStyle.normal.textColor = Color.white;
            wrapStyle = new GUIStyle(labelStyle) { wordWrap = true, alignment = TextAnchor.UpperCenter, fontSize = Mathf.RoundToInt(fs * 0.9f) };
            wrapStyle.normal.textColor = UiSkin.TextDark;
            popupStyle = new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(fs * 1.35f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            popupStyle.normal.textColor = Color.white;
            smallButtonStyle = MakeButtonStyle(Mathf.RoundToInt(fs * 0.74f), UiSkin.TextDark,
                new Color(1f, 1f, 0.97f), new Color(0.93f, 0.96f, 0.88f), new Color(0.55f, 0.70f, 0.48f));
            countStyle = new GUIStyle(badgeStyle) { fontSize = Mathf.RoundToInt(fs * 0.62f), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            countStyle.normal.background = UiSkin.Surface(new Color(1f, 0.66f, 0.30f), new Color(0.96f, 0.47f, 0.20f), Color.white, false, 12);
            countStyle.normal.textColor = Color.white;
            countEmptyStyle = new GUIStyle(countStyle);
            countEmptyStyle.normal.background = UiSkin.Surface(new Color(0.75f, 0.75f, 0.72f), new Color(0.6f, 0.6f, 0.58f), Color.white, false, 12);

            panelStyle = new GUIStyle { border = UiSkin.Border };
            panelStyle.normal.background = UiSkin.Surface(new Color(1f, 1f, 0.98f), new Color(0.96f, 0.98f, 0.93f), new Color(0.75f, 0.85f, 0.70f));

            var dark = UiSkin.TextDark;
            iconPause = UiSkin.MakeIcon(UiSkin.Icon.Pause, dark);
            iconFlower = UiSkin.MakeIcon(UiSkin.Icon.Flower, new Color(0.85f, 0.35f, 0.45f));
            iconUndo = UiSkin.MakeIcon(UiSkin.Icon.Undo, dark);
            iconPlus = UiSkin.MakeIcon(UiSkin.Icon.Plus, dark);
            iconRestart = UiSkin.MakeIcon(UiSkin.Icon.Restart, dark);
            iconShuffle = UiSkin.MakeIcon(UiSkin.Icon.Shuffle, dark);
            iconCalendar = UiSkin.MakeIcon(UiSkin.Icon.Calendar, new Color(0.25f, 0.45f, 0.75f));
            iconGift = UiSkin.MakeIcon(UiSkin.Icon.Gift, Color.white);
            dayStyle = new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(fs * 0.52f), alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Bold };
            dayStyle.normal.textColor = UiSkin.TextDark;
            dayTodayStyle = new GUIStyle(dayStyle);
            dayTodayStyle.normal.textColor = Color.white;
            dayTodayStyle.normal.background = countStyle.normal.background;
            dayTodayStyle.border = new RectOffset(13, 13, 13, 13);
            dayBoxStyle = new GUIStyle(dayStyle) { border = new RectOffset(18, 18, 18, 18) };
            dayBoxStyle.normal.background = UiSkin.Chip();
            iconPlayWhite = UiSkin.MakeIcon(UiSkin.Icon.Play, Color.white);
            iconExit = UiSkin.MakeIcon(UiSkin.Icon.Exit, UiSkin.TextDanger);
            iconMusic = UiSkin.MakeIcon(UiSkin.Icon.Music, dark);
            iconSpeaker = UiSkin.MakeIcon(UiSkin.Icon.Speaker, dark);
            switchOn = UiSkin.Switch(true);
            switchOff = UiSkin.Switch(false);
        }

        private int stylesForHeight;
        private Vector2Int lastScreen;

        /// <summary>Arayüzün temel ölçüsü (düğme yüksekliği, piksel). Küçük/yatay pencerede de okunur kalır.</summary>
        private static float UiUnit() => Mathf.Max(Screen.height * 0.065f, 44f);

        /// <summary>Üst etiketlerin ve alt düğmelerin kapladığı ekran oranı (kavanoz yerleşimi bunları boş bırakır).</summary>
        private static void UiBands(out float topUi, out float bottomUi)
        {
            float h = Mathf.Max(1, Screen.height), bh = UiUnit();
            topUi = (h * 0.03f + bh + 6f) / h;
            bottomUi = (h * 0.03f + bh + 8f) / h;
        }

        private GUIStyle chipStyle, rowStyle, roundStyle, quitStyle, dangerStyle, popupStyle;
        private Texture2D iconFlower, iconPause, iconUndo, iconPlus, iconRestart, iconPlayWhite, iconExit, iconMusic, iconSpeaker;
        private Texture2D switchOn, switchOff;

        private static GUIStyle MakeButtonStyle(int fontSize, Color text, Color top, Color bottom, Color edge)
        {
            var s = new GUIStyle
            {
                fontSize = fontSize,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                imagePosition = ImagePosition.ImageLeft,
                border = UiSkin.Border,
                padding = new RectOffset(fontSize / 2, fontSize / 2, fontSize / 3, fontSize / 3 + 6),
            };
            s.normal.background = UiSkin.Surface(top, bottom, edge);
            s.hover.background = UiSkin.Surface(Color.Lerp(top, Color.white, 0.25f), Color.Lerp(bottom, Color.white, 0.2f), edge);
            s.active.background = UiSkin.Surface(bottom, Color.Lerp(bottom, Color.black, 0.08f), edge, true);
            s.normal.textColor = s.hover.textColor = s.active.textColor = text;
            s.active.textColor = Color.Lerp(text, Color.black, 0.1f);
            return s;
        }
    }
}
