#nullable enable
using System;
using System.Collections.Generic;

namespace Forma
{
    public sealed class FaceDraft
    {
        private readonly float _span;
        private float _accepted, _value;
        public int Steps { get; }
        public float Original { get; }
        public float Min => Math.Max(0, Original - _span);
        public float Max => Math.Min(1, Original + _span);
        public float Value
        {
            get => _value;
            set
            {
                if (!float.IsFinite(value)) return;
                _value = Quantize(Math.Clamp(value, Min, Max));
            }
        }

        // Один и тот же результат float нужен при вводе и чтении файла, включая шаги 1/3 и 1/255.
        internal float Quantize(float value) =>
            Steps == 0 ? value : (float)(Math.Round((double)value * Steps) / Steps);

        public FaceDraft(float original, float span = .23f, int steps = 0)
        {
            if (!(original >= 0 && original <= 1)) throw new ArgumentOutOfRangeException(nameof(original));
            if (!(span > 0 && span <= 1)) throw new ArgumentOutOfRangeException(nameof(span));
            _span = span;
            Steps = steps;
            Original = _accepted = _value = original;
        }

        public void Commit() => _accepted = Value;
        public void Cancel() => Value = _accepted;
        public void Reset() => Value = Original;
    }

    public enum ToneChannel { Skin, Hair, Eyes, RightEye, Lips, Shadow, Blush, Roots, Tips, Brows, Top, Bottom, Shoes, Accessory }

    public sealed class FaceProfile
    {
        public sealed class Trait
        {
            public int Group { get; }
            public string Id { get; }
            public string Label { get; }
            public int AnatomyGroup => Extension == "eyes" ? 3 : Id switch
            {
                "bridge" or "tipLift" or "leftNoseWing" or "rightNoseWing" => 4,
                "lipBow" or "leftCorner" or "rightCorner" => 5,
                "chinTaper" => 1,
                "outerLids" or "leftBrow" or "rightBrow" or "browAngle" or "irisFibre" or "irisRing" => 3,
                "highCheek" or "leftCheek" or "rightCheek" => 2,
                _ => Group < 8 ? Group : -1
            };
            public FaceDraft Draft { get; }

            // Пустая строка обозначает базовый набор полей прежних версий образа.
            internal string Extension { get; }

            internal Trait(int group, string id, string label, FaceDraft draft, string extension = "")
            {
                Extension = extension;
                Group = group;
                Id = id;
                Label = label;
                Draft = draft;
            }
        }

        public const int ToneCount = 7;
        private const int HistoryLimit = 64;
        private const int ChannelCount = (int)ToneChannel.Accessory + 1;
        private readonly int[] _tones = new int[ChannelCount], _acceptedTones = new int[ChannelCount];
        private readonly List<Snapshot> _past = new(), _future = new();
        private Snapshot? _before;
        internal int Revision { get; private set; }
        public bool CanUndo => _past.Count > 0;
        public bool CanRedo => _future.Count > 0;
        public IReadOnlyList<Trait> Traits { get; }
        private readonly List<Trait> _all = new();
        private readonly Dictionary<string, FaceDraft> _controls = new(StringComparer.Ordinal);
        public IReadOnlyList<Trait> All => _all;
        internal OutfitSet? Outfits { get; set; }
        internal void RefreshView() => Revision++;
        public FaceDraft Control(string id) => Outfits?.Piece(id) ?? _controls[id];
        public bool Has(string id) => _controls.ContainsKey(id);
        public float Read(string id, bool original = false)
        {
            var control = Outfits?.Piece(id);
            if (control==null && !_controls.TryGetValue(id,out control)) return 0;
            return original ? control.Original : control.Value;
        }

