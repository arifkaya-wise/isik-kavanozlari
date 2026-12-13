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
            SummerBackdrop.Create(transform, cam);
            sound = SoundSynth.Create(transform);
            sky = SkyFireflies.Create(transform, cam);
            sky.SetCount(TargetSkyCount());

            level = PlayerPrefs.GetInt(LevelKey, 1);
            LoadLevel(level);
        }

        // ---------------------------------------------------------------- bölüm kurulumu

        private void LoadLevel(int lvl)
        {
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

            board = LevelGenerator.Generate(lvl);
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
        }

        private void AddJarView(Vector3 pos)
        {
            jars.Add(JarView.Create(boardRoot, board.Capacity, pos));
            bugs.Add(new List<BugView>());
        }

        /// <summary>Kavanozları bir ya da iki sıraya dizer ve kamerayı sığdırır.</summary>
        private List<Vector3> Layout(int count, int capacity)
        {
            int rows = count <= 5 ? 1 : 2;
            int perRow = Mathf.CeilToInt(count / (float)rows);
            float jarHeight = capacity * JarView.SlotHeight + JarView.BottomPad;
            float rowGap = jarHeight + 2.6f; // üst sıranın altında, alt sıranın havadaki grubu için yer

            var result = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                int row = i / perRow;
                int col = i % perRow;
                int inRow = Mathf.Min(perRow, count - row * perRow);
                float x = (col - (inRow - 1) * 0.5f) * JarSpacing;
                float y = (rows == 1 ? -jarHeight * 0.5f : (row == 0 ? 0.4f : -rowGap + 0.4f)) - 0.3f;
                result.Add(new Vector3(x, y, 0));
            }

            float width = perRow * JarSpacing + 0.8f;
            float height = rows * rowGap + 3.5f;
            cam.orthographicSize = Mathf.Max(height * 0.5f, width / cam.aspect * 0.5f);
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

        private int SelectedRun(int jar) => jar == selected ? board.Jars[jar].TopRunLength() : 0;

        // ---------------------------------------------------------------- girdi

        private void Update()
        {
            // Esc (Android'de geri tuşu) menüyü açar/kapatır; çıkış onayı açıksa önce onu kapatır
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (confirmQuit) confirmQuit = false;
                else SetPaused(!paused);
            }

            UpdateSky();
            if (solved || paused) return; // duraklatılmışken oyun tahtası dokunuşları almaz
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
            if (j.IsEmpty || j.IsComplete) { jars[jar].Nudge(); sound.Bump(); return; }
            selected = jar;
            int run = j.TopRunLength();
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
                // Geçersiz hamle: hedefte nazik bir sallanma; grup havada kalır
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
            AnimateMove(move, 0f);
            // Taşınamayan (yer kalmadığı için) böcekler kaynağa geri iner
            for (int k = 0; k < bugs[from].Count; k++) bugs[from][k].FlyTo(jars[from].SlotPosition(k), 0.22f, 0f);

            if (board.IsSolved) StartCoroutine(Celebrate());
        }

        private void AnimateMove(Move move, float baseDelay)
        {
            var src = bugs[move.From];
            var dst = bugs[move.To];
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
                bug.FlyTo(jars[move.To].SlotPosition(slot), 0.36f, 1.1f, delay, () =>
                {
                    // Her böcek konarken kendi notasını biraz yükselerek çalar
                    sound.Note(move.Color, 0.5f, 1f + noteIndex * 0.06f);
                    if (last) RefreshCompletion(toJar);
                });
            }
            if (move.Count > 0) RefreshCompletion(move.From);
        }

        private void RefreshCompletion(int jar)
        {
            if (jar >= board.Jars.Count) return;
            var j = board.Jars[jar];
            bool complete = j.IsComplete;
            if (complete == jars[jar].Completed) return;
            // Kapak cama değdiği an kapanma sesi çalar ve telefon titrer
            jars[jar].SetCompleted(complete, Palette.Bugs[j.Top < 0 ? 0 : j.Top],
                                   complete ? () => { sound.Lid(); Haptic(); } : (System.Action)null);
            if (complete) completedThisLevel++;
            else completedThisLevel = Mathf.Max(0, completedThisLevel - 1);
        }

        // ---------------------------------------------------------------- yardımlar

        private void Undo()
        {
            if (solved || !board.CanUndo) return;
            Deselect();
            board.Undo(out var m);
            if (m.AddedJar)
            {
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
        }

        private void AddJar()
        {
            if (solved || usedExtraJar) return;
            Deselect();
            usedExtraJar = true;
            board.AddEmptyJar();
            AddJarView(new Vector3(0, -20, 0));
            Relayout();
            sound.Note(4, 0.4f, 1.5f);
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
            yield return new WaitForSeconds(0.7f);

            // Arpej: tamamlanan her kavanozun notası sırayla
            for (int i = 0; i < jars.Count; i++)
            {
                if (bugs[i].Count == 0) continue;
                sound.Note(bugs[i][0].ColorIndex, 0.45f, 1f);
                yield return new WaitForSeconds(0.12f);
            }

            // Böcekler gökyüzüne yükselir ve bahçeyi aydınlatır
            float top = cam.orthographicSize + 1f;
            int n = 0;
            foreach (var list in bugs)
                foreach (var bug in list)
                    bug.Release(new Vector3(Random.Range(-3f, 3f), top + Random.Range(0f, 2f), 0), 0.04f * n++);

            int gained = completedThisLevel;
            PlayerPrefs.SetInt(LightKey, PlayerPrefs.GetInt(LightKey, 0) + gained);
            PlayerPrefs.SetInt(LevelKey, level + 1);
            PlayerPrefs.Save();
            sky.SetCount(TargetSkyCount());

            yield return new WaitForSeconds(1.6f);
            showNext = true;
        }

        private void NextLevel()
        {
            level = PlayerPrefs.GetInt(LevelKey, level + 1);
            LoadLevel(level);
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

        private Rect undoRect, jarRect, restartRect, nextRect;

        private void OnGUI()
        {
            EnsureStyles();
            float w = Screen.width, h = Screen.height;
            float bw = w * 0.28f, bh = h * 0.065f, by = h - bh - h * 0.03f;

            GUI.Label(new Rect(w * 0.05f, h * 0.03f, w * 0.5f, bh), "Bölüm " + level, labelStyle);
            GUI.Label(new Rect(w * 0.42f, h * 0.03f, w * 0.3f, bh), "Işık " + PlayerPrefs.GetInt(LightKey, 0), labelStyle);

            settingsRect = new Rect(w * 0.70f, h * 0.03f, w * 0.26f, bh);
            if (!paused && GUI.Button(settingsRect, "Duraklat", buttonStyle)) SetPaused(true);
            if (paused)
            {
                DrawPauseMenu(w, h, bh);
                return; // menü açıkken diğer düğmeler gizlenir
            }

            undoRect = new Rect(w * 0.04f, by, bw, bh);
            jarRect = new Rect(w * 0.36f, by, bw, bh);
            restartRect = new Rect(w * 0.68f, by, bw, bh);

            if (!solved)
            {
                GUI.enabled = board != null && board.CanUndo;
                if (GUI.Button(undoRect, "Geri al", buttonStyle)) Undo();
                GUI.enabled = !usedExtraJar;
                if (GUI.Button(jarRect, "+ Kavanoz", buttonStyle)) AddJar();
                GUI.enabled = true;
                if (GUI.Button(restartRect, "Baştan", buttonStyle)) LoadLevel(level);
            }

            nextRect = new Rect(w * 0.2f, h * 0.44f, w * 0.6f, h * 0.09f);
            if (showNext && GUI.Button(nextRect, "Sonraki bölüm", bigButtonStyle)) NextLevel();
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
            float row = bh * 1.5f;
            panelRect = new Rect(w * 0.1f, h * 0.22f, w * 0.8f, confirmQuit ? bh * 5.4f : bh * 8.3f);
            GUI.Box(panelRect, GUIContent.none, panelStyle);

            float x = panelRect.x + panelRect.width * 0.08f, cw = panelRect.width * 0.84f;
            float y = panelRect.y + bh * 0.5f;

            if (confirmQuit)
            {
                GUI.Label(new Rect(x, y, cw, bh * 1.2f), "Oyundan çıkılsın mı?", titleStyle);
                y += bh * 1.8f;
                if (GUI.Button(new Rect(x, y, cw, bh * 1.2f), "Evet, çık", buttonStyle)) QuitGame();
                y += row;
                if (GUI.Button(new Rect(x, y, cw, bh * 1.2f), "Hayır, geri dön", buttonStyle)) confirmQuit = false;
                return;
            }

            GUI.Label(new Rect(x, y, cw, bh * 1.2f), "Oyun duraklatıldı", titleStyle);

            y += bh * 1.6f;
            if (GUI.Button(new Rect(x, y, cw, bh * 1.2f), "Devam et", bigButtonStyle)) SetPaused(false);

            y += row;
            if (GUI.Button(new Rect(x, y, cw, bh * 1.2f), "Müzik: " + (sound.MusicOn ? "Açık" : "Kapalı"), buttonStyle))
                sound.MusicOn = !sound.MusicOn;

            y += row;
            if (GUI.Button(new Rect(x, y, cw, bh * 1.2f), "Efekt sesleri: " + (sound.SfxOn ? "Açık" : "Kapalı"), buttonStyle))
            {
                sound.SfxOn = !sound.SfxOn;
                if (sound.SfxOn) sound.Note(0, 0.5f, 1f); // açılınca küçük bir örnek ses
            }

            y += row;
            if (GUI.Button(new Rect(x, y, cw, bh * 1.2f), "Oyundan çık", buttonStyle)) confirmQuit = true;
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
            if (settingsRect.Contains(p) || (paused && panelRect.Contains(p))) return true;
            return undoRect.Contains(p) || jarRect.Contains(p) || restartRect.Contains(p) || (showNext && nextRect.Contains(p));
        }

        private void EnsureStyles()
        {
            if (labelStyle != null) return;
            int fs = Mathf.RoundToInt(Screen.height / 34f);
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = fs, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = Palette.UiText;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = fs };
            bigButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(fs * 1.4f) };
            titleStyle = new GUIStyle(labelStyle) { fontSize = Mathf.RoundToInt(fs * 1.3f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(1f, 1f, 1f, 0.94f));
            bg.Apply();
            panelStyle = new GUIStyle(GUI.skin.box);
            panelStyle.normal.background = bg;
        }
    }
}
