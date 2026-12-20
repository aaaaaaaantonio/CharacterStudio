#nullable enable
using System;

namespace CharacterStudio
{
    public static class SurfaceDetail
    {
        public const int Size = 128;

        // Кривизна вдоль ребра по касательным в его концах. Острые складки оставляем как есть.
        public static float Lift(float start, float end, float normalDot, float limit)
        {
            float smooth = Math.Clamp((normalDot - .45f) * 3, 0, 1);
            return Math.Clamp((end - start) * .125f * smooth, -limit, limit);
        }

        // Линейная карта для материала кожи. R — тон, G и A — наклоны, B — гладкость.
        public static byte[] Pores()
        {
            var height = new float[Size * Size];
            uint state = 0x52ba71;
            float Unit()
            {
                state = unchecked(state * 1664525u + 1013904223u);
                return (state >> 8) * (1f / 16777216);
            }
            static int At(int x, int y) => (y & (Size - 1)) * Size + (x & (Size - 1));
            const int cells = 28;
            for (int i = 0; i < cells * cells; i++)
            {
                float cx = (i % cells + Unit()) * Size / cells;
                float cy = (i / cells + Unit()) * Size / cells;
                float radius = .72f + Unit() * .81f;
                float strength = .42f + .56f * Unit();
                for (int y = (int)cy - 3; y <= (int)cy + 3; y++)
                    for (int x = (int)cx - 3; x <= (int)cx + 3; x++)
                    {
                        float dx = x - cx, dy = (y - cy) * .83f;
                        float t = (dx * dx + dy * dy) / (radius * radius);
                        float rim = Math.Max(0, 1 - .25f * t);
                        height[At(x,y)] += strength * (t - .85f) * rim * rim * rim;
                    }
            }
            var packed = new byte[Size * Size * 4];
            static byte Pack(float v) => (byte)Math.Clamp(128 + v, 58, 188);
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int i = At(x, y);
                    float value = height[i] + (Unit() - .5f) * .16f;
                    packed[4*i] = Pack(34 * value - 53);
                    packed[4*i+1] = Pack(73 * (height[At(x,y-1)] - height[At(x,y+1)]));
                    packed[4*i+2] = Pack(61 * value);
                    packed[4*i+3] = Pack(73 * (height[At(x-1,y)] - height[At(x+1,y)]));
                }
            return packed;
        }
    }
}