        internal Func<IReadOnlyDictionary<string, float>, bool>? CombinationAllowed { get; set; }
        internal void Define(int group, string id, string label, float value, float span = 1, int steps = 0, string extension = "")
        {
            var draft = new FaceDraft(value, span, steps);
            _controls.Add(id, draft);
            _all.Add(new Trait(group, id, label, draft, extension));
        }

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
            Add(0, "jawsSize", "Ширина челюсти");
            Add(0, "jawsPosition", "Положение челюсти");
            Add(0, "mandibleSize", "Размер челюсти", .16f);
            Add(1, "chinSize", "Ширина подбородка");
            Add(1, "chinPosition", "Высота подбородка");
            Add(1, "chinPronounced", "Выступ подбородка");
            Add(2, "cheekWidth", "Ширина скул");
            Add(2, "cheekPronounced", "Выступ скул", .17f);
            Add(2, "cheekSize", "Объём скул", .14f);
            // В Human 3.0 cheekPosition и cheekWidth дублируют одну ось. Высоту задаём отдельно.
            if (values.ContainsKey("cheekPosition"))
                traits.Add(new Trait(2, "cheekHeight", "Высота скул", new FaceDraft(.5f, .5f)));
            Add(2, "lowCheekPosition", "Высота щёк", .14f);
            Add(2, "lowCheekPronounced", "Полнота щёк", .11f);
            Add(3, "eyeSize", "Размер глаз", .17f);
            Add(3, "eyeSpacing", "Расстояние между глазами");
            Add(3, "eyeRotation", "Наклон глаз", .16f);
            Add(3, "EyePosition", "Посадка глаз", .14f);
            Add(3, "BrowPosition", "Высота бровей", .20f);
            Add(4, "noseSize", "Размер носа", .17f);
            Add(4, "noseWidth", "Ширина носа");
            Add(4, "nosePronounced", "Выступ носа");
            Add(4, "noseCurve", "Изгиб спинки", .14f);
            Add(4, "noseInclination", "Наклон кончика", .16f);
            Add(4, "nosePosition", "Высота носа", .15f);
            Add(5, "mouthSize", "Ширина рта");
            Add(5, "lipsSize", "Полнота губ", .20f);
            Add(6, "foreheadSize", "Выступ надбровья");
            Add(6, "foreheadPosition", "Высота надбровья", .18f);
            Add(7, "earsSize", "Размер ушей", .19f);
            Add(7, "earsPosition", "Высота ушей", .17f);
            Add(7, "earsRotation", "Разворот ушей", .16f);
            Add(7, "earsPitch", "Наклон ушей", .16f);
            Add(7, "earsYaw", "Оттопыренность", .16f);
            Traits = traits;
            _all.AddRange(traits);
            foreach (var t in traits) _controls.Add(t.Id, t.Draft);
        }

        // Снимок создаётся на границе жеста. Мимика и положение камеры в него не входят.
        private sealed class Snapshot
        {
            private readonly float[] _shape;
            private readonly int[] _colors;

            public Snapshot(FaceProfile profile)
            {
                _shape = new float[profile.All.Count];
                for (int i = 0; i < _shape.Length; i++) _shape[i] = profile.All[i].Draft.Value;
                _colors = (int[])profile._tones.Clone();
            }

            public bool Matches(FaceProfile profile)
            {
                for (int i = 0; i < _shape.Length; i++)
                    if (_shape[i] != profile.All[i].Draft.Value) return false;
                for (int i = 0; i < _colors.Length; i++)
                    if (_colors[i] != profile._tones[i]) return false;
                return true;
            }

            public void Restore(FaceProfile profile)
            {
                for (int i = 0; i < _shape.Length; i++) profile.All[i].Draft.Value = _shape[i];
                _colors.CopyTo(profile._tones, 0);
            }
        }

        internal bool HasActiveEdit => _before != null;
        public void BeginEdit() => _before ??= new Snapshot(this);

        // Прерванный жест не вытесняет команды Undo и не обрывает ветку Redo.
        public bool CancelEdit()
        {
            if (_before == null) return false;
            _before.Restore(this);
            _before = null;
            return true;
        }

        public void EndEdit()
        {
            var step = _before;
            _before = null;
            if (step == null || step.Matches(this)) return;
            if (_past.Count == HistoryLimit) _past.RemoveAt(0);
            Revision++;
            _past.Add(step);
            _future.Clear();
        }

