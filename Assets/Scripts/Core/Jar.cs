using System.Collections.Generic;

namespace IsikKavanozlari.Core
{
    /// <summary>
    /// Bir kavanoz: alttan üste doğru meyve renklerini tutan bir yığın.
    /// Renkler 0'dan başlayan tamsayılardır.
    /// Özel kurallar:
    /// - Buz: her meyvenin bir "erime eşiği" vardır (0 = buzsuz). Tahtada o kadar kavanoz
    ///   tamamlanana kadar meyve donuktur ve yerinden oynatılamaz.
    /// - Kilit: kavanoz, tahtada LockUntil kadar kavanoz tamamlanana kadar kilitlidir;
    ///   ne meyve verir ne alır.
    /// - Küçük kavanoz: tek meyve alan ara kavanoz. Hiçbir zaman "tamamlanmış" sayılmaz;
    ///   bölüm bitince boş olmalıdır.
    /// </summary>
    public sealed class Jar
    {
        public readonly int Capacity;
        public readonly bool Small;
        public readonly int LockUntil;
        private readonly List<int> items;
        private readonly List<int> ice;

        public Jar(int capacity, IEnumerable<int> contents = null, IEnumerable<int> iceUntil = null,
                   int lockUntil = 0, bool small = false)
        {
            Capacity = capacity;
            Small = small;
            LockUntil = lockUntil;
            items = contents == null ? new List<int>() : new List<int>(contents);
            ice = iceUntil == null ? new List<int>() : new List<int>(iceUntil);
            while (ice.Count < items.Count) ice.Add(0);
            if (items.Count > capacity)
                throw new System.ArgumentException("Kavanoz kapasitesi aşıldı");
        }

        public IReadOnlyList<int> Items => items;
        public int Count => items.Count;
        public bool IsEmpty => items.Count == 0;
        public bool IsFull => items.Count == Capacity;
        public int FreeSpace => Capacity - items.Count;

        /// <summary>i. meyvenin erime eşiği (0 = hiç buzlu değil).</summary>
        public int IceAt(int i) => ice[i];

        /// <summary>En üstteki renk. Boşsa -1.</summary>
        public int Top => items.Count == 0 ? -1 : items[items.Count - 1];

        /// <summary>En üstte art arda duran aynı renkli meyve sayısı (buz dikkate alınmaz).</summary>
        public int TopRunLength()
        {
            if (items.Count == 0) return 0;
            int top = Top;
            int n = 0;
            for (int i = items.Count - 1; i >= 0 && items[i] == top; i--) n++;
            return n;
        }

        /// <summary>Verilen tamamlanma sayısında üstten oynatılabilecek (buzsuz) aynı renk grup.</summary>
        public int MovableRun(int completed)
        {
            if (items.Count == 0) return 0;
            int top = Top;
            int n = 0;
            for (int i = items.Count - 1; i >= 0 && items[i] == top && ice[i] <= completed; i--) n++;
            return n;
        }

        /// <summary>Kavanoz tamamen tek renkle dolu mu? Küçük kavanozlar asla tamamlanmaz.</summary>
        public bool IsComplete
        {
            get
            {
                if (Small || items.Count != Capacity) return false;
                for (int i = 1; i < items.Count; i++)
                    if (items[i] != items[0]) return false;
                return true;
            }
        }

        /// <summary>Kavanoz tek renk içeriyor mu (dolu olması gerekmez)?</summary>
        public bool IsSingleColor => !IsEmpty && TopRunLength() == items.Count;

        public bool HasIce
        {
            get
            {
                foreach (var v in ice) if (v > 0) return true;
                return false;
            }
        }

        internal void Push(int color, int count, int[] iceValues = null)
        {
            for (int i = 0; i < count; i++)
            {
                items.Add(color);
                ice.Add(iceValues != null && i < iceValues.Length ? iceValues[i] : 0);
            }
        }

        /// <summary>Üstten count meyveyi kaldırır; kalkanların buz eşiklerini (alttan üste) döner.</summary>
        internal int[] Pop(int count)
        {
            var removed = new int[count];
            for (int i = 0; i < count; i++) removed[i] = ice[items.Count - count + i];
            items.RemoveRange(items.Count - count, count);
            ice.RemoveRange(ice.Count - count, count);
            return removed;
        }

        /// <summary>Karıştırma için içeriği baştan yazar.</summary>
        internal void Replace(List<int> colors, List<int> iceValues)
        {
            items.Clear(); items.AddRange(colors);
            ice.Clear(); ice.AddRange(iceValues);
        }

        internal Jar Clone() => new Jar(Capacity, items, ice, LockUntil, Small);

        /// <summary>Durum anahtarı: renkler, buz eşikleri, kilit ve küçük kavanoz işareti.</summary>
        public override string ToString()
        {
            var sb = new System.Text.StringBuilder();
            if (Small) sb.Append('s');
            if (LockUntil > 0) sb.Append('L').Append(LockUntil).Append(':');
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(items[i]);
                if (ice[i] > 0) sb.Append('#').Append(ice[i]);
            }
            return sb.ToString();
        }
    }
}
