using UnityEngine;

namespace IsikKavanozlari.Game
{
    public enum Helper { Undo, Jar, Shuffle }

    /// <summary>
    /// Yardımcı hakları: geri al, ekstra kavanoz ve karıştır. Şimdilik ücretsiz ve sınırlı;
    /// bölüm bitirerek ve günlük ödüllerle kazanılır. (İleride ödüllü reklamla da hak verilecek.)
    /// </summary>
    public static class Helpers
    {
        private const string VersionKey = "yardim_surum";
        private static readonly string[] Keys = { "yardim_geri", "yardim_kavanoz", "yardim_karistir" };
        private static readonly int[] StartCounts = { 5, 3, 3 };
        private static readonly int[] Caps = { 30, 15, 15 };
        public static readonly string[] Names = { "Geri al", "Kavanoz", "Karıştır" };

        public static void Init()
        {
            if (PlayerPrefs.GetInt(VersionKey, 0) >= 1) return;
            for (int i = 0; i < Keys.Length; i++) PlayerPrefs.SetInt(Keys[i], StartCounts[i]);
            PlayerPrefs.SetInt(VersionKey, 1);
            PlayerPrefs.Save();
        }

        public static int Count(Helper h) => PlayerPrefs.GetInt(Keys[(int)h], 0);

        /// <summary>Bir hak harcar; hak yoksa false döner.</summary>
        public static bool Use(Helper h)
        {
            int n = Count(h);
            if (n <= 0) return false;
            PlayerPrefs.SetInt(Keys[(int)h], n - 1);
            PlayerPrefs.Save();
            return true;
        }

        public static void Add(Helper h, int amount)
        {
            PlayerPrefs.SetInt(Keys[(int)h], Mathf.Clamp(Count(h) + amount, 0, Caps[(int)h]));
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Bölüm ödülü: her bölüm +1 geri al; her 3 bölümde bir sırayla kavanoz ya da karıştır.
        /// Ekranda gösterilecek kısa metni döner.
        /// </summary>
        public static string RewardForLevel(int level)
        {
            Add(Helper.Undo, 1);
            string text = "+1 Geri al";
            if (level % 3 == 0)
            {
                var extra = (level / 3) % 2 == 0 ? Helper.Shuffle : Helper.Jar;
                Add(extra, 1);
                text += " · +1 " + Names[(int)extra];
            }
            return text;
        }
    }
}
