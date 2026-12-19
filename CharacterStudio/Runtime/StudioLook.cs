#nullable enable
using System;
using System.Collections.Generic;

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
        public Field[] shape = Array.Empty<Field>();
        private static readonly string[] Skin = { "base", "porcelain", "peach", "sand", "olive", "bronze", "chestnut", "ebony" };
        private static readonly string[] Hair = { "base", "graphite", "chocolate", "chestnut", "copper", "ashbrown", "wheat", "ash" };
        private static readonly string[] Eyes = { "base", "brown", "amber", "hazel", "green", "grey", "blue", "navy" };

        public static StudioLook Capture(FaceProfile profile, string model, string title)
        {
            var result = new StudioLook
            {
                version = 1, title = title.Trim(), model = model,
                skin = Skin[profile.Tone(ToneChannel.Skin)],
                hair = Hair[profile.Tone(ToneChannel.Hair)],
                eyes = Eyes[profile.Tone(ToneChannel.Eyes)],
                shape = new Field[profile.Traits.Count]
            };
            for (int i = 0; i < result.shape.Length; i++)
            {
                var t = profile.Traits[i];
                result.shape[i] = new Field { id = t.Id, value = t.Draft.Value };
            }
            Array.Sort(result.shape, (a, b) => string.CompareOrdinal(a.id, b.id));
            return result;
        }

        public bool ValidHeader => version == 1 && !string.IsNullOrWhiteSpace(model) && model.Length <= 128 &&
            !string.IsNullOrWhiteSpace(title) && title.Length <= 32 && !Array.Exists(title.ToCharArray(), char.IsControl) &&
            shape != null && shape.Length <= 256 && thumbnail != null && thumbnail.Length <= 65536;

        public bool Apply(FaceProfile profile, string expected, int group = -1)
        {
            if (!ValidHeader || model != expected || group < -1 || group > 8 || shape.Length != profile.Traits.Count)
                return false;
            var values = new Dictionary<string, float>(StringComparer.Ordinal);
            foreach (var field in shape)
            {
                if (field == null || string.IsNullOrEmpty(field.id) || !float.IsFinite(field.value) ||
                    !values.TryAdd(field.id, field.value)) return false;
            }
            foreach (var trait in profile.Traits)
                if (!values.TryGetValue(trait.Id, out float value) || value < trait.Draft.Min || value > trait.Draft.Max)
                    return false;
            int s = Array.IndexOf(Skin, skin), h = Array.IndexOf(Hair, hair), e = Array.IndexOf(Eyes, eyes);
            if (s < 0 || h < 0 || e < 0) return false;

            // Все поля проверены до начала единого шага, включая частичную загрузку.
            profile.EndEdit();
            profile.BeginEdit();
            foreach (var trait in profile.Traits)
                if (group == -1 || group == trait.Group) trait.Draft.Value = values[trait.Id];
            if (group == -1 || group == 8) profile.RestoreTones(s, h, e);
            profile.EndEdit();
            return true;
        }
    }
}
