#nullable enable
using System;

namespace CharacterStudio
{
    // Изменяются только незакреплённые поля текущего черновика.
    public sealed class FaceVariation
    {
        private int _pins;
        internal int Mask => _pins;
        public uint Seed { get; set; } = 1;

        public bool Locked(int group) => (uint)group < 18 && (_pins & (1 << group)) != 0;
        public void Toggle(int group)
        {
            if ((uint)group < 18) _pins ^= 1 << group;
        }

        public void Similar(FaceProfile profile, uint seed)
        {
            // Отдельная последовательность редактора с фиксированным начальным значением.
            uint Next()
            {
                seed = unchecked(seed * 1664525u + 1013904223u);
                return seed >> 8;
            }

            profile.BeginEdit();
            foreach (var t in profile.Traits)
            {
                float offset = (Next() / 16777216f - .5f) * .32f;
                if (Locked(t.Group)) continue;
                var d = t.Draft;
                d.Value += offset * (d.Max - d.Min);
            }
            if (!Locked(8) && !Locked(3))
            {
                int eye = (int)(Next() % FaceProfile.ToneCount) + 1;
                profile.RestoreTones(profile.Tone(ToneChannel.Skin), profile.Tone(ToneChannel.Hair), eye);
            }
            profile.EndEdit();
        }

        public bool Preset(FaceProfile profile, int group, int option)
        {
            if (Locked(group) || (uint)option > 2 || (group != 0 && group != 4 && group != 5)) return false;
            float Pick(float a, float b, float c) => option == 0 ? a : option == 1 ? b : c;
            profile.BeginEdit();
            foreach (var t in profile.Traits)
            {
                if (t.Group != group) continue;
                float relative = t.Id switch
                {
                    "headWidth" => Pick(-.45f, .22f, .1f),
                    "jawsSize" => Pick(-.3f, -.26f, .56f),
                    "jawsPosition" => Pick(.05f, .18f, -.27f),
                    "mandibleSize" => Pick(-.16f, -.32f, .2f),
                    "noseWidth" => Pick(-.43f, .07f, .36f),
                    "noseSize" => Pick(-.14f, -.39f, .28f),
                    "noseCurve" => Pick(-.18f, .2f, .14f),
                    "nosePronounced" => Pick(.15f, -.26f, .21f),
                    "noseInclination" => Pick(0, .35f, -.18f),
                    "lipsSize" => Pick(-.34f, .09f, .51f),
                    "mouthSize" => Pick(-.19f, .42f, .05f),
                    _ => 0
                };
                var d = t.Draft;
                d.Value = d.Original + relative * (relative > 0 ? d.Max - d.Original : d.Original - d.Min);
            }
            profile.EndEdit();
            return true;
        }
    }
}
