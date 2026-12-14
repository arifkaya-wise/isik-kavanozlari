using System;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    public enum Season { Summer, Autumn, Winter }

    /// <summary>
    /// Mevsimlik tema: tarihe göre kendiliğinden seçilir (Aralık-Şubat kış, Eylül-Kasım sonbahar,
    /// diğer aylar yaz) ya da ayarlardan elle seçilir.
    /// </summary>
    public static class Seasons
    {
        private const string Key = "mevsim"; // 0 otomatik, 1 yaz, 2 sonbahar, 3 kış
        public static readonly string[] ChoiceNames = { "Otomatik", "Yaz", "Sonbahar", "Kış" };
        public static readonly string[] Names = { "Yaz", "Sonbahar", "Kış" };

        public static int Choice
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, 3);
            set { PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, 3)); PlayerPrefs.Save(); }
        }

        public static Season Auto(DateTime date)
        {
            int m = date.Month;
            if (m == 12 || m <= 2) return Season.Winter;
            if (m >= 9) return Season.Autumn;
            return Season.Summer;
        }

        public static Season Current => Choice == 0 ? Auto(DateTime.Now) : (Season)(Choice - 1);

        public static string GardenTitle => Current == Season.Winter ? "Kış Bahçem" : Current == Season.Autumn ? "Sonbahar Bahçem" : "Yaz Bahçem";
    }

    /// <summary>
    /// Günlük ödüller: art arda giriş serisi (7 günlük döngü) ve günün bulmacası.
    /// </summary>
    public static class Daily
    {
        private const string LastClaimKey = "gunluk_giris";
        private const string StreakKey = "gunluk_seri";
        private const string PuzzleKey = "gunluk_cozuldu";

        // Gün başına ödül: (geri al, kavanoz, karıştır)
        private static readonly int[,] Rewards =
        {
            { 2, 0, 0 }, { 0, 0, 1 }, { 3, 0, 0 }, { 0, 1, 0 }, { 3, 0, 1 }, { 0, 1, 1 }, { 5, 2, 2 },
        };

        public static int DateKey(DateTime d) => d.Year * 10000 + d.Month * 100 + d.Day;
        public static int Today => DateKey(DateTime.Now);
        private static int Yesterday => DateKey(DateTime.Now.AddDays(-1));

        /// <summary>Bugün alınacak ödülün serideki günü (1-7); bugün zaten alındıysa 0.</summary>
        public static int PendingDay
        {
            get
            {
                int last = PlayerPrefs.GetInt(LastClaimKey, 0);
                if (last == Today) return 0;
                int streak = PlayerPrefs.GetInt(StreakKey, 0);
                return last == Yesterday ? streak % 7 + 1 : 1;
            }
        }

        /// <summary>Seride bugüne kadar alınan gün sayısı (kart için).</summary>
        public static int ClaimedDays
        {
            get
            {
                int last = PlayerPrefs.GetInt(LastClaimKey, 0);
                int streak = PlayerPrefs.GetInt(StreakKey, 0);
                if (last == Today) return (streak - 1) % 7 + 1;
                return last == Yesterday ? streak % 7 : 0;
            }
        }

        public static string RewardText(int day)
        {
            int i = Mathf.Clamp(day, 1, 7) - 1;
            var parts = new System.Collections.Generic.List<string>();
            for (int h = 0; h < 3; h++)
                if (Rewards[i, h] > 0) parts.Add("+" + Rewards[i, h] + " " + Helpers.Names[h]);
            return string.Join(" · ", parts);
        }

        public static string RewardShort(int day)
        {
            int i = Mathf.Clamp(day, 1, 7) - 1;
            var parts = new System.Collections.Generic.List<string>();
            string[] shortNames = { "Geri", "Kav.", "Kar." };
            for (int h = 0; h < 3; h++)
                if (Rewards[i, h] > 0) parts.Add(Rewards[i, h] + " " + shortNames[h]);
            return string.Join("\n", parts);
        }

        /// <summary>Bugünün ödülünü verir ve seriyi ilerletir; verilen günü döner (0: zaten alınmış).</summary>
        public static int Claim()
        {
            int day = PendingDay;
            if (day == 0) return 0;
            for (int h = 0; h < 3; h++) Helpers.Add((Helper)h, Rewards[day - 1, h]);
            int last = PlayerPrefs.GetInt(LastClaimKey, 0);
            int streak = last == Yesterday ? PlayerPrefs.GetInt(StreakKey, 0) + 1 : 1;
            PlayerPrefs.SetInt(StreakKey, streak);
            PlayerPrefs.SetInt(LastClaimKey, Today);
            PlayerPrefs.Save();
            return day;
        }

        public static bool PuzzleSolvedToday => PlayerPrefs.GetInt(PuzzleKey, 0) == Today;

        /// <summary>Günün bulmacası çözülünce: hak ödülü, ekranda gösterilecek metni döner.</summary>
        public static string SolvePuzzle()
        {
            if (PuzzleSolvedToday) return "Bugünün bulmacası zaten çözüldü";
            PlayerPrefs.SetInt(PuzzleKey, Today);
            Helpers.Add(Helper.Undo, 2);
            Helpers.Add(Helper.Jar, 1);
            Helpers.Add(Helper.Shuffle, 1);
            PlayerPrefs.Save();
            return "+2 Geri al · +1 Kavanoz · +1 Karıştır";
        }
    }
}
