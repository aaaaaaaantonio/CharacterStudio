#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Forma
{
    // Схема конкретной основы. Значения и пределы берём из тех же регуляторов, что и при загрузке.
    public sealed class ProfileSchema
    {
        private static readonly string[] Regions =
        {
            "jaw", "chin", "cheeks", "eyes", "nose", "lips", "forehead", "ears", "colors",
            "skin", "makeup", "marks", "hair", "beard", "body", "outfit", "motion", "age"
        };
        private static readonly string[] Materials =
        {
            "skin", "hair", "iris.left", "iris.right", "lips", "shadow", "blush", "hair.roots",
            "hair.tips", "brows", "outfit.top", "outfit.bottom", "outfit.shoes", "outfit.accessory"
        };
        public static string MaterialId(ToneChannel channel) => Materials[(int)channel];

        // Код в v2–v4 фиксирован. У разных основ одному назначению могут отвечать разные ресурсы.
        private static readonly Dictionary<string,string[]> Items = new(StringComparer.Ordinal)
        {
            ["hairStyle"] = new[] { "hair.base", "hair.bob", "hair.bun", "hair.swept", "hair.short",
                "hair.curve-under", "hair.parted", "hair.ponytail", "hair.straight" },
            ["beard"] = new[] { "beard.base", "beard.shaved", "beard.trimmed", "beard.goatee", "beard.circle", "beard.curtain" },
            ["inner"] = new[] { "inner.base", "inner.top" },
            ["top"] = new[] { "top.base", "top.casual", "top.hoodie", "top.jacket" },
            ["bottom"] = new[] { "bottom.base", "bottom.shorts", "bottom.pants", "bottom.alternate" },
            ["shoes"] = new[] { "shoes.base", "shoes.casual", "shoes.boots" },
            ["wrist"] = new[] { "wrist.base", "wrist.first", "wrist.second" }
        };

        public static string? ItemId(string slot, int code) =>
            Items.TryGetValue(slot, out var names) && (uint)code < names.Length ? names[code] : null;

        public sealed class Field
        {
            public string Id { get; }
            public string RegionId => Regions[LockGroup];
            public string Section { get; }
            public string Unit { get; }
            public float Default { get; }
            public float Min { get; }
            public float Max { get; }
            public int Steps { get; }
            public int LockGroup { get; }
            public string? PartnerId { get; }
            public bool Inheritable { get; }

            internal Field(FaceProfile.Trait trait)
            {
                Id = trait.Id;
                Section = trait.Extension;
                Default = trait.Draft.Original;
                Min = trait.Draft.Min;
                Max = trait.Draft.Max;
                Steps = trait.Draft.Steps;
                Unit = Steps switch
                {
                    0 => "normalized", 1 => "flag", 8 => "item", 255 => "byte",
                    1 << 24 => "rgb", _ => "index"
                };
                PartnerId = StudioSettings.PartnerId(trait);
                LockGroup = trait.AnatomyGroup >= 0 ? trait.AnatomyGroup : trait.Group switch
                {
                    StudioSettings.Skin => 9, StudioSettings.Makeup => 10, StudioSettings.Marks => 11,
                    StudioSettings.Iris or StudioSettings.Rest => 3,
                    StudioSettings.Hair when Id == "lash" => 3,
                    StudioSettings.Hair or StudioSettings.Haircut or StudioSettings.HairDye or StudioSettings.HairLinks => 12,
                    StudioSettings.Frame or StudioSettings.Build or StudioSettings.Limbs => 14,
                    Outfit.Group => Id == "hairStyle" ? 12 : Id == "beard" ? 13 : 15,
                    StudioSettings.Movement => 16, StudioSettings.Age => 17,
                    _ => throw new ArgumentException("Unknown field " + Id)
                };
                Inheritable = trait.AnatomyGroup >= 0 || LockGroup == 14 && Id != "posture";
            }
        }

        public string ModelId { get; }
        public static bool ValidModels(string[] ids)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in ids)
                if (!StudioLook.ValidModelId(id) || !seen.Add(id)) return false;
            return ids.Length > 0;
        }

        public string MeshId => "uma.human3.lod0.v1";
        public IReadOnlyDictionary<string,Field> Fields { get; }

        public static ProfileSchema Describe(FaceProfile profile, string modelId) => new(profile, modelId);

        private ProfileSchema(FaceProfile profile, string modelId)
        {
            if (!StudioLook.ValidModelId(modelId)) throw new ArgumentException("Invalid model", nameof(modelId));
            ModelId = modelId;
            var fields = new Dictionary<string,Field>(StringComparer.Ordinal);
            foreach (var t in profile.All) fields.Add(t.Id, new Field(t));
            Fields = new ReadOnlyDictionary<string,Field>(fields);
        }
    }
}
