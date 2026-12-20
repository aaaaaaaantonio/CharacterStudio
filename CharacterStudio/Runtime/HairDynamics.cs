#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    // Только визуальное состояние одного персонажа. Ускорения камеры не участвуют.
    internal sealed class HairDynamics
    {
        private sealed class Spring
        {
            private readonly HairMotion _x = new(), _y = new(), _z = new();

            public void Reset() { _x.Reset(); _y.Reset(); _z.Reset(); }

            public Vector3 Step(Vector3 delta, float dt, float limit) => Vector3.ClampMagnitude(new Vector3(
                _x.Step(delta.x, dt, limit), _y.Step(delta.y, dt, limit), _z.Step(delta.z, dt, limit)), limit);
        }

        private readonly Spring _move = new(), _turn = new();
        private Vector3 _position, _lag, _rotationLag;
        private Quaternion _rotation;
        private int _lastFrame = -2;

        public void Advance(Transform head, float dt, bool enabled)
        {
            var position = head.position;
            var rotation = head.rotation;
            Vector3 travel = position - _position;
            var delta = rotation * Quaternion.Inverse(_rotation);
            if (!enabled || Time.frameCount != _lastFrame + 1 || travel.sqrMagnitude > .0144f ||
                Mathf.Abs(delta.w) < .976f || dt < 0 || dt > .2f)
            {
                _move.Reset();
                _turn.Reset();
                _lag = _rotationLag = Vector3.zero;
            }
            else if (dt > 0)
            {
                _lag = _move.Step(travel, dt, .023f);
                // Малые углы в мировой системе. q и -q задают один и тот же поворот.
                Vector3 radians = new Vector3(delta.x, delta.y, delta.z) * (delta.w < 0 ? -2 : 2);
                _rotationLag = _turn.Step(radians, dt, .205f);
            }
            _position = position;
            _rotation = rotation;
            _lastFrame = enabled ? Time.frameCount : -2;
        }

        private static readonly int Pivot = Shader.PropertyToID("_HairPivot");
        private static readonly int Travel = Shader.PropertyToID("_HairTravel");
        private static readonly int Turn = Shader.PropertyToID("_HairTurn");

        public void Apply(Material layer)
        {
            layer.SetVector(Pivot, _position);
            layer.SetVector(Travel, _lag);
            layer.SetVector(Turn, _rotationLag);
        }
    }
}
