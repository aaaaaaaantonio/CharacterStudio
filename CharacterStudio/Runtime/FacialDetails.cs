#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    internal sealed class FacialDetails
    {
        private static readonly string[] Ids =
        {
            "bridge", "tipLift", "lipBow", "chinTaper", "outerLids", "highCheek",
            "leftBrow", "rightBrow", "leftCorner", "rightCorner", "leftCheek", "rightCheek",
            "browAngle", "age"
        };
        private readonly float[] _values = new float[Ids.Length];

        public bool Read(FaceProfile profile, bool original)
        {
            bool changed = false;
            for (int i = 0; i < Ids.Length; i++)
            {
                float value = i == 13 ? profile.Read(Ids[i], original) : original || !profile.Has(Ids[i]) ? 0 : 2 * profile.Read(Ids[i]) - 1;
                if (value == _values[i]) continue;
                _values[i] = value;
                changed = true;
            }
            return changed;
        }

        public void Apply(Dictionary<string, Transform> bones, Transform root)
        {
            // Отсчёт от новой нейтральной позы. Форма в миллиметрах, знаки сторон — от персонажа.
            void Move(string id, float up, float across = 0, float depth = 0)
            {
                if ((up != 0 || across != 0 || depth != 0) && bones.TryGetValue(id, out var bone))
                    bone.position += root.rotation * new Vector3(across, up, depth) * .001f;
            }
            Move("NoseMiddleAdjust", 2.3f * _values[0], 0, 1.2f * _values[0]);
            Move("NoseBaseAdjust", 2.1f * _values[1]);
            Move("LipsSuperiorAdjust", .65f * _values[2], 0, .35f * _values[2]);
            if (_values[3] != 0 && bones.TryGetValue("MandibleAdjust", out var chin))
                chin.localScale = Vector3.Scale(chin.localScale, new Vector3(1 + .055f * _values[3], 1, 1));

            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "Left" : "Right";
                int sign = i == 0 ? -1 : 1;
                Move(side + "LipsSuperiorMiddle", -.42f * _values[2]);
                float age = _values[13];
                float brow = _values[6 + i] * 2.3f - .74f * age;
                Move(side + "EyebrowLow", brow);
                Move(side + "EyebrowMiddle", brow + _values[12] * 1.7f);
                Move(side + "EyebrowUp", brow - _values[12] * 1.25f);
                Move(side + "Lips", _values[8 + i] * 1.65f - age * .73f);
                Move(side + "Cheek", _values[10 + i] * 1.7f - 2.3f * age, sign * _values[5] * 1.65f,
                    _values[5] * 1.5f - 1.25f * age);
                if (_values[4] != 0)
                {
                    var eye = bones[side + "EyeGlobe"].position;
                    var angle = Quaternion.AngleAxis(sign * _values[4] * 2.8f, root.forward);
                    void Tilt(Transform lid)
                    {
                        lid.position = eye + angle * (lid.position - eye);
                        lid.rotation = angle * lid.rotation;
                    }
                    Tilt(bones[side + "UpperLid"]);
                    Tilt(bones[side + "LowerLid"]);
                }
            }
        }
    }
}