        private bool Move(List<Snapshot> source, List<Snapshot> destination)
        {
            EndEdit();
            if (source.Count == 0) return false;
            destination.Add(new Snapshot(this));
            int last = source.Count - 1;
            Revision++;
            source[last].Restore(this);
            source.RemoveAt(last);
            return true;
        }

        public bool Undo() => Move(_past, _future);
        public bool Redo() => Move(_future, _past);
        internal int BaseTone(ToneChannel channel) => _tones[(int)channel];
        internal void SetBaseTone(ToneChannel channel, int tone) => _tones[(int)channel] = tone;
        public int Tone(ToneChannel channel) => Outfits?.ActiveTone(channel) ?? BaseTone(channel);
        internal void WriteTone(ToneChannel channel, int tone)
        {
            if (Outfits?.SetTone(channel,tone) != true) SetBaseTone(channel,tone);
        }

        // Старые файлы ссылались на семь именованных образцов. Пользовательский RGB хранится без потери точности.
        internal const int FirstRgb = ToneCount + 1;
        public int Rgb(ToneChannel channel) => Math.Max(-1, Tone(channel) - FirstRgb);

        public void SetRgb(ToneChannel channel, int color)
        {
            if ((uint)color > 0xFFFFFF) throw new ArgumentOutOfRangeException(nameof(color));
            if ((uint)channel >= _tones.Length) throw new ArgumentOutOfRangeException(nameof(channel));
            bool transaction = _before == null;
            if (transaction) BeginEdit();
            if (channel == ToneChannel.Brows && Has("linkBrows")) Control("linkBrows").Value = 0;
            WriteTone(channel,FirstRgb+color);
            string? layer = channel == ToneChannel.Lips ? "lipPigment" : channel == ToneChannel.Blush ? "blush" :
                channel == ToneChannel.Shadow ? "eyeShadow" : null;
            if (layer != null && Has(layer) && Read(layer) == 0) Control(layer).Value = .64f;
            if (transaction) EndEdit();
        }

        // Ноль возвращает материал исходного образа.
        public void SetTone(ToneChannel channel, int index)
        {
            if ((uint)index > ToneCount || (channel > ToneChannel.Eyes && index != 0)) throw new ArgumentOutOfRangeException(nameof(index));
            if ((uint)channel >= _tones.Length) throw new ArgumentOutOfRangeException(nameof(channel));
            EndEdit();
            if (Tone(channel) == index) return;
            BeginEdit();
            WriteTone(channel,index);
            EndEdit();
        }

        internal void CopyTone(FaceProfile from, ToneChannel channel) => WriteTone(channel,from.Tone(channel));
        internal void ClearTone(ToneChannel channel) => WriteTone(channel,0);
        internal void RestoreTones(int[] keys) => keys.CopyTo(_tones,0);
        internal void RestorePalette(int[] keys,IReadOnlyDictionary<string,float> values)
        {
            OutfitSet.ReadPalette(values,keys);
            for (int i=0; i<keys.Length; i++) WriteTone((ToneChannel)i,keys[i]);
        }

        internal void RestoreTones(int skin, int hair, int eyes)
        {
            _tones[(int)ToneChannel.Skin] = skin;
            _tones[(int)ToneChannel.Hair] = hair;
            _tones[(int)ToneChannel.Eyes] = eyes;
        }

        private void ForgetHistory()
        {
            _before = null;
            Revision++;
            _past.Clear();
            _future.Clear();
        }

        public void Commit()
        {
            foreach (var t in _all) t.Draft.Commit();
            _tones.CopyTo(_acceptedTones, 0);
            ForgetHistory();
        }

        public void Cancel()
        {
            foreach (var t in _all) t.Draft.Cancel();
            _acceptedTones.CopyTo(_tones, 0);
            ForgetHistory();
        }

        public void Reset()
        {
            EndEdit();
            BeginEdit();
            foreach (var t in _all) t.Draft.Reset();
            Array.Clear(_tones, 0, _tones.Length);
            EndEdit();
        }
    }
}
