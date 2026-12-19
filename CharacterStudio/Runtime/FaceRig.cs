#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    // Координаты Human 3.0. Базовые трансформации заново снимаются после изменения формы.
    public sealed class FaceRig
    {
        private sealed class Joint
        {
            private readonly Transform _bone;
            private Vector3 _position, _right, _up, _forward;
            private Quaternion _rotation;

            public Joint(Transform bone) => _bone = bone;

            public void Capture(Transform root)
            {
                _position = _bone.localPosition;
                _rotation = _bone.localRotation;
                var parent = _bone.parent;
                _right = parent.InverseTransformVector(root.right);
                _up = parent.InverseTransformVector(root.up);
                _forward = parent.InverseTransformVector(root.forward);
            }

            public void Turn(float up, float right = 0, float tilt = 0)
            {
                _bone.localRotation = Quaternion.AngleAxis(tilt, _forward) *
                    Quaternion.AngleAxis(right, _up) *
                    Quaternion.AngleAxis(-up, _right) * _rotation;
            }

            public void Move(float up, float across = 0, float depth = 0)
            {
                _bone.localPosition = _position + _up * up + _right * across + _forward * depth;
            }
        }

        private sealed class Side
        {
            private readonly Joint _eye, _upper, _lower, _inner, _arch, _outer, _lip, _cheek;
            private readonly float _sign;

            public Side(string side, float sign, IReadOnlyDictionary<string, Transform> bones, List<Joint> joints)
            {
                Joint Bind(string part)
                {
                    var joint = new Joint(bones[side + part]);
                    joints.Add(joint);
                    return joint;
                }

                _sign = sign;
                _eye = Bind("EyeGlobe");
                _upper = Bind("UpperLid");
                _lower = Bind("LowerLid");
                _inner = Bind("EyebrowLow");
                _arch = Bind("EyebrowMiddle");
                _outer = Bind("EyebrowUp");
                _lip = Bind("Lips");
                _cheek = Bind("Cheek");
            }

            public void Apply(FaceMotion frame, float smile)
            {
                float delight = smile + (1 - smile) * .32f * frame.Warmth;
                float blink = frame.Blink;
                _eye.Turn(frame.Pitch, frame.Yaw);
                _upper.Turn(Mathf.Lerp(.54f * frame.Pitch + frame.Brow, -25.6f, blink));
                _upper.Move(-.00068f * blink, 0, .00038f * blink);
                _lower.Turn(Mathf.Lerp(.21f * frame.Pitch + 3f * delight, 11.4f, blink));

                float lift = (.0026f - _sign * .00065f) * frame.Brow;
                _inner.Move(.64f * lift);
                _arch.Move(lift + .0007f * delight);
                _outer.Move(.59f * lift);
                _lip.Move(.0064f * delight, _sign * .0028f * delight, -.0017f * delight);
                _cheek.Move(.0035f * delight, _sign * .0006f * delight);
            }
        }

        private readonly Transform _root;
        private readonly List<Joint> _joints = new(17);
        private readonly Joint _head;
        private readonly Side _left, _right;

        public FaceRig(Transform root, IReadOnlyDictionary<string, Transform> bones)
        {
            _root = root;
            _head = new Joint(bones["Head"]);
            _joints.Add(_head);
            _left = new Side("Left", -1, bones, _joints);
            _right = new Side("Right", 1, bones, _joints);
            Capture();
        }

        public void Capture()
        {
            foreach (var joint in _joints) joint.Capture(_root);
        }

        // Каждый кадр считается от базы. Повороты и сдвиги не накапливаются.
        public void Apply(FaceMotion frame, float smile)
        {
            float weight = float.IsFinite(smile) ? Mathf.SmoothStep(0, 1, smile) : 0;
            _head.Turn(frame.Nod, frame.Turn, frame.Tilt);
            _left.Apply(frame, weight);
            _right.Apply(frame, weight);
        }

        public void Restore() => Apply(default, 0);
    }
}
