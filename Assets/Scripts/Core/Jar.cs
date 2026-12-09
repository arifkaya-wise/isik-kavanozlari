using System.Collections.Generic;

namespace IsikKavanozlari.Core
{
    /// <summary>
    /// Bir kavanoz: alttan üste doğru ateş böceği renklerini tutan bir yığın.
    /// Renkler 0'dan başlayan tamsayılardır.
    /// </summary>
    public sealed class Jar
    {
        public readonly int Capacity;
        private readonly List<int> items;

        public Jar(int capacity, IEnumerable<int> contents = null)
        {
            Capacity = capacity;
            items = contents == null ? new List<int>() : new List<int>(contents);
            if (items.Count > capacity)
                throw new System.ArgumentException("Kavanoz kapasitesi aşıldı");
        }

        public IReadOnlyList<int> Items => items;
        public int Count => items.Count;
        public bool IsEmpty => items.Count == 0;
        public bool IsFull => items.Count == Capacity;
        public int FreeSpace => Capacity - items.Count;

        /// <summary>En üstteki renk. Boşsa -1.</summary>
        public int Top => items.Count == 0 ? -1 : items[items.Count - 1];

        /// <summary>En üstte art arda duran aynı renkli böcek sayısı.</summary>
        public int TopRunLength()
        {
            if (items.Count == 0) return 0;
            int top = Top;
            int n = 0;
            for (int i = items.Count - 1; i >= 0 && items[i] == top; i--) n++;
            return n;
        }

        /// <summary>Kavanoz tamamen tek renkle dolu mu?</summary>
        public bool IsComplete
        {
            get
            {
                if (items.Count != Capacity) return false;
                for (int i = 1; i < items.Count; i++)
                    if (items[i] != items[0]) return false;
                return true;
            }
        }

        /// <summary>Kavanoz tek renk içeriyor mu (dolu olması gerekmez)?</summary>
        public bool IsSingleColor => !IsEmpty && TopRunLength() == items.Count;

        internal void Push(int color, int count)
        {
            for (int i = 0; i < count; i++) items.Add(color);
        }

        internal void Pop(int count)
        {
            items.RemoveRange(items.Count - count, count);
        }

        internal Jar Clone() => new Jar(Capacity, items);

        public override string ToString() => string.Join(",", items);
    }
}
