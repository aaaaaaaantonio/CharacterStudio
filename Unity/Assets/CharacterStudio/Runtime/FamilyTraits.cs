#nullable enable
using System;

namespace CharacterStudio
{
    // Выбор источника согласован внутри группы. Косметика, возраст, одежда и поведение не наследуются.
    public static class FamilyTraits
    {
        private static int Group(FaceProfile.Trait t)
        {
            if (t.Group == StudioSettings.Frame || t.Group == StudioSettings.Build || t.Group == StudioSettings.Limbs)
                return t.Id == "posture" ? -1 : 9;
            return t.AnatomyGroup;
        }

        public static void Generate(FaceProfile target, FaceProfile first, FaceProfile? second,
            float likeness, uint seed, int pinned) =>
            // В исходном API бит 9 обозначает фигуру, в редакторе этот номер занят кожей.
            Mix(target,first,second,likeness,seed,zone => zone == 14 ?
                (pinned & (1 << 9)) != 0 : zone <= 8 && (pinned & (1 << zone)) != 0);

        public static void GeneratePinned(FaceProfile target, FaceProfile first, FaceProfile? second,
            float likeness, uint seed, FaceVariation pins) =>
            Mix(target,first,second,likeness,seed,pins.Locked);

        private static void Mix(FaceProfile target, FaceProfile first, FaceProfile? second,
            float likeness, uint seed, Func<int,bool> locked)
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
                if (locked(group == 9 ? 14 : group)) continue;
                float a = first.Read(t.Id), b = second?.Read(t.Id) ?? a;
                t.Draft.Value = b + (a - b) * weight[group] + offset * (t.Draft.Max - t.Draft.Min);
            }
            if (!locked(8))
            {
                foreach (var channel in new[] { ToneChannel.Skin, ToneChannel.Hair, ToneChannel.Eyes })
                {
                    var source = second == null || Next() < likeness ? first : second;
                    int zone = channel == ToneChannel.Skin ? 9 : channel == ToneChannel.Hair ? 12 : 3;
                    if (!locked(zone)) target.CopyTone(source,channel);
                }
            }
            target.EndEdit();
        }
    }
}
