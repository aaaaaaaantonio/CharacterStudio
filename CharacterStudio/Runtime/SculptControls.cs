#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    internal sealed partial class FacePanel
    {
        private FaceSculpt? _sculpt;
        private string? _selected, _entry;
        private bool _secondary, _escapeHeld;

        public void StopInput(CharacterEditor viewer)
        {
            _sculpt?.Finish(false);
            _sculpt = null;
            viewer.LockedGroup = null;
            _entry = null;
            _selected = null;
            viewer.Face.EndEdit();
        }

        private static bool Editable(int group) => group == 0 || group == 4 || group == 5;

        private string ShapeHint(CharacterEditor viewer)
        {
            if (viewer.Comparing) return "Исходная форма";
            if (_sculpt?.Trait != null) return _sculpt.Trait.Label + "    ·    Shift точнее    ·    Esc отменяет жест";
            bool side = Mathf.Abs(viewer.Yaw) >= 55;
            return _hover switch
            {
                4 => side ? "Нос    ·    Вбок — выступ, вверх — высота" : "Нос    ·    Вбок — ширина, вверх — высота",
                5 => side ? "Губы    ·    Вверх — полнота" : "Губы    ·    Вбок — ширина, вверх — полнота",
                0 => side ? "Челюсть    ·    Вверх — положение" : "Челюсть    ·    Вбок — ширина, вверх — положение",
                _ => "Тяните нос, губы или челюсть   ·   ПКМ — поворот"
            };
        }

        private bool ToolsKey(CharacterEditor viewer, Event e)
        {
            if (viewer.Conversation != null) return false;
            if (e.keyCode == KeyCode.Escape && _escapeHeld)
            {
                if (e.type == EventType.KeyUp) _escapeHeld = false;
                return true;
            }
            if (_sculpt != null)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    _escapeHeld = e.type == EventType.KeyDown;
                    _sculpt.Finish(true);
                    StopInput(viewer);
                    GUIUtility.hotControl = 0;
                }
                return true;
            }
            if (viewer.Comparing || viewer.ClothesOpen && (!viewer.HairView || viewer.Fitting) || viewer.CheckOpen || viewer.OptionsOpen || viewer.LibraryOpen || viewer.DialoguePanel || e.type != EventType.KeyDown ||
                e.control || e.command || GUIUtility.hotControl != 0) return false;
            var key = e.keyCode;
            bool confirm = key == KeyCode.Return || key == KeyCode.KeypadEnter;
            if (_entry == null && !confirm && key != KeyCode.LeftArrow && key != KeyCode.RightArrow &&
                key != KeyCode.UpArrow && key != KeyCode.DownArrow) return false;
            if (viewer.HairView)
            {
                if (_entry == null && (key == KeyCode.UpArrow || key == KeyCode.DownArrow))
                    _zone = Mathf.Clamp(_zone + (key == KeyCode.UpArrow ? -1 : 1), 0, Zones.Length-1);
                _selected = LengthIds[_zone];
            }
            FaceProfile.Trait? active = null, previous = null, next = null, first = null;
            foreach (var t in viewer.Face.All)
            {
                if (viewer.HairView ? t.Id != LengthIds[_zone] : t.Group != viewer.ActiveGroup) continue;
                first ??= t;
                if (active != null) { next = t; break; }
                if (_selected == null || t.Id == _selected) active = t;
                else previous = t;
            }
            if (active == null) { active = first; previous = null; }
            if (active == null) return false;
            _selected = active.Id;
            if (_entry != null)
            {
                if (confirm)
                {
                    if (int.TryParse(_entry, out int value)) FaceSculpt.SetAmount(viewer.Face, active.Draft, value, Mirror(viewer.Face, active));
                    _entry = null;
                }
                else if (key == KeyCode.Escape) { _entry = null; _escapeHeld = true; }
                else if (key == KeyCode.Backspace && _entry.Length > 0) _entry = _entry.Substring(0, _entry.Length - 1);
                else if (e.character == '-' && _entry.Length == 0) _entry = "-";
                else if (e.character >= '0' && e.character <= '9' && _entry.Length < (_entry.StartsWith("-") ? 4 : 3))
                    _entry += e.character;
                return true;
            }
            if (confirm) _entry = "";
            else if (key == KeyCode.UpArrow) _selected = (previous ?? active).Id;
            else if (key == KeyCode.DownArrow) _selected = (next ?? active).Id;
            else
            {
                var d = active.Draft;
                int step = (key == KeyCode.RightArrow ? 1 : -1) * (e.shift ? 1 : 5);
                FaceSculpt.SetAmount(viewer.Face, d, FaceSculpt.Amount(d, d.Value) + step, Mirror(viewer.Face, active));
            }
            return true;
        }
    }
}
