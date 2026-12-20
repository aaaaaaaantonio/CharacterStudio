#nullable enable
using System;

namespace CharacterStudio
{
    public enum PresetSection
    {
        Look, Portrait, Body, Motion, Jaw, Chin, Cheeks, Eyes, Nose, Lips, Forehead, Ears,
        Brows, Skin, Iris, Makeup, Marks, Cut, Dye, Beard, Clothes
    }

    // Форма задаётся относительно текущей основы, без последовательного накопления дельт.
    public static class StudioPresets
    {
        private static readonly PresetCatalog Catalog = new();

        public static int Count(PresetSection section) => Catalog.Count(section);
        public static string Name(PresetSection section, int index) => Catalog.Get(section,index)?.Name ?? "";
        public static bool Adjustable(PresetSection section) =>
            section >= PresetSection.Portrait && section <= PresetSection.Ears;

        internal static bool Available(FaceProfile profile, FaceVariation pins, PresetSection section,
            int index, Func<string,int,bool>? supports = null)
        {
            var preset = Catalog.Get(section,index);
            if (preset == null) return false;
            bool any = false;
            foreach (var field in preset.Fields)
            {
                if (pins.Locked(field.Zone) || field.Key == "beard" && !profile.Has("beard")) continue;
                if (!profile.Has(field.Key)) return false;
                var d = profile.Control(field.Key);
                if (d.Steps > 0 && field.Value > 0 && field.Key != "wrist" &&
                    supports != null && !supports(field.Key,field.Value)) return false;
                any = true;
            }
            return any;
        }

        public static bool Apply(FaceProfile profile, FaceVariation pins, PresetSection section,
            int index, float strength = 1)
        {
            if (!float.IsFinite(strength) || strength < 0 || strength > 1 ||
                !Available(profile,pins,section,index)) return false;
            profile.EndEdit();
            profile.BeginEdit();
            Write(profile,pins,section,index,strength);
            profile.EndEdit();
            return true;
        }

        // Во время перетаскивания начало и конец единого шага истории задаёт панель.
        internal static void Write(FaceProfile profile, FaceVariation pins, PresetSection section,
            int index, float strength)
        {
            var preset = Catalog.Get(section,index)!;
            foreach (var field in preset.Fields)
            {
                if (!profile.Has(field.Key) || pins.Locked(field.Zone)) continue;
                var d = profile.Control(field.Key);
                if (d.Steps > 0) d.Value = (float)field.Value / d.Steps;
                else if (field.Relative)
                {
                    float scale = field.Value > 0 ? d.Max-d.Original : d.Original-d.Min;
                    d.Value = d.Original + scale*(field.Value*.01f)*strength;
                }
                else d.Value = field.Value*.01f;
            }
            if ((section == PresetSection.Clothes || section == PresetSection.Look) && !pins.Locked(15) && profile.Has("top"))
                OutfitSet.ClearIncompatible(profile,Outfit.Index(profile,"top"));
            if (section == PresetSection.Marks && !pins.Locked(11)) SkinLayers.UseLegacyPreset(profile);
            if (pins.Locked(8)) return;
            foreach (var tone in preset.Colors)
            {
                if (pins.Locked(tone.Zone)) continue;
                // Встроенные тона не включают косметические слои со значением 0.
                if (tone.Rgb < 0) profile.ClearTone(tone.Channel);
                else profile.SetRgb(tone.Channel, tone.Rgb);
            }
        }
    }
}
