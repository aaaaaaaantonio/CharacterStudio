#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace CharacterStudio
{
    // Собранная модель одного участника. Ползунки не обращаются к генератору одежды и атласов.
    public sealed class StudioAvatar
    {
        private readonly DynamicCharacterAvatar _avatar;
        private readonly Dictionary<string, DnaSetter> _dna;
        private readonly Dictionary<string, float> _baseValues;
        private readonly Dictionary<string, Transform> _bones;
        private readonly FaceRig _rig;
        public event Action? ShapeApplied;
        public Transform Root => _avatar.transform;
        private UMAPreset? _preset;
        private float _cheekLift;
        public SkinnedMeshRenderer Skin { get; }
        public Transform Head { get; }
        public Transform Hips { get; }
        public FaceRig Rig => _rig;
        private PortraitPalette? _palette;
        internal PortraitPalette Palette => _palette ??= new PortraitPalette(Root);
        internal Vector3 Landmark(string name, Vector3 fallback) =>
            _bones.TryGetValue(name, out var bone) ? bone.position : Head.position + Root.rotation * fallback;

        public StudioAvatar(DynamicCharacterAvatar avatar, UMAPreset initial)
        {
            _avatar = avatar;
            _dna = avatar.GetDNA();
            _baseValues = _dna.ToDictionary(p => p.Key, p => p.Value.Get());
            // При первой генерации GetDNA может вернуть нейтральное значение до применения пресета.
            foreach (var item in initial.Definition.Dna)
                if (_dna.ContainsKey(item.Name)) _baseValues[item.Name] = item.Value;
            _bones = Root.GetComponentsInChildren<Transform>().GroupBy(t => t.name)
                .ToDictionary(g => g.Key, g => g.First());
            Head = _bones["Head"];
            Hips = _bones["Hips"];
            Skin = avatar.GetComponentInChildren<SkinnedMeshRenderer>();
            _rig = new FaceRig(Root, _bones);
        }

        // После применения DNA руки возвращаются в Т-позу. Для отдельного портрета опускаем плечи.
        internal void RelaxArms()
        {
            void Lower(string side, float sign)
            {
                if (!_bones.TryGetValue(side + "Arm", out var arm) ||
                    !_bones.TryGetValue(side + "ForeArm", out var elbow)) return;
                Vector3 down = Root.rotation * new Vector3(.14f * sign, -1, .035f);
                arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, down) * arm.rotation;
            }
            Lower("Left", -1);
            Lower("Right", 1);
        }

        public FaceProfile Profile(UMAPreset preset) => new(preset.Definition.Dna
            .Where(d => _dna.ContainsKey(d.Name)).ToDictionary(d => d.Name, d => d.Value));

        public void Show(bool visible)
        {
            if (Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
        }

        private bool Set(string id, float value)
        {
            if (!_dna.TryGetValue(id, out var setter) || setter.Get() == value) return false;
            setter.Set(value);
            return true;
        }

        public void Apply(UMAPreset preset, FaceProfile face, bool original)
        {
            Palette.Apply(face, original);
            bool changed = _preset != preset;
            if (changed)
            {
                _preset = preset;
                // Пресеты бывают неполными. На общей модели пропуски не должны наследовать чужие правки.
                var values = preset.Definition.Dna.ToDictionary(d => d.Name, d => d.Value);
                foreach (var item in _baseValues)
                    Set(item.Key, values.TryGetValue(item.Key, out float value) ? value : item.Value);
            }
            float lift = 0;
            foreach (var trait in face.Traits)
            {
                float value = original ? trait.Draft.Original : trait.Draft.Value;
                if (trait.Id == "cheekHeight") lift = (value - .5f) * .009f;
                else changed |= Set(trait.Id, value);
            }
            if (!changed && _cheekLift == lift) return;

            // Все правки кадра попадают в один пересчёт. Смещения мимики в базу не входят.
            _rig.Restore();
            _avatar.ResetToTPoseAndApplyDNA();
            _avatar.NewDNAPostApply();
            _cheekLift = lift;
            // После пересчёта горизонтальный сдвиг уже задан UMA. Добавляем высоту в осях тела.
            if (lift != 0)
            {
                _bones["LeftCheek"].position += Root.up * lift;
                _bones["RightCheek"].position += Root.up * lift;
            }
            _rig.Capture();
            ShapeApplied?.Invoke();
        }
    }
}
