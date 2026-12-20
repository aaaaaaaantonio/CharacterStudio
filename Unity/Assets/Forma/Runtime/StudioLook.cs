#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Forma
{
    // Только данные персонажа. Идентификаторы оттенков не зависят от порядка образцов на панели.
    [Serializable]
    public sealed class StudioLook
    {
        public const int MaxBytes = 128 * 1024;
        public const int MaxFields = 256, MaxExtensions = 32;
        [Serializable]
        public sealed class Field
        {
            public string id = "";
            // Пропущенное значение должно быть отвергнуто до применения, даже когда 0 допустим.
            public float value = float.NaN;
        }

        [Serializable]
        public sealed class Extension
        {
            public string id = "";
            public int version;
            public Field[] fields = Array.Empty<Field>();
        }

        public Extension[] extensions = Array.Empty<Extension>();
        public int version;
        public string model = "", title = "", thumbnail = "";
        public string skin = "", hair = "", eyes = "";
        public string rightEye = "", lips = "", shadow = "", blush = "", roots = "", tips = "", brows = "";
        public string top = "", bottom = "", shoes = "", accessory = "";
        public Field[] shape = Array.Empty<Field>();
        private static readonly string[] Skin = { "base", "porcelain", "peach", "sand", "olive", "bronze", "chestnut", "ebony" };
        private static readonly string[] Hair = { "base", "graphite", "chocolate", "chestnut", "copper", "ashbrown", "wheat", "ash" };
        private static readonly string[] Eyes = { "base", "brown", "amber", "hazel", "green", "grey", "blue", "navy" };

        private static string Encode(FaceProfile profile, ToneChannel channel, string[]? ids = null)
        {
            int tone = profile.BaseTone(channel);
            return tone >= FaceProfile.FirstRgb ? "#" + (tone - FaceProfile.FirstRgb).ToString("X6") :
                ids != null ? ids[tone] : "base";
        }

        private static int DecodeTone(string? code, string[]? ids = null)
        {
            if (code != null && code.Length == 7 && code[0] == '#' &&
                int.TryParse(code.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int rgb))
                return FaceProfile.FirstRgb + rgb;
            if (ids != null) return Array.IndexOf(ids, code);
            return code == "base" ? 0 : -1;
        }

        internal static string DyeCode(FaceProfile profile, ToneChannel channel) =>
            Encode(profile, channel, channel == ToneChannel.Hair ? Hair : null);

        internal static int DyeTone(string code, ToneChannel channel) =>
            DecodeTone(code, channel == ToneChannel.Hair ? Hair : null);

        public static StudioLook Capture(FaceProfile profile, string model, string title)
        {
            string Code(ToneChannel channel, string[]? ids = null) => Encode(profile, channel, ids);
            var result = new StudioLook
            {
                version = profile.Has("hairLength") ? 3 : 2, title = title.Trim(), model = model,
                skin = Code(ToneChannel.Skin, Skin), hair = Code(ToneChannel.Hair, Hair), eyes = Code(ToneChannel.Eyes, Eyes),
                rightEye = Code(ToneChannel.RightEye), lips = Code(ToneChannel.Lips), shadow = Code(ToneChannel.Shadow),
                blush = Code(ToneChannel.Blush), roots = Code(ToneChannel.Roots), tips = Code(ToneChannel.Tips),
                brows = Code(ToneChannel.Brows), top = Code(ToneChannel.Top), bottom = Code(ToneChannel.Bottom),
                shoes = Code(ToneChannel.Shoes), accessory = Code(ToneChannel.Accessory),
            };
            var core = new List<Field>(profile.All.Count);
            var groups = new SortedDictionary<string, List<Field>>(StringComparer.Ordinal);
            foreach (var t in profile.All)
            {
                var field = new Field { id = t.Id, value = t.Draft.Value };
                if (t.Extension.Length == 0) core.Add(field);
                else
                {
                    if (!groups.TryGetValue(t.Extension, out var fields))
                        groups.Add(t.Extension, fields = new List<Field>());
                    fields.Add(field);
                }
            }
            static Field[] Sorted(List<Field> fields)
            {
                fields.Sort((a, b) => string.CompareOrdinal(a.id, b.id));
                return fields.ToArray();
            }
            if (groups.TryGetValue(StudioSettings.NoseSection, out var wings) && wings.TrueForAll(f => f.value == .5f))
                groups.Remove(StudioSettings.NoseSection);
            result.shape = Sorted(core);
            if (groups.Count > 0)
            {
                result.version = 4;
                result.extensions = new Extension[groups.Count];
                int index = 0;
                foreach (var pair in groups)
                    result.extensions[index++] = new Extension { id = pair.Key, version = 1, fields = Sorted(pair.Value) };
            }
            return result;
        }

        internal static bool ValidModelId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 128 &&
            id == id.Trim() && !Array.Exists(id.ToCharArray(), char.IsControl);
        public bool ValidHeader => version >= 1 && version <= 4 && ValidModelId(model) &&
            !string.IsNullOrWhiteSpace(title) && title.Length <= 32 && !Array.Exists(title.ToCharArray(), char.IsControl) &&
            shape != null && shape.Length <= MaxFields && thumbnail != null && thumbnail.Length <= 65536 &&
            (extensions == null || extensions.Length == 0 || version == 4 && extensions.Length <= MaxExtensions);

        // Ограничиваем размер до выделения массивов. Проверку набора черт и доступности
        // предметов выполняет приёмник после выбора конкретной модели.
        internal StudioLook? Snapshot()
        {
            if (!ValidHeader) return null;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            Field[]? CopyFields(Field[]? source, string section = "")
            {
                if (source == null || source.Length > MaxFields) return null;
                bool wings = section == StudioSettings.NoseSection;
                if (wings && source.Length != 2) return null;
                var copy = new Field[source.Length];
                for (int i = 0; i < source.Length; i++)
                {
                    var item = source[i];
                    if (item == null || string.IsNullOrEmpty(item.id) || !float.IsFinite(item.value) ||
                        !ids.Add(item.id)) return null;
                    // При записи ячейки нет модели. Проверяем состав пары и шкалу до замены файла.
                    if (wings != (item.id is "leftNoseWing" or "rightNoseWing") ||
                        wings && (item.value < 0 || item.value > 1)) return null;
                    copy[i] = new Field { id = item.id, value = item.value };
                }
                return copy;
            }

            var core = CopyFields(shape);
            if (core == null) return null;
            var result = (StudioLook)MemberwiseClone();
            result.shape = core;
            if (extensions == null) return result;
            var sections = new HashSet<string>(StringComparer.Ordinal);
            result.extensions = new Extension[extensions.Length];
            for (int i = 0; i < extensions.Length; i++)
            {
                var group = extensions[i];
                if (group == null || string.IsNullOrEmpty(group.id) || group.version != 1 || !sections.Add(group.id))
                    return null;
                var data = CopyFields(group.fields, group.id);
                if (data == null || data.Length == 0) return null;
                result.extensions[i] = new Extension { id = group.id, version = group.version, fields = data };
            }
            return result;
        }

        private bool TryRead(FaceProfile profile, Dictionary<string, float> values)
        {
            if (version >= 3 && !profile.Has("hairLength")) return false;
            var expected = new Dictionary<string, FaceProfile.Trait>(StringComparer.Ordinal);
            foreach (var t in version == 1 ? profile.Traits : profile.All) expected.Add(t.Id, t);
            bool VersionTwoLength(string key) => version == 2 &&
                key is "hairLength" or "frontLength" or "sideLength" or "backLength";

            bool ReadFields(Field[] fields, string section)
            {
                if (fields == null || fields.Length > MaxFields || fields.Length > expected.Count) return false;
                foreach (var field in fields)
                {
                    if (field == null || string.IsNullOrEmpty(field.id) || !float.IsFinite(field.value) ||
                        !expected.TryGetValue(field.id, out var t) || t.Extension != section ||
                        VersionTwoLength(field.id) || !values.TryAdd(field.id, field.value)) return false;
                    var d = t.Draft;
                    if (field.value < d.Min || field.value > d.Max ||
                        !field.value.Equals(d.Quantize(field.value))) return false;
                }
                return true;
            }

            if (!ReadFields(shape, "")) return false;
            var sections = new HashSet<string>(StringComparer.Ordinal);
            foreach (var part in extensions ?? Array.Empty<Extension>())
            {
                if (part == null || string.IsNullOrEmpty(part.id) || part.version != 1 || !sections.Add(part.id) ||
                    part.fields == null || part.fields.Length == 0 || !ReadFields(part.fields, part.id)) return false;
            }

            // Заполняем только целиком отсутствующие группы и четыре длины, введённые в v3.
            foreach (var t in expected.Values)
            {
                if (values.ContainsKey(t.Id)) continue;
                if (!VersionTwoLength(t.Id) && (t.Extension.Length == 0 || sections.Contains(t.Extension))) return false;
                values.Add(t.Id, t.Draft.Original);
            }
            if (!SkinLayers.Validate(values,sections.Contains(SkinLayers.Section))) return false;
            return version == 1 || profile.CombinationAllowed == null || profile.CombinationAllowed(values);
        }

        public bool Apply(FaceProfile profile, string expected, int group = -1)
        {
            if (!ValidHeader || model != expected || group < -1 || group > 64) return false;
            var values = new Dictionary<string, float>(StringComparer.Ordinal);
            if (!TryRead(profile, values)) return false;
            int Decode(string? code, string[]? ids = null)
            {
                int tone = DecodeTone(code, ids);
                return version == 1 && ids == null && tone < 0 ? 0 : tone;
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
            if (group == -1) profile.RestoreTones(tones);
            else if (group == 8) profile.RestorePalette(tones,values);
            profile.EndEdit();
            return true;
        }
    }
}
