#nullable enable
using System;

namespace CharacterStudio
{
    // Одна ось пружины. Движение опоры равномерное в пределах шага.
    // Скорость хранится в инерциальной системе, смещение — относительно опоры.
    public sealed class HairMotion
    {
        private float _position, _speed;

        public void Reset() => _position = _speed = 0;

        public float Step(float travel, float seconds, float limit)
        {
            if (!float.IsFinite(travel) || !float.IsFinite(seconds) || seconds < 0 || seconds > .2f ||
                !float.IsFinite(limit) || limit <= 0)
            {
                Reset();
                return 0;
            }
            if (seconds <= .000001f) return _position;
            // Точное решение затухающего осциллятора позволяет не дробить длинные кадры.
            const float damping = 8, frequency = 12;
            float baseSpeed = travel / seconds;
            float relative = _speed - baseSpeed;
            float c = MathF.Cos(frequency * seconds), s = MathF.Sin(frequency * seconds);
            float envelope = MathF.Exp(-damping * seconds);
            float slope = (relative + damping * _position) / frequency;
            float offset = envelope * (_position * c + slope * s);
            float speed = baseSpeed + frequency * envelope * (slope * c - _position * s) - damping * offset;
            _position = Math.Clamp(offset, -limit, limit);
            _speed = Math.Clamp(speed, -limit * frequency, limit * frequency);
            return _position;
        }

        public static float Flex(float along, float length)
        {
            float t = Math.Clamp((along - .12f) / .88f, 0, 1);
            float l = Math.Clamp(length / .205f, 0, 1);
            return t * t * (1.5f - .5f * t) * l * l * (2 - l);
        }
    }
}
