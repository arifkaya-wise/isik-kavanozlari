using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Oyunu sahne dosyasına ihtiyaç duymadan kurar: hangi sahne açılırsa açılsın,
    /// Play'e basınca GameController oluşturulur.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindAnyObjectByType<GameController>() != null) return;
            Screen.orientation = ScreenOrientation.Portrait;
            var go = new GameObject("IsikKavanozlari");
            go.AddComponent<GameController>();
        }
    }
}
