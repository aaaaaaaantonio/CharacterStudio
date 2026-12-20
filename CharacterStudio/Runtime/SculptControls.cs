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
            EndLayerGesture(viewer.Face,true);
            StopWardrobeInput();
            _field = -1;
            _sculpt?.Finish(false);
            _sculpt = null;
            viewer.LockedGroup = null;
            _entry = null;
            _selected = null;
            viewer.Face.EndEdit();
        }

        private Rect ShapeTools(CharacterEditor viewer, float x, float y, out string? help)
        {
            help = null;
            var bounds = new Rect(x,y,166,132);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !viewer.Fitting;
            Fill(bounds,Ink,12);
            if (Button(new Rect(x+6,y+6,154,36),viewer.HairHidden ? "Показать волосы" : "Скрыть волосы",
                viewer.HairHidden ? Gold : Pine,viewer.HairHidden ? Ink : Paper))
                viewer.HairHidden = !viewer.HairHidden;
            for (int i = 0; i < 2; i++)
            {
                var rect = new Rect(x+6,y+48+42*i,154,36);
                var saved = viewer.SavedVariant(i);
                string tag = i == 0 ? "A" : "B";
                string label = saved == null ? "Запомнить " + tag : Groups[viewer.Group] + " из " + tag;
                if (rect.Contains(Event.current.mousePosition))
                    help = saved == null ? "Сохранить весь облик в " + tag + " до конца сеанса"
                        : "Вернуть только выбранную область из " + tag + "    ·    Перезапись в библиотеке L";
                if (!Button(rect,label,Stone,Ink)) continue;
                if (saved == null) viewer.Remember(i);
                else viewer.RestoreLook(saved,viewer.Group);
            }
            GUI.enabled = enabled;
            return bounds;
        }

        private bool _releasePortrait;

        public void LostFocus(CharacterEditor viewer)
        {
            if (_sculpt == null && _dragLayer == null && !viewer.Face.HasActiveEdit) return;
            if (_sculpt == null && _dragLayer == null) viewer.CancelAdjustment();
            EndLayerGesture(viewer.Face,true);
            _sculpt?.Finish(true);
            _sculpt = null;
            viewer.LockedGroup = null;
            _turning = false;
            _releasePortrait = true;
        }

        private string ShapeHint(CharacterEditor viewer, FaceProfile.Trait? across, FaceProfile.Trait? up)
        {
            if (viewer.Comparing) return "Исходная форма";
            if (_sculpt?.Trait != null) return _sculpt.Trait.Label + "    ·    Shift точнее    ·    Esc отменяет жест";
            if (across != null && up != null) return $"Вбок — {across.Label.ToLowerInvariant()}    ·    Вверх — {up.Label.ToLowerInvariant()}";
            if (across != null) return "Вбок — " + across.Label.ToLowerInvariant();
            if (up != null) return "Вверх — " + up.Label.ToLowerInvariant();
            return "Потяните черту лица    ·    ПКМ — поворот";
        }

        // Показываем только те направления, для которых у модели есть параметр.
        private static void DrawAxes(Vector2 point, bool horizontal, bool vertical)
        {
            void LineAt(float dx, float dy, float width, float height)
            {
                Fill(new Rect(point.x+dx-1, point.y+dy-1, width+2, height+2), Ink, 2);
                Fill(new Rect(point.x+dx, point.y+dy, width, height), Gold, 2);
            }
            if (horizontal) LineAt(-16,-1,32,2);
            if (vertical) LineAt(-1,-16,2,32);
            Fill(new Rect(point.x-6,point.y-6,12,12), Ink, 6);
            Fill(new Rect(point.x-4,point.y-4,8,8), Gold, 4);
        }

        private bool AdjustmentKey(CharacterEditor viewer, Event e)
        {
            if (!viewer.Face.HasActiveEdit || _sculpt != null || _dragLayer != null) return false;
            // Единственный владелец ввода до отпускания мыши — активная правка.
            if (e.keyCode == KeyCode.Escape)
            {
                _escapeHeld = e.type == EventType.KeyDown;
                _field = -1;
                viewer.CancelAdjustment();
                GUIUtility.hotControl = 0;
            }
            return true;
        }

        private bool ToolsKey(CharacterEditor viewer, Event e)
        {
            if (viewer.Conversation != null) return false;
            if (e.keyCode == KeyCode.Escape && _escapeHeld)
            {
                if (e.type == EventType.KeyUp) _escapeHeld = false;
                return true;
            }
            if ((_transferring || _innerPalette) && viewer.ClothesOpen && e.keyCode==KeyCode.Escape)
            {
                _escapeHeld=e.type==EventType.KeyDown;
                StopWardrobeInput();
                return true;
            }
            if (_sculpt != null || _dragLayer != null)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    _escapeHeld = e.type == EventType.KeyDown;
                    _sculpt?.Finish(true);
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
            if (viewer.HairView && _hairPage == 1 && !viewer.Avatar.CanCurl) return false;
            if (viewer.HairView && _hairPage == 0)
            {
                if (_entry == null && (key == KeyCode.UpArrow || key == KeyCode.DownArrow))
                    _zone = Mathf.Clamp(_zone + (key == KeyCode.UpArrow ? -1 : 1), 0, Zones.Length-1);
                _selected = LengthIds[_zone];
            }
            FaceProfile.Trait? active = null, previous = null, next = null, first = null;
            foreach (var t in viewer.Face.All)
            {
                bool visible = viewer.HairView ? _hairPage switch
                {
                    1 => t.Extension == "waves",
                    2 => t.Group == StudioSettings.HairDye,
                    _ => t.Id == LengthIds[_zone]
                } : t.Group == viewer.ActiveGroup;
                if (!visible) continue;
                if (viewer.DetailsOpen && viewer.DetailGroup == StudioSettings.Iris && !VisibleEyeField(t)) continue;
                if (MarksOpen(viewer) && !VisibleLayerField(viewer.Face,t)) continue;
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
