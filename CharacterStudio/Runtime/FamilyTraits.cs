#nullable enable
using System;

namespace CharacterStudio
{
    // Выбор источника согласован внутри группы. Косметика, возраст, одежда и поведение не наследуются.
    public static class FamilyTraits
    {
        private static int Group(FaceProfile.Trait t)
        {
            if (t.Group < 8) return t.Group;
            if (t.Group == StudioSettings.Frame || t.Group == StudioSettings.Build || t.Group == StudioSettings.Limbs)
                return t.Id == "posture" ? -1 : 9;
            return t.Id switch
            {
                "bridge" or "tipLift" => 4,
                "lipBow" or "leftCorner" or "rightCorner" => 5,
                "chinTaper" => 1,
                "outerLids" or "leftBrow" or "rightBrow" or "browAngle" or "irisFibre" or "irisRing" => 3,
                "highCheek" or "leftCheek" or "rightCheek" => 2,
                _ => -1
            };
        }

        public static void Generate(FaceProfile target, FaceProfile first, FaceProfile? second,
            float likeness, uint seed, int pinned)
        {
            if (!float.IsFinite(likeness)) throw new ArgumentOutOfRangeException(nameof(likeness));
            if (first.All.Count != target.All.Count || (second != null && second.All.Count != first.All.Count))
                throw new ArgumentException("Incompatible source");
            float Next()
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                return (seed >> 8) / 16777216f;
            }
            likeness = Math.Clamp(likeness, 0, 1);
            var weight = new float[10];
            for (int i = 0; i < weight.Length; i++)
                weight[i] = second == null ? 1 : Math.Clamp(likeness + (Next() - .5f) * .32f, 0, 1);
            foreach (var t in target.All)
                if (!first.Has(t.Id) || second != null && !second.Has(t.Id)) throw new ArgumentException("Unknown field");

            target.BeginEdit();
            foreach (var t in target.All)
            {
                int group = Group(t);
                if (group < 0) continue;
                float offset = (Next() - .5f) * (second == null ? .08f + .38f * (1 - likeness) : .085f);
                if ((pinned & (1 << group)) != 0) continue;
                float a = first.Read(t.Id), b = second?.Read(t.Id) ?? a;
                t.Draft.Value = b + (a - b) * weight[group] + offset * (t.Draft.Max - t.Draft.Min);
            }
            if ((pinned & 256) == 0)
            {
                foreach (var channel in new[] { ToneChannel.Skin, ToneChannel.Hair, ToneChannel.Eyes })
                    target.CopyTone(second == null || Next() < likeness ? first : second, channel);
            }
            target.EndEdit();
        }
    }
}
