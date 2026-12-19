#nullable enable
using System;

namespace CharacterStudio
{
    // Один жест определяется в момент захвата. Вертикальная координата направлена вверх.
    public sealed class FaceSculpt
    {
        private readonly FaceProfile _profile;
        private readonly int _group, _outward, _depth;
        private readonly bool _sideView;
        private readonly float _scale;
        private bool _vertical, _ended;
        private float _start, _previous, _distance;
        public FaceProfile.Trait? Trait { get; private set; }

        public FaceSculpt(FaceProfile profile, int group, float yaw, int side, float zoom)
        {
            _profile = profile;
            _group = group;
            _sideView = Math.Abs(yaw) >= 55;
            _outward = side < 0 ? -1 : 1;
            _depth = yaw < 0 ? -1 : 1;
            _scale = Math.Clamp(zoom, 1, 2.2f) * 112;
        }

        public static int Amount(FaceDraft d, float value)
        {
            float delta = value - d.Original;
            float span = delta >= 0 ? d.Max - d.Original : d.Original - d.Min;
            return span > 0 ? (int)Math.Round(delta / span * 100) : 0;
        }

        public static void SetAmount(FaceProfile profile, FaceDraft d, int amount, FaceDraft? paired = null)
        {
            profile.BeginEdit();
            float span = amount >= 0 ? d.Max - d.Original : d.Original - d.Min;
            d.Value = d.Original + Math.Clamp(amount, -100, 100) * span / 100;
            if (paired != null) paired.Value = d.Value;
            profile.EndEdit();
        }

        private string? Axis(bool vertical) => _group switch
        {
            0 => vertical || _sideView ? "jawsPosition" : "jawsSize",
            4 => vertical ? "nosePosition" : _sideView ? "nosePronounced" : "noseWidth",
            5 => vertical || _sideView ? "lipsSize" : "mouthSize",
            _ => null
        };

        public bool Drag(float dx, float dy, bool fine)
        {
            if (_ended || !float.IsFinite(dx) || !float.IsFinite(dy)) return false;
            if (Trait == null)
            {
                if (dx * dx + dy * dy <= 16) return false;
                _vertical = Math.Abs(dy) > Math.Abs(dx) || (_sideView && _group != 4);
                string? id = Axis(_vertical);
                foreach (var t in _profile.Traits)
                    if (t.Id == id) { Trait = t; break; }
                if (Trait == null) return false;
                _profile.BeginEdit();
                _start = Trait.Draft.Value;
            }
            float offset = _vertical ? dy : dx * (_sideView ? _depth : _outward);
            // Смена точности посреди протяжки не сдвигает уже установленную черту.
            _distance += (offset - _previous) * (fine ? .2f : 1);
            _previous = offset;
            var draft = Trait.Draft;
            draft.Value = _start + _distance * (draft.Max - draft.Min) / _scale;
            return true;
        }

        public void Finish(bool cancel)
        {
            if (_ended) return;
            _ended = true;
            if (Trait == null) return;
            if (cancel) Trait.Draft.Value = _start;
            _profile.EndEdit();
        }
    }
}
