#nullable enable
using System;

namespace CharacterStudio
{
    public enum Emotion { Neutral, Joy, Sadness, Anger, Surprise, Fear }

    public readonly struct ExpressionPose
    {
        public readonly float Inner, Outer, Furrow, Eyes, Corners, Jaw;

        internal ExpressionPose(float inner, float outer, float furrow, float eyes, float corners, float jaw)
        {
            Inner = inner;
            Outer = outer;
            Furrow = furrow;
            Eyes = eyes;
            Corners = corners;
            Jaw = jaw;
        }

        // В момент смыкания угол века не зависит от выражения.
        public float LidAt(float blink) => Eyes * (1 - (float.IsFinite(blink) ? Math.Clamp(blink, 0, 1) : 0));

        internal static ExpressionPose For(Emotion emotion) => emotion switch
        {
            Emotion.Joy => new(.13f, .34f, 0, -.38f, 1, 0),
            Emotion.Sadness => new(.93f, -.55f, .35f, -.25f, -.84f, 0),
            Emotion.Anger => new(-1, .2f, 1, -.62f, -.48f, 0),
            Emotion.Surprise => new(.94f, 1, 0, 1, 0, .66f),
            Emotion.Fear => new(1, .36f, .72f, .77f, -.56f, .33f),
            _ => default
        };
    }

    public static class RestExpression
    {
        public static ExpressionPose Compose(ExpressionPose transient, float brow, float eyes, float corners)
        {
            static float Offset(float x) => float.IsFinite(x) ? Math.Clamp(x, 0, 1) - .5f : 0;
            // Чем сильнее временная реакция, тем меньше свободный ход поверх неё.
            static float Blend(float reaction, float offset) => reaction + (1 - MathF.Abs(reaction)) * offset;
            float b = Offset(brow);
            return new ExpressionPose(Blend(transient.Inner, b*.86f), Blend(transient.Outer, b*.74f),
                Blend(transient.Furrow, MathF.Max(0, -b)*.62f), Blend(transient.Eyes, Offset(eyes)*.85f),
                Blend(transient.Corners, Offset(corners)*1.12f), transient.Jaw);
        }
    }

    // Состояние реакции принадлежит одному лицу. Положение цели задано в осях корпуса.
    public sealed class Dialogue
    {
        private ExpressionPose _pose;
        private bool _tracking;
        private float _horizontal, _vertical, _turn, _nod;

        public void Reset()
        {
            _pose = default;
            _tracking = false;
            _horizontal = _vertical = _turn = _nod = 0;
        }

        private static float Approach(float value, float target, float rate, float dt)
        {
            if (!(dt > 0) || !float.IsFinite(dt)) return value;
            float delta = (value - target) * MathF.Exp(-rate * dt);
            return MathF.Abs(delta) < .0001f ? target : target + delta;
        }

        public ExpressionPose Express(Emotion emotion, float intensity, float dt)
        {
            var next = ExpressionPose.For(emotion);
            float strength = float.IsFinite(intensity) ? Math.Clamp(intensity, 0, 1) : 0;
            float Mix(float current, float target) => Approach(current, target * strength, 10, dt);
            return _pose = new ExpressionPose(Mix(_pose.Inner, next.Inner), Mix(_pose.Outer, next.Outer),
                Mix(_pose.Furrow, next.Furrow), Mix(_pose.Eyes, next.Eyes),
                Mix(_pose.Corners, next.Corners), Mix(_pose.Jaw, next.Jaw));
        }

        public FaceMotion Look(FaceMotion idle, float x, float y, float z, float dt)
        {
            bool visible = z > .05f && float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z);
            if (!visible && !_tracking) return idle;
            if (!_tracking)
            {
                _horizontal = idle.Yaw + idle.Turn;
                _vertical = idle.Pitch + idle.Nod;
                _turn = idle.Turn;
                _nod = idle.Nod;
                _tracking = true;
            }

            const float degrees = 180f / MathF.PI;
            float yaw = visible ? Math.Clamp(MathF.Atan2(x, z) * degrees, -29, 29) : idle.Yaw + idle.Turn;
            float pitch = visible ? Math.Clamp(MathF.Atan2(y, MathF.Sqrt(x * x + z * z)) * degrees, -18, 18)
                : idle.Pitch + idle.Nod;
            // После фиксации взгляда поворот головы компенсируется обратным вращением глаз.
            _horizontal = Approach(_horizontal, yaw, visible ? 27 : 12, dt);
            _vertical = Approach(_vertical, pitch, visible ? 27 : 12, dt);
            _turn = Approach(_turn, visible ? .34f * yaw : idle.Turn, 8, dt);
            _nod = Approach(_nod, visible ? .36f * pitch : idle.Nod, 8, dt);
            if (!visible && MathF.Abs(_horizontal - yaw) + MathF.Abs(_vertical - pitch) +
                MathF.Abs(_turn - idle.Turn) + MathF.Abs(_nod - idle.Nod) < .02f)
            {
                _tracking = false;
                return idle;
            }
            return new FaceMotion(idle.Blink, _horizontal - _turn, _vertical - _nod,
                idle.Brow, idle.Warmth, _turn, idle.Tilt, _nod);
        }
    }
}
