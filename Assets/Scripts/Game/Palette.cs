using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Yaz temalı renkler. Her "renk" bir meyvedir; buradaki renk o meyvenin
    /// ışık halesi ve kavanoz parıltısı için kullanılır. Arka plan beyaz.
    /// Sıra ProceduralArt.Fruit ile aynıdır.
    /// </summary>
    public static class Palette
    {
        public static readonly string[] FruitNames =
        {
            "Çilek", "Portakal", "Üzüm", "Karpuz", "Limon",
            "Kiraz", "Kivi", "Şeftali", "Yaban mersini", "Armut",
        };

        public static readonly Color[] Bugs =
        {
            new Color(0.93f, 0.20f, 0.27f), // çilek
            new Color(1.00f, 0.58f, 0.10f), // portakal
            new Color(0.56f, 0.27f, 0.72f), // üzüm
            new Color(0.30f, 0.72f, 0.30f), // karpuz (kabuk yeşili)
            new Color(1.00f, 0.86f, 0.15f), // limon
            new Color(0.72f, 0.06f, 0.18f), // kiraz
            new Color(0.50f, 0.70f, 0.18f), // kivi
            new Color(1.00f, 0.66f, 0.50f), // şeftali
            new Color(0.25f, 0.36f, 0.80f), // yaban mersini
            new Color(0.80f, 0.84f, 0.30f), // armut
        };

        // Asıl arka plan SummerBackdrop'ta çizilir; bu renk yalnızca onun arkasında kalır.
        public static readonly Color SkyEvening = new Color(0.36f, 0.66f, 0.95f);
        public static readonly Color SkyNight = new Color(0.36f, 0.66f, 0.95f);
        public static readonly Color JarGlass = new Color(0.36f, 0.48f, 0.62f, 1f);
        public static readonly Color UiText = new Color(0.20f, 0.22f, 0.28f, 0.95f);
    }
}
