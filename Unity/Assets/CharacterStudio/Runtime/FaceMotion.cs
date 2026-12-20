#nullable enable
using System;

namespace CharacterStudio
{
    // Углы в градусах, остальные каналы нормированы. Нулевой кадр оставляет исходную форму.
    public readonly struct FaceMotion
    {
        public readonly float Blink, Yaw, Pitch, Brow, Warmth, Turn, Tilt, Nod;

        public FaceMotion(float blink, float yaw, float pitch, float brow, float warmth,
            float turn = 0, float tilt = 0, float nod = 0)
        {
            static float Limit(float value, float min, float max) =>
                float.IsFinite(value) ? Math.Clamp(value, min, max) : 0;
            Blink = Limit(blink, 0, 1);
            Yaw = Limit(yaw, -20, 20);
            Pitch = Limit(pitch, -12, 12);
            Brow = Limit(brow, 0, 1);
            Warmth = Limit(warmth, 0, 1);
            Turn = Limit(turn, -10, 10);
            Tilt = Limit(tilt, -6, 6);
            Nod = Limit(nod, -8, 8);
        }

        public FaceMotion FixGaze() => new FaceMotion(Blink, 0, 0, Brow, Warmth);

        private static float Ease(float t)
        {
            t = Math.Clamp(t, 0, 1);
            return t * t * (3 - 2 * t);
        }

        private static float Pulse(float time, float start, float rise, float hold, float fall)
        {
            float t = time - start;
            return Ease(t / rise) * (1 - Ease((t - rise - hold) / fall));
        }

        // Разные периоды смещают моргания относительно перевода взгляда и мимики.
        public static FaceMotion Sample(double seconds)
        {
            if (!double.IsFinite(seconds) || seconds <= 0) return default;
            float t = (float)(seconds % 24);
            float Close(float start) => Pulse(t, start, .082f, .038f, .145f);
            float blink = Close(1.40f) + Close(5.31f) + Close(8.46f) + Close(8.84f)
                + Close(13.71f) + Close(16.65f) + Close(21.3f);

            float g = (float)(seconds % 17);
            float Glance(float start, float hold) => Pulse(g, start, .108f, hold, .127f);
            float a = Glance(.64f, .69f), b = Glance(2.59f, 1.06f), c = Glance(5.36f, .78f);
            float d = Glance(8.12f, .42f), e = Glance(9.98f, 1.27f), f = Glance(13.96f, 1.04f);
            float yaw = 12 * a - 10 * b + 5 * c - 4 * d + 14 * e - 12 * f + 1.6f * Glance(3.21f, .36f);
            float pitch = 2 * a + 3.5f * b - 5 * c - 3 * d + e - 4 * f;

            float m = (float)(seconds % 13);
            float brow = .84f * Pulse(m, .72f, .25f, .28f, .53f) + .42f * Pulse(m, 3.08f, .39f, .42f, .72f)
                + Pulse(m, 7.84f, .27f, .22f, .81f);
            float warmth = .92f * Pulse(m, 1.8f, .72f, 1.22f, 1.02f) + .52f * Pulse(m, 8.53f, .45f, .65f, 1.31f);
            // Голова движется с небольшой задержкой, глаза первыми находят новую точку.
            float Follow(float start, float hold) => Pulse(g, start, .46f, hold, .64f);
            float turn = 1.65f * Follow(.76f, .29f) - 2.15f * Follow(2.74f, .57f)
                + 2.54f * Follow(10.13f, .69f) - 1.78f * Follow(14.1f, .44f);
            float tilt = .92f * warmth - .48f * brow;
            float nod = -.94f * Follow(5.41f, .31f) - .65f * Follow(8.27f, .13f) + .36f * brow;
            return new FaceMotion(blink, yaw, pitch, brow, warmth, turn, tilt, nod);
        }
    }
}
