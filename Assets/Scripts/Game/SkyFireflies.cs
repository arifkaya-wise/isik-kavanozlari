using System.Collections.Generic;
using UnityEngine;

namespace IsikKavanozlari.Game
{
    /// <summary>
    /// Arka planda süzülen ateş böcekleri. Oyuncu ışık kazandıkça çoğalırlar:
    /// gece bahçesi metasının prototipteki en basit hali.
    /// </summary>
    public sealed class SkyFireflies : MonoBehaviour
    {
        private Camera cam;
        private readonly List<SpriteRenderer> flies = new List<SpriteRenderer>();
        private readonly List<Vector4> motion = new List<Vector4>(); // x,y: merkez, z: faz, w: hız

        public static SkyFireflies Create(Transform parent, Camera cam)
        {
            var go = new GameObject("GokyuzuBocekleri");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<SkyFireflies>();
            s.cam = cam;
            return s;
        }

        public void SetCount(int count)
        {
            while (flies.Count < count) Spawn();
        }

        private void Spawn()
        {
            var go = new GameObject("Bocek");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralArt.SoftGlow;
            sr.sortingOrder = -10;
            sr.color = Color.Lerp(Palette.Bugs[0], Color.white, Random.value * 0.4f);
            go.transform.localScale = Vector3.one * Random.Range(0.12f, 0.3f);
            flies.Add(sr);
            motion.Add(new Vector4(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.value * 100f, Random.Range(0.15f, 0.4f)));
        }

        private void Update()
        {
            if (cam == null) return;
            float h = cam.orthographicSize, w = h * cam.aspect;
            float t = Time.time;
            for (int i = 0; i < flies.Count; i++)
            {
                var m = motion[i];
                float x = m.x * w + Mathf.Sin(t * m.w + m.z) * 0.8f;
                float y = m.y * h + Mathf.Sin(t * m.w * 0.7f + m.z * 1.3f) * 0.6f;
                flies[i].transform.position = new Vector3(x, y, 1);
                var c = flies[i].color;
                c.a = 0.25f + 0.25f * Mathf.Sin(t * (0.8f + m.w) + m.z);
                flies[i].color = c;
            }
        }
    }
}
