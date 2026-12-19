#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    internal sealed class FacePanel
    {
        public const float Width = 390;
        public static float Scale => Mathf.Min(Screen.width / 930f, Screen.height / 728f, 1.65f);
        private static readonly string[] Groups = { "Овал", "Подбородок", "Скулы", "Глаза", "Нос", "Губы" };
        private static readonly string[] Emotions = { "Покой", "Радость", "Грусть", "Злость", "Удивление", "Страх" };
        private static readonly Color Ink = new Color32(32, 49, 48, 255);
        private static readonly Color Pine = new Color32(50, 93, 85, 255);
        private static readonly Color Paper = new Color32(248, 246, 239, 255);
        private static readonly Color Stone = new Color32(231, 231, 222, 255);
        private static readonly Color Muted = new Color32(87, 105, 101, 255);
        private static readonly Color Line = new Color32(202, 208, 198, 255);
        private static readonly Color Gold = new Color32(232, 198, 150, 255);
        private readonly GUIStyle _caption = Style(22, false, TextAnchor.MiddleCenter);
        private readonly GUIStyle _title = Style(29, true, TextAnchor.MiddleLeft);
        private readonly GUIStyle _label = Style(16, false, TextAnchor.MiddleLeft);
        private readonly GUIStyle _small = Style(13, true, TextAnchor.MiddleLeft);
        private readonly GUIStyle _button = Style(14, true, TextAnchor.MiddleCenter);
        private readonly GUIStyle _hint = Style(13, false, TextAnchor.MiddleCenter);

        private static GUIStyle Style(int size, bool bold, TextAnchor align) => new(GUI.skin.label)
        {
            alignment = align, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
            padding = new RectOffset(), clipping = TextClipping.Clip
        };

        private static void Fill(Rect r, Color color, float radius = 0) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);

        private static void Text(Rect r, string text, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(r, text, style);
        }

        private bool Button(Rect r, string text, Color fill, Color ink)
        {
            bool over = r.Contains(Event.current.mousePosition);
            Fill(r, over && GUI.enabled ? Color.Lerp(fill, ink, .12f) : fill, 8);
            Text(r, text, _button, ink);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        public void Draw(CharacterEditor viewer)
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown || e.type == EventType.KeyUp)
            {
                if (viewer.HandleKey(e.type, e.keyCode)) GUIUtility.hotControl = 0;
                e.Use();
                return;
            }
            float scale = Scale;
            if (scale <= 0) return;
            float w = Screen.width / scale - Width, h = Screen.height / scale;
            var saved = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            try
            {
                if (viewer.Conversation != null)
                {
                    ConversationControls(viewer, viewer.Conversation, w + Width, h);
                    return;
                }
                Portrait(viewer, w, h);
                Properties(viewer, w, h);
            }
            finally
            {
                GUI.matrix = saved;
            }
        }

        private void ConversationControls(CharacterEditor viewer, ConversationPlayer player, float w, float h)
        {
            var frame = player.Frame;
            var line = player.Line;
            if (Button(new Rect(24, 22, 152, 42), "Назад    Esc", Ink, Paper))
            {
                viewer.EndConversation();
                return;
            }
            if (!frame.Finished && Button(new Rect(w - 362, 22, 178, 42),
                player.Paused ? "Играть    Пробел" : "Пауза    Пробел", Ink, Paper))
                player.TogglePause();
            if (Button(new Rect(w - 174, 22, 150, 42), "Сначала    R", frame.Finished ? Gold : Ink, frame.Finished ? Ink : Paper))
                player.Replay();

            float width = Mathf.Min(w - 92, 692);
            float x = (w - width) * .5f;
            float y = h - 140;
            Fill(new Rect(x, y, width, 116), new Color32(24, 41, 41, 242), 16);
            string name = line.speaker == Role.First ? viewer.firstName : viewer.secondName;
            string label = frame.Finished ? "Конец разговора" : name;
            Text(new Rect(x + 24, y + 9, width - 48, 28), label, _button, Gold);
            Text(new Rect(x + width - 95, y + 9, 86, 28), $"{frame.Index + 1}  /  {player.Count}", _hint, Stone);
            _caption.wordWrap = true;
            Text(new Rect(x + 22, y + 32, width - 44, 58), line.text, _caption, Paper);
            var progress = new Rect(x + 26, y + 97, width - 52, 4);
            Fill(progress, Muted, 2);
            progress.width *= player.Position / player.Timeline.Duration;
            Fill(progress, Gold, 2);
        }

        private static void Finish(CharacterEditor viewer, bool apply)
        {
            GUIUtility.hotControl = 0;
            viewer.Close(apply);
        }

        private void Portrait(CharacterEditor viewer, float w, float h)
        {
            var e = Event.current;
            Fill(new Rect(22, 22, 86 + viewer.options.Length * 47, 48), Ink, 12);
            Text(new Rect(40, 22, 70, 48), "Облик", _small, Paper);
            for (int i = 0; i < viewer.options.Length; i++)
            {
                bool active = i == viewer.Index;
                if (Button(new Rect(102 + 47 * i, 28, 42, 36), (i + 1).ToString(),
                    active ? Gold : Ink, active ? Ink : Paper)) viewer.Select(i);
            }
            if (viewer.Comparing)
            {
                Fill(new Rect(w - 188, 22, 166, 48), Gold, 12);
                Text(new Rect(w - 188, 22, 166, 48), "Исходный облик", _button, Ink);
            }
            else if (viewer.CanConverse && Button(new Rect(w - 188, 22, 166, 48), "Разговор    T", Ink, Paper))
                viewer.StartConversation();
            float x = w / 2 - 234, y = h - 98;
            Fill(new Rect(x, y, 468, 78), Ink, 14);
            bool front = Mathf.Abs(viewer.Yaw) < .1f;
            bool profile = Mathf.Abs(Mathf.Abs(viewer.Yaw) - 90) < .1f;
            if (Button(new Rect(x + 8, y + 8, 94, 36), "Анфас", front ? Pine : Ink, Paper)) viewer.Yaw = 0;
            if (Button(new Rect(x + 106, y + 8, 104, 36), "Профиль", profile ? Pine : Ink, Paper))
                viewer.Yaw = viewer.Yaw < 0 ? -90 : 90;
            if (Button(new Rect(x + 214, y + 8, 122, 36), viewer.Smiling ? "Без улыбки" : "Улыбка",
                viewer.Smiling ? Gold : Ink, viewer.Smiling ? Ink : Paper)) viewer.Smiling = !viewer.Smiling;
            if (Button(new Rect(x + 340, y + 8, 120, 36), viewer.Live ? "Мимика вкл" : "Мимика выкл",
                viewer.Live ? Gold : Ink, viewer.Live ? Ink : Paper)) viewer.Live = !viewer.Live;
            Text(new Rect(x, y + 46, 468, 26), "Q / E  Поворот      Пробел  Улыбка      M  Мимика", _hint, Paper);

            var stage = new Rect(0, 76, w, h - 178);
            int id = GUIUtility.GetControlID(FocusType.Passive, stage);
            if (e.type == EventType.MouseDown && e.button == 0 && stage.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                e.Use();
            }
            if (GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseDrag)
            {
                viewer.Yaw = Mathf.Clamp(viewer.Yaw + e.delta.x * .36f, -105, 105);
                e.Use();
            }
            else if (e.type == EventType.MouseUp)
            {
                GUIUtility.hotControl = 0;
                e.Use();
            }
        }

        private void Properties(CharacterEditor viewer, float start, float height)
        {
            Fill(new Rect(start, 0, Width, height), Paper);
            float x = start + 26;
            float y = Mathf.Max(0, (height - 820) * .5f);
            float bottom = height - y;
            bool dialogue = viewer.DialoguePanel;
            Text(new Rect(x, y + 19, 330, 22), "ВНЕШНОСТЬ", _small, Pine);
            Text(new Rect(x, y + 44, 225, 40), dialogue ? "Диалог" : "Черты лица", _title, Ink);
            if (Button(new Rect(x + 218, y + 45, 120, 38), dialogue ? "К лицу   D" : "Диалог   D", Pine, Paper))
                viewer.DialoguePanel = !dialogue;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !viewer.Comparing;
            if (dialogue) DialogueTab(viewer, x, y);
            else Traits(viewer, x, y, bottom);
            GUI.enabled = enabled;
            Text(new Rect(x, bottom - 176, 338, 23), viewer.Comparing ? "Правки сохранены в черновике" :
                dialogue ? "Мимика не меняет форму лица" : "Нажмите на число для сброса одной черты", _hint, Muted);
            if (Button(new Rect(x, bottom - 140, 164, 40), viewer.Comparing ? "К правкам" : "Сравнить",
                viewer.Comparing ? Gold : Stone, Ink)) viewer.Comparing = !viewer.Comparing;
            GUI.enabled = enabled && !viewer.Comparing;
            if (Button(new Rect(x + 174, bottom - 140, 164, 40), dialogue ? "Сбросить диалог" : "Сбросить всё", Stone, Ink))
            {
                if (dialogue)
                {
                    viewer.Mood = Emotion.Neutral;
                    viewer.Intensity = .85f;
                    viewer.FocusPreview = false;
                    viewer.FocusPoint = Vector2.zero;
                    viewer.Smiling = false;
                    if (viewer.Speaking) viewer.ToggleSpeech();
                }
                else viewer.Face.Reset();
            }
            Fill(new Rect(x, bottom - 82, 338, 1), Line);
            if (Button(new Rect(x + 154, bottom - 65, 184, 44), "Применить", Pine, Paper)) Finish(viewer, true);
            GUI.enabled = enabled;
            if (Button(new Rect(x, bottom - 65, 144, 44), "Отмена   Esc", Stone, Ink)) Finish(viewer, false);
        }

        private void Traits(CharacterEditor viewer, float x, float y, float bottom)
        {
            for (int i = 0; i < Groups.Length; i++)
            {
                var rect = new Rect(x + i % 3 * 115, y + 104 + i / 3 * 43, 108, 36);
                bool active = i == viewer.Group;
                if (Button(rect, Groups[i], active ? Pine : Stone, active ? Paper : Ink)) viewer.Group = i;
            }
            float pitch = (bottom - y - 384) / 5;
            float row = y + 208;
            foreach (var t in viewer.Face.Traits)
            {
                if (t.Group != viewer.Group) continue;
                Slider(t, x, row, viewer.Comparing);
                row += pitch;
            }
        }

        private static bool Drag(Rect area, out Vector2 point)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive, area);
            point = e.mousePosition;
            if (GUI.enabled && e.button == 0 && e.type == EventType.MouseDown && area.Contains(point))
                GUIUtility.hotControl = id;
            if (!GUI.enabled || GUIUtility.hotControl != id ||
                (e.type != EventType.MouseDown && e.type != EventType.MouseDrag && e.type != EventType.MouseUp)) return false;
            if (e.type == EventType.MouseUp) GUIUtility.hotControl = 0;
            e.Use();
            return true;
        }

        private void DialogueTab(CharacterEditor viewer, float x, float y)
        {
            Text(new Rect(x, y + 98, 200, 21), "ЭМОЦИЯ", _small, Pine);
            for (int i = 0; i < Emotions.Length; i++)
            {
                var cell = new Rect(x + i % 3 * 115, y + 127 + i / 3 * 42, 108, 36);
                bool selected = (int)viewer.Mood == i;
                if (Button(cell, Emotions[i], selected ? Pine : Stone, selected ? Paper : Ink))
                    viewer.Mood = (Emotion)i;
            }

            Text(new Rect(x, y + 218, 180, 22), "Сила эмоции", _label, Ink);
            Text(new Rect(x + 282, y + 218, 56, 22), Mathf.RoundToInt(viewer.Intensity * 100) + "%", _button, Pine);
            if (Drag(new Rect(x, y + 240, 338, 32), out var p))
                viewer.Intensity = Mathf.InverseLerp(x + 9, x + 329, p.x);
            float width = 320 * viewer.Intensity;
            Fill(new Rect(x + 9, y + 254, 320, 4), Line, 2);
            Fill(new Rect(x + 9, y + 254, width, 4), Pine, 2);
            Fill(new Rect(x + width, y + 247, 18, 18), Pine, 9);
            Fill(new Rect(x + width + 5, y + 252, 8, 8), Paper, 4);

            Text(new Rect(x, y + 284, 195, 32), "ВЗГЛЯД", _small, Pine);
            string look = viewer.FocusPreview ? "По точке" : viewer.interlocutor != null ? "Собеседник" : "Свободный";
            if (Button(new Rect(x + 196, y + 283, 142, 32), look, viewer.FocusPreview ? Gold : Stone, Ink))
                viewer.FocusPreview = !viewer.FocusPreview;
            var pad = new Rect(x, y + 324, 338, 94);
            Fill(pad, Stone, 10);
            Fill(new Rect(x + 16, pad.center.y, 306, 1), Line);
            Fill(new Rect(pad.center.x, pad.y + 10, 1, 74), Line);
            if (Drag(pad, out var focus))
            {
                viewer.FocusPoint = new Vector2(Mathf.Clamp((focus.x - pad.center.x) / 152, -1, 1),
                    Mathf.Clamp((pad.center.y - focus.y) / 33, -1, 1));
                viewer.FocusPreview = true;
            }
            var dot = pad.center + Vector2.Scale(viewer.FocusPoint, new Vector2(152, -33));
            Fill(new Rect(dot.x - 11, dot.y - 11, 22, 22), viewer.FocusPreview ? Pine : Muted, 11);
            Fill(new Rect(dot.x - 5, dot.y - 5, 10, 10), viewer.FocusPreview ? Gold : Paper, 5);
            Text(new Rect(x, y + 420, 338, 23), "Переместите точку, чтобы направить взгляд", _hint, Muted);

            Text(new Rect(x, y + 457, 95, 22), "РЕПЛИКА", _small, Pine);
            var clip = viewer.previewSpeech;
            string time = clip == null ? "Нет аудиозаписи" : $"{viewer.SpeechPosition:F1} / {clip.length:F1} с";
            Text(new Rect(x + 185, y + 457, 153, 22), time, _hint, Muted);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && clip != null;
            if (Button(new Rect(x, y + 488, 338, 42), viewer.Speaking ? "Остановить    R" : "Произнести    R",
                viewer.Speaking ? Gold : Ink, viewer.Speaking ? Ink : Paper)) viewer.ToggleSpeech();
            GUI.enabled = enabled;
            Fill(new Rect(x, y + 538, 338, 4), Line, 2);
            if (clip != null && viewer.Speaking)
                Fill(new Rect(x, y + 538, 338 * Mathf.Clamp01(viewer.SpeechPosition / clip.length), 4), Pine, 2);
        }

        private void Slider(FaceProfile.Trait trait, float x, float y, bool original)
        {
            var d = trait.Draft;
            var e = Event.current;
            var track = new Rect(x, y + 25, 338, 32);
            int id = GUIUtility.GetControlID(FocusType.Passive, track);
            if (GUI.enabled && e.button == 0 && e.type == EventType.MouseDown && track.Contains(e.mousePosition))
                GUIUtility.hotControl = id;
            if (GUI.enabled && GUIUtility.hotControl == id &&
                (e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.type == EventType.MouseUp))
            {
                float t = Mathf.InverseLerp(x + 9, x + 329, e.mousePosition.x);
                d.Value = Mathf.Lerp(d.Min, d.Max, t);
                if (e.type == EventType.MouseUp) GUIUtility.hotControl = 0;
                e.Use();
            }
            float value = original ? d.Original : d.Value;
            float delta = value - d.Original;
            float span = delta >= 0 ? d.Max - d.Original : d.Original - d.Min;
            int amount = span > 0 ? Mathf.RoundToInt(delta / span * 100) : 0;
            Text(new Rect(x, y, 272, 24), trait.Label, _label, Ink);
            if (Button(new Rect(x + 282, y - 2, 56, 27), amount.ToString("+0;-0;0"), Stone, Pine)) d.Reset();
            float center = x + 9 + 320 * Mathf.InverseLerp(d.Min, d.Max, d.Original);
            float thumb = x + 9 + 320 * Mathf.InverseLerp(d.Min, d.Max, value);
            Fill(new Rect(x + 9, y + 39, 320, 4), Line, 2);
            Fill(new Rect(Mathf.Min(center, thumb), y + 39, Mathf.Abs(center - thumb), 4), Pine, 2);
            Fill(new Rect(center - 1, y + 34, 2, 14), Muted, 1);
            Fill(new Rect(thumb - 9, y + 32, 18, 18), Pine, 9);
            Fill(new Rect(thumb - 4, y + 37, 8, 8), GUIUtility.hotControl == id ? Gold : Paper, 4);
        }
    }
}
