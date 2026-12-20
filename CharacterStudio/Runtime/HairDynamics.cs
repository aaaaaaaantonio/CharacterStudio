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
        private Vector3 _position, _lag, _rotationLag, _wind;
        private float _phase;
        private Quaternion _rotation;
        private int _lastFrame = -2;

        public void Advance(Transform head, float dt, bool enabled, Vector3 wind)
        {
            Integrate(head, dt, enabled && Time.frameCount == _lastFrame+1, wind);
            _lastFrame = enabled ? Time.frameCount : -2;
        }

        public void Integrate(Transform head, float dt, bool continuous, Vector3 wind)
        {
            var position = head.position;
            var rotation = head.rotation;
            Vector3 travel = position - _position;
            var delta = rotation * Quaternion.Inverse(_rotation);
            if (!continuous || travel.sqrMagnitude > .0144f ||
                Mathf.Abs(delta.w) < .976f || dt < 0 || dt > .2f)
            {
                _move.Reset();
                _turn.Reset();
                _lag = _rotationLag = _wind = Vector3.zero;
                _phase = 0;
            }
            else if (dt > 0)
            {
                _wind = Vector3.Lerp(_wind, wind, 1 - Mathf.Exp(-5.4f * dt));
                if (_wind.sqrMagnitude < 1e-8f && wind == Vector3.zero) _wind = Vector3.zero;
                _phase = Mathf.Repeat(_phase + dt * (1.7f + 2.4f*_wind.magnitude), Mathf.PI*2);
                _lag = _move.Step(travel, dt, .023f);
                // Малые углы в мировой системе. q и -q задают один и тот же поворот.
                Vector3 radians = new Vector3(delta.x, delta.y, delta.z) * (delta.w < 0 ? -2 : 2);
                _rotationLag = _turn.Step(radians, dt, .205f);
            }
            _position = position;
            _rotation = rotation;
        }

        private static readonly int Pivot = Shader.PropertyToID("_HairPivot");
        private static readonly int Travel = Shader.PropertyToID("_HairTravel");
        private static readonly int Turn = Shader.PropertyToID("_HairTurn");

        private static readonly int Air = Shader.PropertyToID("_HairWind");
        private static readonly int Lengths = Shader.PropertyToID("_HairLengths");
        private static readonly int Basis = Shader.PropertyToID("_HairBasis");

        public void Apply(Material layer, Vector4 lengths)
        {
            layer.SetVector(Pivot, _position);
            layer.SetVector(Travel, _lag);
            layer.SetVector(Turn, _rotationLag);
            layer.SetVector(Air, new Vector4(_wind.x, _wind.y, _wind.z, _phase));
            layer.SetVector(Lengths, lengths);
            layer.SetMatrix(Basis, Matrix4x4.Rotate(_rotation));
        }
    }
}
