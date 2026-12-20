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
            public Vector3 Position => _bone.position;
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
            private readonly Joint _lowerLip, _upperLip;
            private readonly float _sign;
            public Vector3 Eye => _eye.Position;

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
                _lowerLip = Bind("LipsInferior");
                _upperLip = Bind("LipsSuperiorMiddle");
            }

            public void Apply(FaceMotion frame, float smile, ExpressionPose mood, MouthPose mouth, float lid)
            {
                float corners = Mathf.Clamp(mood.Corners + smile + (1 - smile) * .32f * frame.Warmth, -1, 1);
                float delight = Mathf.Max(0, corners);
                float blink = frame.Blink;
                _eye.Turn(frame.Pitch, frame.Yaw);
                // Отдельная форма открытого глаза затухает к моменту смыкания век.
                float aperture = lid * (1 - blink);
                float liftEyes = mood.LidAt(blink);
                _upper.Turn(Mathf.Lerp(.54f * frame.Pitch + frame.Brow, -25.6f, blink)
                    + liftEyes * (mood.Eyes > 0 ? 6.4f : 2f) + 11.6f * aperture);
                _upper.Move(-.00068f * blink, 0, .00038f * blink);
                _lower.Turn(Mathf.Lerp(.21f * frame.Pitch + 3f * delight, 11.4f, blink) - 2.45f * liftEyes - 3.2f * aperture);

                float lift = (.0026f - _sign * .00065f) * frame.Brow;
                _inner.Move(.64f * lift + .0072f * mood.Inner, -_sign * .0043f * mood.Furrow);
                _arch.Move(lift + .0007f * delight + .0026f * (mood.Inner + mood.Outer),
                    -_sign * .0014f * mood.Furrow);
                _outer.Move(.59f * lift + .0054f * mood.Outer);

                float round = Mathf.Max(0, -mouth.Width);
                float width = .0028f * delight + .0048f * mouth.Width;
                _lip.Move(.0064f * corners * (1 - .5f * round) - .0025f * mouth.Open,
                    _sign * width, -.0017f * delight + .0034f * round);
                _upperLip.Move(.0017f * mouth.Open, _sign * .0017f * mouth.Width, .002f * round);
                _lowerLip.Move(-.0014f * mouth.Open, _sign * .0016f * mouth.Width, .002f * round);
                _cheek.Move(.0035f * delight, _sign * .0006f * delight);
            }
        }

        private readonly Transform _root;
        private readonly List<Joint> _joints = new(24);
        private readonly Joint _head, _jaw, _upperLip, _lowerLip;
        private Vector3 _eyeCenter;
        private readonly Transform _headBone;
        private Vector3 _lidUp;
        private float _leftLid, _rightLid;

        private float _restBrow = .5f, _restEyes = .5f, _restCorners = .5f;
        public ExpressionPose DisplayedExpression { get; private set; }

        internal void Configure(FaceProfile profile, bool original)
        {
            float Read(string id) => profile.Has(id) ? profile.Read(id, original) : .5f;
            _restBrow = Read("restBrow");
            _restEyes = Read("restEyes");
            _restCorners = Read("restCorners");
            _leftLid = Read("leftLid") - .5f;
            _rightLid = Read("rightLid") - .5f;
        }
        internal event System.Action<Vector3, float, Vector3, Vector3>? LidPose;
        public Vector3 CurrentEyes => (_left.Eye + _right.Eye) * .5f;
        public Vector3 EyeCenter => _root.TransformPoint(_eyeCenter);
        private readonly Side _left, _right;

        public FaceRig(Transform root, IReadOnlyDictionary<string, Transform> bones)
        {
            _root = root;
            _headBone = bones["Head"];
            _head = new Joint(_headBone);
            _joints.Add(_head);
            _joints.Add(_jaw = new Joint(bones["Mandible"]));
            _joints.Add(_upperLip = new Joint(bones["LipsSuperior"]));
            _joints.Add(_lowerLip = new Joint(bones["LipsInferior"]));
            _left = new Side("Left", -1, bones, _joints);
            _right = new Side("Right", 1, bones, _joints);
            Capture();
        }

        public void Capture()
        {
            foreach (var joint in _joints) joint.Capture(_root);
            _lidUp = _headBone.InverseTransformDirection(_root.up);
            _eyeCenter = _root.InverseTransformPoint((_left.Eye + _right.Eye) * .5f);
        }

        // Каждый кадр считается от базы. Повороты и сдвиги не накапливаются.
        public void Apply(FaceMotion frame, float smile) => Apply(frame, smile, default, default);

        public void Apply(FaceMotion frame, float smile, ExpressionPose mood, MouthPose mouth) =>
            Pose(frame, smile, RestExpression.Compose(mood, _restBrow, _restEyes, _restCorners), mouth, _leftLid, _rightLid);

        internal void WithoutRest(FaceMotion frame, float smile, ExpressionPose mood, MouthPose mouth) =>
            Pose(frame, smile, mood, mouth, _leftLid, _rightLid);

        internal void SampleHead(FaceMotion frame) => _head.Turn(frame.Nod, frame.Turn, frame.Tilt);

        private void Pose(FaceMotion frame, float smile, ExpressionPose mood, MouthPose mouth, float leftLid, float rightLid)
        {
            DisplayedExpression = mood;
            float weight = float.IsFinite(smile) ? Mathf.SmoothStep(0, 1, smile) : 0;
            SampleHead(frame);
            // Смыкание губ на согласных важнее приоткрытого рта при удивлении.
            float opening = mouth.JawOpening(mood);
            float round = Mathf.Max(0, -mouth.Width);
            _jaw.Turn(-7.3f * opening);
            _upperLip.Move(.0016f * opening, 0, .0026f * round);
            _lowerLip.Move(-.0012f * opening, 0, .0025f * round);
            _left.Apply(frame, weight, mood, mouth, leftLid);
            _right.Apply(frame, weight, mood, mouth, rightLid);
            LidPose?.Invoke(_headBone.TransformDirection(_lidUp), Mathf.Clamp01(frame.Blink), _left.Eye, _right.Eye);
        }

        // Техническая база для захвата костей исключает и позу, и поправки раскрытия век.
        public void Restore() => Pose(default, 0, default, default, 0, 0);
    }
}
