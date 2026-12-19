#nullable enable
using System;
using System.Collections.Generic;

namespace CharacterStudio
{
    public sealed class FaceDraft
    {
        private readonly float _span;
        private float _accepted, _value;
        public float Original { get; }
        public float Min => Math.Max(0, Original - _span);
        public float Max => Math.Min(1, Original + _span);
        public float Value
        {
            get => _value;
            set { if (float.IsFinite(value)) _value = Math.Clamp(value, Min, Max); }
        }

        public FaceDraft(float original, float span = .23f)
        {
            if (!(original >= 0 && original <= 1)) throw new ArgumentOutOfRangeException(nameof(original));
            if (!(span > 0 && span <= 1)) throw new ArgumentOutOfRangeException(nameof(span));
            _span = span;
            Original = _accepted = _value = original;
        }

        public void Commit() => _accepted = Value;
        public void Cancel() => Value = _accepted;
        public void Reset() => Value = Original;
    }

    public sealed class FaceProfile
    {
        public sealed class Trait
        {
            public int Group { get; }
            public string Id { get; }
            public string Label { get; }
            public FaceDraft Draft { get; }

            internal Trait(int group, string id, string label, FaceDraft draft)
            {
                Group = group;
                Id = id;
                Label = label;
                Draft = draft;
            }
        }

        public IReadOnlyList<Trait> Traits { get; }

        public FaceProfile(IReadOnlyDictionary<string, float> values)
        {
            var traits = new List<Trait>();
            void Add(int group, string id, string label, float span = .23f)
            {
                if (values.TryGetValue(id, out float value))
                    traits.Add(new Trait(group, id, label, new FaceDraft(value, span)));
            }

            // Дельты от исходного лица. Сужаем диапазон у костей с большим ходом.
            Add(0, "headWidth", "Ширина лица");
            Add(0, "foreheadSize", "Высота лба");
            Add(0, "jawsSize", "Ширина челюсти");
            Add(0, "jawsPosition", "Положение челюсти");
            Add(0, "mandibleSize", "Размер челюсти", .16f);
            Add(1, "chinSize", "Ширина подбородка");
            Add(1, "chinPosition", "Высота подбородка");
            Add(1, "chinPronounced", "Выступ подбородка");
            Add(2, "cheekWidth", "Ширина скул");
            Add(2, "cheekPronounced", "Выступ скул", .17f);
            Add(2, "cheekSize", "Объём скул", .14f);
            Add(2, "lowCheekPronounced", "Полнота щёк", .11f);
            Add(3, "eyeSize", "Размер глаз", .17f);
            Add(3, "eyeSpacing", "Расстояние между глазами");
            Add(3, "eyeRotation", "Наклон глаз", .16f);
            Add(3, "BrowPosition", "Высота бровей", .20f);
            Add(4, "noseSize", "Размер носа", .17f);
            Add(4, "noseWidth", "Ширина носа");
            Add(4, "nosePronounced", "Выступ носа");
            Add(4, "noseCurve", "Изгиб спинки", .14f);
            Add(4, "noseInclination", "Наклон кончика", .16f);
            Add(5, "mouthSize", "Ширина рта");
            Add(5, "lipsSize", "Полнота губ", .20f);
            Traits = traits;
        }

        public void Commit() { foreach (var t in Traits) t.Draft.Commit(); }
        public void Cancel() { foreach (var t in Traits) t.Draft.Cancel(); }
        public void Reset() { foreach (var t in Traits) t.Draft.Reset(); }
    }
}
