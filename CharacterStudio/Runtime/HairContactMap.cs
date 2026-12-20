#nullable enable
using System;

namespace CharacterStudio
{
    // Координаты в метрах относительно середины плеч. RGB хранит +Z, -Z, верх (+Y).
    public sealed class HairContactMap
    {
        public const int Size = 128;
        public const float Span = .64f;
        public float[] Pixels { get; } = new float[Size*Size*4];

        public void Clear() => Array.Fill(Pixels, -1f);

        public void Triangle(float ax, float ay, float az, float bx, float by, float bz,
            float cx, float cy, float cz)
        {
            Project(ax, ay, az, bx, by, bz, cx, cy, cz, false);
            Project(ax, az, ay, bx, bz, by, cx, cz, cy, true);
        }

        // Свободная прядь огибает выступ, не повторяя каждую складку и изнанку капюшона.
        // Максимум с ограниченным уклоном сохраняет внешнюю границу. Вниз изгиб положе.
        public void Drape()
        {
            const float step = Span/Size;
            const int row = Size*4;
            int n = Pixels.Length;
            for (int i = 0; i < n; i += 4)
            {
                float height = Pixels[i+2];
                if (MathF.Abs(height) >= Span*.5f) continue;
                // Строго горизонтальные грани не имеют площади в проекции XY.
                int target = (int)MathF.Round(Cell(height)) * row + i%row;
                float z = (i / row - (Size-1)*.5f)*step;
                Pixels[target] = MathF.Max(Pixels[target], z);
                Pixels[target+1] = MathF.Max(Pixels[target+1], -z);
            }
            void Spread(int i, int from, float falloff)
            {
                Pixels[i] = MathF.Max(Pixels[i], Pixels[from] - falloff);
                Pixels[i+1] = MathF.Max(Pixels[i+1], Pixels[from+1] - falloff);
            }
            for (int i = row; i < n; i += 4) Spread(i,i-row,step*.86f);
            for (int i = n-row-4; i >= 0; i -= 4) Spread(i,i+row,step*.17f);
            for (int y = 0; y < n; y += row)
            {
                for (int i = y+4; i < y+row; i += 4) Spread(i,i-4,step*.82f);
                for (int i = y+row-8; i >= y; i -= 4) Spread(i,i+4,step*.82f);
            }
        }

        private static float Cell(float x) => x * (Size/Span) + (Size-1)*.5f;

        private void Project(float ax, float ay, float az, float bx, float by, float bz,
            float cx, float cy, float cz, bool top)
        {
            ax = Cell(ax); ay = Cell(ay);
            bx = Cell(bx); by = Cell(by);
            cx = Cell(cx); cy = Cell(cy);
            int x0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ax, MathF.Min(bx,cx))));
            int y0 = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ay, MathF.Min(by,cy))));
            int x1 = Math.Min(Size-1, (int)MathF.Floor(MathF.Max(ax, MathF.Max(bx,cx))));
            int y1 = Math.Min(Size-1, (int)MathF.Floor(MathF.Max(ay, MathF.Max(by,cy))));
            if (x1 < x0 || y1 < y0) return;
            float dx = bx-ax, dy = by-ay, ex = cx-ax, ey = cy-ay;
            float area = dx*ey-dy*ex;
            if (MathF.Abs(area) < 1e-6f) return;
            float ux = ey/area, uy = -ex/area, vx = -dy/area, vy = dx/area;
            for (int y = y0; y <= y1; y++)
            {
                float u = (x0-ax)*ux+(y-ay)*uy, v = (x0-ax)*vx+(y-ay)*vy;
                for (int x = x0; x <= x1; x++, u+=ux, v+=vx)
                {
                    if (u < -.00001f || v < -.00001f || u+v > 1.00001f) continue;
                    float z = az + (bz-az)*u + (cz-az)*v;
                    int i = (y*Size+x)*4;
                    if (top) Pixels[i+2] = MathF.Max(Pixels[i+2],z);
                    else
                    {
                        Pixels[i] = MathF.Max(Pixels[i],z);
                        Pixels[i+1] = MathF.Max(Pixels[i+1],-z);
                    }
                }
            }
        }
    }
}
