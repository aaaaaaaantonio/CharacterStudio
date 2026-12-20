#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace CharacterStudio
{
    // Только данные персонажа. Идентификаторы оттенков не зависят от порядка образцов на панели.
    [Serializable]
    public sealed class StudioLook
    {
        [Serializable]
        public sealed class Field
        {
            public string id = "";
            public float value;
        }

        public int version;
        public string model = "", title = "", thumbnail = "";
        public string skin = "", hair = "", eyes = "";
        public string rightEye = "", lips = "", shadow = "", blush = "", roots = "", tips = "", brows = "";
        public string top = "", bottom = "", shoes = "", accessory = "";
        public Field[] shape = Array.Empty<Field>();
        private static readonly string[] Skin = { "base", "porcelain", "peach", "sand", "olive", "bronze", "chestnut", "ebony" };
        private static readonly string[] Hair = { "base", "graphite", "chocolate", "chestnut", "copper", "ashbrown", "wheat", "ash" };
        private static readonly string[] Eyes = { "base", "brown", "amber", "hazel", "green", "grey", "blue", "navy" };

        public static StudioLook Capture(FaceProfile profile, string model, string title)
        {
            string Code(ToneChannel channel, string[]? ids = null)
            {
                int rgb = profile.Rgb(channel);
                return rgb >= 0 ? "#" + rgb.ToString("X6") : ids != null ? ids[profile.Tone(channel)] : "base";
            }
            var result = new StudioLook
            {
                version = profile.Has("hairLength") ? 3 : 2, title = title.Trim(), model = model,
                skin = Code(ToneChannel.Skin, Skin), hair = Code(ToneChannel.Hair, Hair), eyes = Code(ToneChannel.Eyes, Eyes),
                rightEye = Code(ToneChannel.RightEye), lips = Code(ToneChannel.Lips), shadow = Code(ToneChannel.Shadow),
                blush = Code(ToneChannel.Blush), roots = Code(ToneChannel.Roots), tips = Code(ToneChannel.Tips),
                brows = Code(ToneChannel.Brows), top = Code(ToneChannel.Top), bottom = Code(ToneChannel.Bottom),
                shoes = Code(ToneChannel.Shoes), accessory = Code(ToneChannel.Accessory),
                shape = new Field[profile.All.Count]
            };
            for (int i = 0; i < result.shape.Length; i++)
            {
                var t = profile.All[i];
                result.shape[i] = new Field { id = t.Id, value = t.Draft.Value };
            }
            Array.Sort(result.shape, (a, b) => string.CompareOrdinal(a.id, b.id));
            return result;
        }

        public bool ValidHeader => (version >= 1 && version <= 3) && !string.IsNullOrWhiteSpace(model) && model.Length <= 128 &&
            !string.IsNullOrWhiteSpace(title) && title.Length <= 32 && !Array.Exists(title.ToCharArray(), char.IsControl) &&
            shape != null && shape.Length <= 256 && thumbnail != null && thumbnail.Length <= 65536;

        public bool Apply(FaceProfile profile, string expected, int group = -1)
        {
            var expectedFields = version == 1 ? profile.Traits : profile.All;
            bool haircut = profile.Has("hairLength");
            bool migrate = version == 2 && haircut;
            if (version == 3 && !haircut) return false;
            if (!ValidHeader || model != expected || group < -1 || group > 64 || shape.Length != expectedFields.Count - (migrate ? 4 : 0))
                return false;
            var values = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var field in shape)
            {
                if (field == null || string.IsNullOrEmpty(field.id) || !float.IsFinite(field.value) ||
                    !values.TryAdd(field.id, field.value)) return false;
            }
            // Добавляем только поля, отсутствовавшие в v2. Любая подмена старого поля отклоняется.
            if (migrate)
                foreach (string key in new[] { "hairLength", "frontLength", "sideLength", "backLength" })
                    if (!values.TryAdd(key, profile.Control(key).Original)) return false;
            foreach (var trait in expectedFields)
                if (!values.TryGetValue(trait.Id, out float value) || value < trait.Draft.Min || value > trait.Draft.Max ||
                    trait.Draft.Steps > 0 && value * trait.Draft.Steps % 1 != 0)
                    return false;
            if (version >= 2 && profile.CombinationAllowed != null && !profile.CombinationAllowed(values)) return false;
            int Decode(string? code, string[]? ids = null)
            {
                if (code != null && code.Length == 7 && code[0] == '#' &&
                    int.TryParse(code.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
                    return FaceProfile.FirstRgb + rgb;
                if (ids != null) return Array.IndexOf(ids, code);
                return version == 1 || code == "base" ? 0 : -1;
            }
            int[] tones = { Decode(skin, Skin), Decode(hair, Hair), Decode(eyes, Eyes), Decode(rightEye),
                Decode(lips), Decode(shadow), Decode(blush), Decode(roots), Decode(tips), Decode(brows),
                Decode(top), Decode(bottom), Decode(shoes), Decode(accessory) };
            if (Array.Exists(tones, value => value < 0)) return false;

            // Все поля проверены до начала единого шага, включая частичную загрузку.
            profile.EndEdit();
            profile.BeginEdit();
            foreach (var trait in profile.All)
                if (group == -1 || group == trait.Group || group == trait.AnatomyGroup) trait.Draft.Value =
                    values.TryGetValue(trait.Id, out float restored) ? restored : trait.Draft.Original;
            if (group == -1 || group == 8) profile.RestoreTones(tones);
            profile.EndEdit();
            return true;
        }
    }
}
