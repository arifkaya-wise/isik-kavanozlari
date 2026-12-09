using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>Gece temalı renkler. Ateş böcekleri sıcak ve doygun, arka plan koyu.</summary>
    public static class Palette
    {
        public static readonly Color[] Bugs =
        {
            new Color(1.00f, 0.82f, 0.30f), // amber
            new Color(0.45f, 0.95f, 0.55f), // nane yeşili
            new Color(0.40f, 0.78f, 1.00f), // gök mavisi
            new Color(1.00f, 0.50f, 0.62f), // gül
            new Color(0.78f, 0.58f, 1.00f), // lavanta
            new Color(1.00f, 0.62f, 0.28f), // turuncu
            new Color(0.35f, 0.95f, 0.92f), // turkuaz
            new Color(0.96f, 0.96f, 0.86f), // süt beyazı
            new Color(0.80f, 1.00f, 0.35f), // limon
            new Color(1.00f, 0.42f, 0.90f), // fuşya
        };

        public static readonly Color SkyEvening = new Color(0.10f, 0.11f, 0.24f);
        public static readonly Color SkyNight = new Color(0.03f, 0.03f, 0.10f);
        public static readonly Color JarGlass = new Color(0.75f, 0.85f, 1.00f, 1f);
    }
}
