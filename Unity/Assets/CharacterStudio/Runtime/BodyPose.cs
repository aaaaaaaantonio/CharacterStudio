#nullable enable
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CharacterStudio
{
    public enum StudioPose { Standing, Walk, Squat, Seat, Reach }

    // Кости поворачиваются относительно текущей формы, стопы служат опорой для переноса веса.
    internal sealed class BodyPose
    {
        private readonly StudioAvatar _actor;
        private readonly Dictionary<string, Transform> _bones;
        private readonly Transform[] _joints;
        private readonly Quaternion[] _rest;
        private bool _posed;
        private float _sole = float.NaN, _seatedLean = float.NaN;
        private readonly Quaternion[] _lap = new Quaternion[4];
        public float SeatDepth { get; private set; }

        public BodyPose(StudioAvatar actor, Dictionary<string, Transform> bones)
        {
            _actor = actor;
            _bones = bones;
            _joints = new[] { "Left", "Right" }.SelectMany(side => new[]
                { "UpLeg", "Leg", "Foot", "Arm", "ForeArm", "Hand" }.Select(name => bones[side + name]))
                .Append(bones["Spine"]).ToArray();
            _rest = new Quaternion[_joints.Length];
        }

        // Высота щиколотки в T-позе не учитывает толщину подошвы и наклон стопы.
        // Перемеряем только первый полноразмерный кадр после смены формы или модели.
        public void MeasureFloor() => _sole = _seatedLean = float.NaN;

        private float FootOffset(float ankle)
        {
            var mesh = new Mesh();
            try
            {
                var skin = _actor.Skin;
                skin.BakeMesh(mesh);
                float bottom = float.PositiveInfinity;
                foreach (var vertex in mesh.vertices)
                    bottom = Mathf.Min(bottom, skin.transform.TransformPoint(vertex).y);
                return float.IsFinite(bottom) ? ankle - bottom : ankle - _actor.Root.position.y;
            }
            finally { Object.Destroy(mesh); }
        }

        public void Capture()
        {
            for (int i = 0; i < _rest.Length; i++) _rest[i] = _joints[i].localRotation;
            _posed = false;
        }

        public void Restore()
        {
            if (!_posed) return;
            for (int i = 0; i < _rest.Length; i++) _joints[i].localRotation = _rest[i];
            _posed = false;
        }

        public void Apply(FaceProfile face, bool original, StudioPose pose, float time, float? reviewCycle = null)
        {
            var root = _actor.Root;
            bool sit = pose == StudioPose.Seat, squat = pose == StudioPose.Squat;
            bool step = pose == StudioPose.Walk, reach = pose == StudioPose.Reach;
            float walk = face.Read("walk", original);
            float cycle = reviewCycle ?? time * (4.7f + 2.5f * walk);
            float lean = 10 * (face.Read("posture", original) - .5f) + (squat ? 26 : sit ? 5 : step ? walk * 5 : 0);
            float swing = Mathf.Sin(cycle) * (12 + 15 * walk);
            float stride = step ? swing : 0;
            float low = float.MaxValue;
            void Aim(string from, string to, Vector3 direction)
            {
                Transform start = _bones[from];
                start.rotation = Quaternion.FromToRotation(_bones[to].position - start.position, root.rotation * direction)
                    * start.rotation;
            }
            _posed = true;
            var spine = _bones["Spine"];
            spine.rotation = Quaternion.AngleAxis(lean, root.right) * spine.rotation;
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "Left" : "Right";
                int sign = i == 0 ? -1 : 1;
                float knee = step ? (1 - Mathf.Cos(cycle) * sign) * (6 + walk * 8) : 0;
                var thigh = sit ? new Vector3(.06f * sign, -.045f, 1) :
                    squat ? new Vector3(.16f * sign, -.47f, 1) :
                    Quaternion.AngleAxis(-stride * sign, Vector3.right) * new Vector3(.067f * sign, -1, .02f);
                var calf = sit ? new Vector3(.03f * sign, -1, .1f) :
                    squat ? new Vector3(.05f * sign, -1, -.65f) :
                    Quaternion.AngleAxis(knee - stride * sign, Vector3.right) * new Vector3(.015f * sign, -1, -.035f);
                Aim(side + "UpLeg", side + "Leg", thigh);
                Aim(side + "Leg", side + "Foot", calf);
                Aim(side + "Foot", side + "ToeBase", new Vector3(.09f * sign, -.42f, 1));
                low = Mathf.Min(low, _bones[side + "Foot"].position.y);
                var upper = reach ? new Vector3(.48f * sign, .9f, .22f) :
                    sit || squat ? new Vector3(.16f * sign, -1, squat ? 2 : .5f) :
                    Quaternion.AngleAxis(stride * sign * .85f, Vector3.right) * new Vector3(.24f * sign, -1, -.052f);
                var forearm = reach ? new Vector3(.11f * sign, 1, .2f) :
                    sit || squat ? new Vector3(-.27f * sign, squat ? .16f : -.61f, 1) :
                    Quaternion.AngleAxis(stride * sign * .85f, Vector3.right) * new Vector3(.045f * sign, -1, .27f);
                Aim(side + "Arm", side + "ForeArm", upper);
                Aim(side + "ForeArm", side + "Hand", forearm);
                Aim(side + "Hand", side + "HandFinger03_01", sit ? new Vector3(-.19f * sign, -.24f, 1) : forearm);
            }
            if (sit)
            {
                bool update = _seatedLean != lean;
                if (update)
                {
                    _seatedLean = lean;
                    SeatDepth = _actor.FitSeatedPose();
                }
                for (int i=0; i<_lap.Length; i++)
                {
                    var joint = _joints[i/2*6 + 4 + i%2];
                    if (update) _lap[i] = joint.localRotation;
                    else joint.localRotation = _lap[i];
                }
            }
            if (!float.IsFinite(_sole)) _sole = FootOffset(low);
            root.position += Vector3.up * (root.position.y + _sole - low);
        }
    }
}
