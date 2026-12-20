#nullable enable
using System;
using System.Collections.Generic;

namespace CharacterStudio
{
    // Атлас может повторять один фрагмент на сотнях прядей. Их различает связность сетки.
    public readonly struct StrandLayout
    {
        public readonly int Island;
        public readonly float Across, Along, Width, Seed;

        private StrandLayout(float across, float along, float width, int id)
        {
            Island = id;
            Across = across;
            Along = along;
            Width = width;
            uint h = unchecked(((uint)id + 1) * 2654435761u);
            Seed = (h >> 8) * (1f / 16777216);
        }

        // Первые 12% карты образуют неподвижный корень. Фаза общая для обеих кромок.
        public static float Curl(float along, float strength, float cycles, float seed)
        {
            if (along <= .12f || strength <= 0 || cycles <= 0 || !float.IsFinite(along + strength + cycles + seed)) return 0;
            float t = (Math.Min(1,along) - .12f) / .88f;
            float rise = Math.Min(1, t * 2.5f);
            return Math.Min(1, strength) * rise * rise * (3 - 2*rise) * MathF.Sin(2*MathF.PI*(t*cycles + seed));
        }

        // Индекс — номер связной части, одинаковый для всех вершин пряди.
        public static float[] CycleLimits(StrandLayout[] layout)
        {
            var rows = new Dictionary<int, List<float>>();
            foreach (var point in layout)
            {
                if (point.Width <= 0) continue;
                if (!rows.TryGetValue(point.Island, out var strand))
                    rows.Add(point.Island, strand = new List<float>());
                strand.Add(point.Along);
            }
            var limits = new float[layout.Length];
            foreach (var pair in rows)
            {
                pair.Value.Sort();
                int count = 0;
                float prior = -1;
                foreach (float t in pair.Value)
                    if (t - prior >= .035f) { prior = t; count++; }
                if (count >= 10) limits[pair.Key] = Math.Min(2.5f,(count-1)*.125f);
            }
            return limits;
        }

        public static StrandLayout[] Build(float[] uv, int[] triangles)
        {
            int count = uv.Length / 2;
            if (uv.Length % 2 != 0 || triangles.Length % 3 != 0) throw new ArgumentException("Incomplete mesh");
            var parent = new int[count];
            Array.Fill(parent, -1);

            int Root(int v)
            {
                if ((uint)v >= count) throw new ArgumentOutOfRangeException(nameof(triangles));
                if (parent[v] < 0) parent[v] = v;
                while (v != parent[v])
                {
                    parent[v] = parent[parent[v]];
                    v = parent[v];
                }
                return v;
            }

            // Стабильный номер острова нужен для одинакового рисунка на обоих проходах.
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = Root(triangles[i]), b = Root(triangles[i+1]), c = Root(triangles[i+2]);
                parent[a] = parent[b] = parent[c] = Math.Min(a, Math.Min(b,c));
            }
            var boxes = new (float left, float bottom, float right, float top)[count];
            for (int i = 0; i < count; i++)
            {
                if (parent[i] < 0) continue;
                int id = Root(i);
                float u = uv[2*i], v = uv[2*i+1];
                ref var box = ref boxes[id];
                if (id == i) box = (u, v, u, v);
                else box = (Math.Min(box.left,u), Math.Min(box.bottom,v),
                    Math.Max(box.right,u), Math.Max(box.top,v));
            }
            var result = new StrandLayout[count];
            for (int i = 0; i < count; i++)
            {
                if (parent[i] < 0) continue;
                int id = Root(i);
                var b = boxes[id];
                float width = b.right - b.left, height = b.top - b.bottom;
                if (width < .00001f || height < .00001f) continue;
                result[i] = new StrandLayout((uv[2*i]-b.left)/width, (b.top-uv[2*i+1])/height, width, id);
            }
            return result;
        }
    }
}
