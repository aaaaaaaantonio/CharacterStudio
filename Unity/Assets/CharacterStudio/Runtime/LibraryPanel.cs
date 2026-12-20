#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    internal sealed partial class FacePanel
    {
        private string _name = "";
        private bool _typing, _overwrite;
        private int _slot;

        private bool LibraryKey(CharacterEditor editor, Event e)
        {
            if (!editor.LibraryOpen || editor.Conversation != null) { _typing = false; return false; }
            if (_escapeHeld && e.keyCode == KeyCode.Escape)
            {
                if (e.type == EventType.KeyUp) _escapeHeld = false;
                return true;
            }
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                _escapeHeld = true;
                if (_typing) _typing = false;
                else if (editor.Comparing) editor.Comparing = false;
                else editor.LibraryOpen = false;
                return true;
            }
            if (!_typing) return false;
            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) _typing = false;
                else if (e.keyCode == KeyCode.Backspace && _name.Length > 0) _name = _name.Substring(0, _name.Length - 1);
                else if (!char.IsControl(e.character) && !char.IsSurrogate(e.character) && _name.Length < 26)
                    _name += e.character;
            }
            return true;
        }

        private void Library(CharacterEditor editor, float start, float height)
        {
            float x = start + 26, y = Mathf.Max(0, (height - 728) * .5f);
            Fill(new Rect(start, 0, Width, height), Paper);
            var input = new Rect(x, y + 402, 338, 40);
            if (Event.current.type == EventType.MouseDown && !input.Contains(Event.current.mousePosition)) _typing = false;
            Text(new Rect(x, y + 15, 230, 34), "Мои образы", _title, Ink);
            if (Button(new Rect(x + 238, y + 16, 100, 34), "К лицу", Pine, Paper))
            {
                editor.Comparing = false;
                editor.LibraryOpen = false;
                _typing = _overwrite = false;
                return;
            }
            Text(new Rect(x, y + 61, 338, 22), "ВАРИАНТЫ ЭТОГО СЕАНСА", _small, Pine);
            bool enabled = GUI.enabled;
            for (int i = 0; i < 2; i++)
            {
                float left = x + 172 * i;
                string tag = i == 0 ? "A" : "B";
                var item = editor.SavedVariant(i);
                GUI.enabled = enabled && !editor.Comparing;
                if (Button(new Rect(left, y + 90, 166, 33), "Запомнить " + tag, Stone, Ink)) editor.Remember(i);
                GUI.enabled = enabled && item != null;
                if (Button(new Rect(left, y + 129, 166, 33), "Показать " + tag,
                    item != null && item.title == editor.VariantName && editor.Comparing ? Gold : Stone, Ink)) editor.Preview(item);
                if (Button(new Rect(left, y + 168, 166, 32), "Взять " + tag + " целиком", Stone, Ink)) editor.RestoreLook(item);
                if (Button(new Rect(left, y + 206, 166, 32), Groups[editor.Group] + " из " + tag, Stone, Ink))
                    editor.RestoreLook(item, editor.Group);
            }
            GUI.enabled = enabled;
            if (Button(new Rect(x, y + 247, 338, 34), editor.Comparing ? "Вернуться к правкам" : "Исходный облик",
                editor.Comparing ? Gold : Ink, editor.Comparing ? Ink : Paper)) editor.Comparing = !editor.Comparing;
            Fill(new Rect(x, y + 299, 338, 1), Line);
            Text(new Rect(x, y + 311, 300, 22), "ЛОКАЛЬНАЯ БИБЛИОТЕКА", _small, Pine);
            var shelf = editor.Shelf;
            int page = _slot / 4;
            if (Button(new Rect(x, y + 341, 44, 44), "‹", Stone, Ink))
            {
                _slot = (_slot + StudioShelf.Slots - 1) % StudioShelf.Slots;
                _overwrite = false;
            }
            if (Button(new Rect(x + 294, y + 341, 44, 44), "›", Stone, Ink))
            {
                _slot = (_slot + 1) % StudioShelf.Slots;
                _overwrite = false;
            }
            for (int i = 0; i < 4; i++)
            {
                int slot = page * 4 + i;
                var r = new Rect(x + 53 + i * 59, y + 337, 54, 54);
                Fill(r, _slot == slot ? Pine : Stone, 8);
                var icon = shelf.Icon(slot);
                if (icon != null) GUI.DrawTexture(new Rect(r.x + 3, r.y + 3, 48, 48), icon);
                else Text(r, (slot + 1).ToString(), _button, _slot == slot ? Paper : Ink);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    _slot = slot;
                    _overwrite = false;
                }
            }
            var selected = shelf.Get(_slot);
            string label = selected?.title ?? (shelf.Occupied(_slot) ? "Недоступно" : "Свободно");
            string title = string.IsNullOrWhiteSpace(_name) ? "Образ " + (_slot + 1) : _name.Trim();
            Fill(input, _typing ? Gold : Stone, 8);
            Text(new Rect(x + 10, input.y, 318, 40), _typing ? _name + "|" : _name.Length > 0 ? _name : "Название нового образа", _label, Ink);
            if (GUI.Button(input, GUIContent.none, GUIStyle.none)) { _typing = true; _overwrite = false; }
            Text(new Rect(x, y + 448, 338, 31), $"Ячейка {_slot + 1}   ·   {label}", _hint, Muted);
            GUI.enabled = enabled && selected != null;
            if (Button(new Rect(x, y + 484, 163, 38), "Открыть", Stone, Ink)) editor.RestoreLook(selected);
            GUI.enabled = enabled && selected != null && selected.model == editor.ModelId;
            if (Button(new Rect(x + 173, y + 484, 165, 38), "Примерить", Stone, Ink)) editor.Preview(selected);
            GUI.enabled = enabled && !editor.Comparing;
            if (Button(new Rect(x, y + 530, 338, 40), _overwrite ? "Подтвердить замену" : "Сохранить в ячейку",
                _overwrite ? Gold : Pine, _overwrite ? Ink : Paper))
            {
                if (!_overwrite && shelf.Occupied(_slot)) _overwrite = true;
                else
                {
                    editor.StartCoroutine(editor.SaveLook(_slot, title, _overwrite));
                    _overwrite = false;
                }
            }
            GUI.enabled = enabled;
            Text(new Rect(x, y + 579, 338, 32), editor.LibraryMessage.Length > 0 ? editor.LibraryMessage :
                shelf.Notice.Length > 0 ? shelf.Notice : "Файлы хранятся рядом с редактором", _hint, Pine);
            GUI.enabled = enabled && selected != null && !editor.Comparing && !editor.Fitting;
            if (Button(new Rect(x, y + 615, 338, 34), "Взять только окраску волос", Stone, Ink)) editor.RestoreHairDye(selected);
            GUI.enabled = enabled;
            if (Button(new Rect(x, y + 661, 338, 44), "Продолжить редактирование", Ink, Paper))
            {
                editor.Comparing = false;
                editor.LibraryOpen = false;
                _typing = _overwrite = false;
            }
        }
    }
}
