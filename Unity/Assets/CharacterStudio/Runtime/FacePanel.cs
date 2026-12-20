#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    internal sealed partial class FacePanel
    {
        public const float Width = 390;
        public static float Scale => Mathf.Min(Screen.width / 930f, Screen.height / 728f, 1.65f);
        private static readonly string[] Groups = { "Овал", "Подбородок", "Скулы", "Глаза", "Нос", "Губы", "Лоб", "Уши", "Цвета" };
        private static readonly string[] Channels = { "Кожа", "Волосы", "Глаза", "Одежда" };
        private Vector2 _press;
        private float _initialYaw, _thumbStart, _pairedStart, _pressX;
        private bool _grabbedThumb;
        private int _pickedGroup = -1;
        private Vector2 _pickedAt;
        private bool _turning, _focus;
        private int _hover = -1;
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
            if (_releasePortrait)
            {
                // OnApplicationFocus вызывается за пределами OnGUI.
                GUIUtility.hotControl = 0;
                _releasePortrait = false;
            }
            if (viewer.Capturing) return;
            if (viewer.HidePanel && Event.current.type != EventType.KeyDown && Event.current.type != EventType.KeyUp) return;
            var e = Event.current;
            if (e.type == EventType.KeyDown || e.type == EventType.KeyUp)
            {
                if (!AdjustmentKey(viewer, e) && !ColorKey(viewer, e) && !LibraryKey(viewer, e) &&
                    !ToolsKey(viewer, e) && viewer.HandleKey(e.type, e.keyCode, e.control || e.command, e.shift))
                {
                    StopInput(viewer);
                    GUIUtility.hotControl = 0;
                }
                e.Use();
                return;
            }
            float scale = Scale;
            if (scale <= 0) return;
            float w = Screen.width / scale - Width, h = Screen.height / scale;
            var saved = GUI.matrix;
            // Запоминаем координату до смены матрицы. IMGUI может пересчитать её по системному курсору.
            var pointer = e.mousePosition;
            bool pointing = e.isMouse || e.type == EventType.ScrollWheel;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (pointing) e.mousePosition = pointer / scale;
            try
            {
                if (viewer.Conversation != null)
                {
                    ConversationControls(viewer, viewer.Conversation, w + Width, h);
                    return;
                }
                if (e.type == EventType.MouseDown) { _entry = null; _field = -1; }
                Portrait(viewer, w, h);
                if (viewer.CheckOpen) CheckPortrait(viewer, w, h);
                else if (viewer.OptionsOpen) Options(viewer, w, h);
                else if (viewer.LibraryOpen) Library(viewer, w, h);
                else Properties(viewer, w, h);
            }
            finally
            {
                GUI.matrix = saved;
                if (pointing) e.mousePosition = pointer;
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

        private static readonly string[] Tools = { "Править форму", "Мои образы", "Пресеты", "Свет и мимика",
            "Детали", "Телосложение", "Стиль", "Движение", "Сходство" };
        private static readonly KeyCode[] Hotkeys = { KeyCode.F, KeyCode.L, KeyCode.V, KeyCode.P, KeyCode.J,
            KeyCode.B, KeyCode.G, KeyCode.K, KeyCode.N };
        private static readonly StudioPage[] Pages = { StudioPage.Face, StudioPage.Library, StudioPage.Options,
            StudioPage.Check, StudioPage.Details, StudioPage.Body, StudioPage.Clothes, StudioPage.Movement, StudioPage.Family };
        private bool _menu;

        private Rect Navigation(CharacterEditor viewer, float w)
        {
            bool compact = viewer.Zoom > 1.4f || w < 700;
            if (!compact) _menu = false;
            if (compact && Button(new Rect(22,78,144,36), _menu ? "Свернуть" : "Инструменты", Ink, Paper))
                _menu = !_menu;
            if (compact && !_menu) return new Rect(22,78,144,36);
            float top = compact ? 122 : 78;
            var bounds = new Rect(22, top,162, 9 * 41 + 12);
            Fill(bounds, new Color32(27,46,44,240), 12);
            for (int i = 0; i < Tools.Length; i++)
            {
                bool on = i == 0 ? viewer.Sculpting : viewer.Page == Pages[i];
                var row = new Rect(28, top + 6 + 41*i, 150, 39);
                bool over = row.Contains(Event.current.mousePosition);
                if (on || over) Fill(row, on ? Gold : Pine, 7);
                Text(new Rect(row.x + 10, row.y, 117, row.height), Tools[i], _small, on ? Ink : Paper);
                Text(new Rect(row.x + 121, row.y, 23, row.height), Hotkeys[i].ToString(), _hint, on ? Ink : Gold);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    if (on) viewer.Comparing = false;
                    if (!viewer.Comparing || viewer.CheckOpen) viewer.HandleKey(EventType.KeyDown, Hotkeys[i]);
                    _menu = false;
                }
            }
            return new Rect(22, 78, 162, bounds.yMax - 78);
        }

        private void PairControls(CharacterEditor viewer, float w, float h)
        {
            Fill(new Rect(w * .5f - 209, h - 78, 418, 58), Ink, 12);
            if (Button(new Rect(w * .5f - 201, h - 70, 127, 42), viewer.Smiling ? "Без улыбки" : "Улыбка",
                viewer.Smiling ? Gold : Ink, viewer.Smiling ? Ink : Paper)) viewer.Smiling = !viewer.Smiling;
            if (Button(new Rect(w * .5f - 68, h - 70, 127, 42), viewer.Speaking ? "Стоп    R" : "Голос    R",
                viewer.Speaking ? Gold : Pine, viewer.Speaking ? Ink : Paper)) viewer.ToggleSpeech();
            if (Button(new Rect(w * .5f + 65, h - 70, 136, 42), "Один в кадре", Ink, Paper))
                viewer.PreviewPair(false);
        }

        private void Portrait(CharacterEditor viewer, float w, float h)
        {
            var e = Event.current;
            Fill(new Rect(22, 22, 86 + viewer.options.Length * 47, 48), Ink, 12);
            Text(new Rect(40, 22, 70, 48), "Облик", _small, Paper);
            for (int i = 0; i < viewer.options.Length; i++)
            {
                bool active = i == viewer.Index;
                var card = new Rect(102 + 47 * i, 26, 40, 40);
                Fill(card, active ? Gold : card.Contains(e.mousePosition) ? Paper : Ink, 6);
                GUI.DrawTexture(new Rect(card.x + 3, card.y + 3, 34, 34), viewer.Portrait(i));
                if (GUI.Button(card, GUIContent.none, GUIStyle.none)) viewer.Select(i);
            }
            if (viewer.Comparing)
            {
                Fill(new Rect(w - 188, 22, 166, 48), Gold, 12);
                Text(new Rect(w - 188, 22, 166, 48), viewer.Variant != null ? viewer.VariantName : "Исходный облик", _button, Ink);
            }
            else if (viewer.CanConverse && !viewer.CheckOpen && Button(new Rect(w - 188, 22, 166, 48), "Разговор    T", Ink, Paper))
                viewer.StartConversation();
            if (viewer.PairActive)
            {
                PairControls(viewer, w, h);
                return;
            }
            float zoomY = viewer.CanConverse || viewer.Comparing ? 78 : 22;
            float zoomX = w - 188;
            Fill(new Rect(zoomX, zoomY, 166, 48), Ink, 12);
            if (Button(new Rect(zoomX + 6, zoomY + 6, 39, 36), "–", Pine, Paper)) viewer.Zoom -= .2f;
            if (Button(new Rect(zoomX + 47, zoomY + 6, 72, 36), Mathf.RoundToInt(viewer.Zoom * 100) + "%", Ink, Paper))
                viewer.Zoom = 1;
            if (Button(new Rect(zoomX + 121, zoomY + 6, 39, 36), "+", Pine, Paper)) viewer.Zoom += .2f;
            Rect navigation = Navigation(viewer, w);
            Rect quick = default;
            string? help = null;
            if (viewer.Sculpting && !viewer.Comparing && (uint)viewer.Group < PortraitFraming.Colors)
                quick = ShapeTools(viewer,zoomX,zoomY+56,out help);
            float x = w / 2 - 234, y = h - 98;
            if (viewer.WardrobeNotice.Length > 0 && !viewer.ClothesOpen)
            {
                Fill(new Rect(x+40,y-50,388,36), Ink, 9);
                Text(new Rect(x+40,y-50,388,36), viewer.WardrobeNotice, _hint, Paper);
            }
            Fill(new Rect(x, y, 468, 78), Ink, 14);
            bool front = Mathf.Abs(viewer.Yaw) < .1f;
            bool profile = Mathf.Abs(Mathf.Abs(viewer.Yaw) - 90) < .1f;
            if (Button(new Rect(x + 8, y + 8, 94, 36), "Анфас", front ? Pine : Ink, Paper)) viewer.Yaw = 0;
            if (Button(new Rect(x + 106, y + 8, 104, 36), "Профиль", profile ? Pine : Ink, Paper))
                viewer.Yaw = viewer.Yaw < 0 ? -90 : 90;
            if (viewer.CheckOpen)
            {
                if (Button(new Rect(x+214,y+8,122,36),viewer.PreviewPlaying ? "Пауза" : "Проиграть",Ink,Paper))
                    viewer.PlayReview();
                bool original=viewer.Comparing && viewer.Variant==null;
                if (Button(new Rect(x+340,y+8,120,36),original ? "Черновик" : "Исходный",original ? Gold : Ink,
                    original ? Ink : Paper)) viewer.ReviewOriginal();
            }
            else if (viewer.HairView)
            {
                if (Button(new Rect(x + 214, y + 8, 122, 36), "Затылок", Mathf.Abs(viewer.Yaw) > 179 ? Pine : Ink, Paper))
                    viewer.Yaw = 180;
            }
            else if (Button(new Rect(x + 214, y + 8, 122, 36), viewer.Smiling ? "Без улыбки" : "Улыбка",
                viewer.Smiling ? Gold : Ink, viewer.Smiling ? Ink : Paper)) viewer.Smiling = !viewer.Smiling;
            if (!viewer.CheckOpen && Button(new Rect(x + 340, y + 8, 120, 36), viewer.Live ? "Мимика вкл" : "Мимика выкл",
                viewer.Live ? Gold : Ink, viewer.Live ? Ink : Paper)) viewer.Live = !viewer.Live;

            var stage = new Rect(0, 76, w, h - 178);
            bool inside = stage.Contains(e.mousePosition) && !navigation.Contains(e.mousePosition) && !quick.Contains(e.mousePosition) &&
                !new Rect(zoomX, zoomY, 166, 48).Contains(e.mousePosition);
            var screen = new Vector2(e.mousePosition.x * Scale, Screen.height - e.mousePosition.y * Scale);
            int id = GUIUtility.GetControlID(FocusType.Passive, stage);
            _hover = inside && GUIUtility.hotControl == 0 ? viewer.FeatureAt(screen) : -1;
            bool drawing = viewer.Page == StudioPage.Face && viewer.Sculpting && !viewer.Comparing;
            bool sideView = FaceSculpt.ProfileView(viewer.Yaw);
            var across = drawing ? FaceSculpt.Target(viewer.Face, _hover, sideView, false) : null;
            var up = drawing ? FaceSculpt.Target(viewer.Face, _hover, sideView, true) : null;
            bool editable = across != null || up != null;
            string hint = MarksOpen(viewer) && _layerPage != 3 && !viewer.Comparing ?
                "Тяните метку на лице    ·    Shift точнее    ·    ПКМ поворачивает" :
                viewer.Sculpting ? ShapeHint(viewer, across, up) :
                _hover >= 0 ? Groups[_hover] + "    ·    Щелчок выбирает, двойной приближает" :
                "Тяните для поворота    ·    Колесо меняет масштаб";
            Text(new Rect(x, y + 46, 468, 26), help ?? hint, _hint, Paper);
            if (LayerGesture(viewer,e,id)) return;
            if (editable) DrawAxes(e.mousePosition, across != null, up != null);
            if (e.type == EventType.ScrollWheel && inside && GUIUtility.hotControl == 0)
            {
                viewer.Zoom -= Mathf.Clamp(e.delta.y * .05f, -.3f, .3f);
                e.Use();
            }
            if (e.type == EventType.MouseDown && (e.button == 0 || e.button == 1) && inside && GUIUtility.hotControl == 0)
            {
                _secondary = e.button == 1;
                if (editable && !_secondary)
                {
                    int side = screen.x < viewer.portraitCamera.WorldToScreenPoint(viewer.Avatar.Rig.CurrentEyes).x ? -1 : 1;
                    _sculpt = new FaceSculpt(viewer.Face, _hover, viewer.Yaw, side, viewer.Zoom);
                    viewer.LockedGroup = viewer.Group;
                }
                _press = e.mousePosition;
                _initialYaw = viewer.Yaw;
                _turning = false;
                _focus = e.clickCount >= 2;
                GUIUtility.hotControl = id;
                e.Use();
            }
            if (GUIUtility.hotControl != id) return;
            if (e.type == EventType.MouseDrag)
            {
                _turning |= (e.mousePosition - _press).sqrMagnitude > 16;
                if (_turning && _sculpt != null)
                {
                    if (_sculpt.Drag(e.mousePosition.x - _press.x, _press.y - e.mousePosition.y, e.shift))
                    {
                        var active = _sculpt.Trait!;
                        _selected = active.Id;
                        viewer.Group = active.Group;
                    }
                }
                else if (_turning) viewer.Yaw = viewer.Orbit(_initialYaw + (e.mousePosition.x - _press.x) * .36f);
                e.Use();
            }
            else if (e.type == EventType.MouseUp)
            {
                _sculpt?.Finish(false);
                _sculpt = null;
                viewer.LockedGroup = null;
                if (!viewer.HairView && !_secondary && !_turning && inside && (e.mousePosition - _press).sqrMagnitude <= 16)
                {
                    // Уже первый щелчок сдвигает увеличенный кадр к выбранной области.
                    if (viewer.CheckOpen && !viewer.ReviewFigure && viewer.ReviewReady)
                    {
                        int group=PortraitFraming.Hit(viewer.Avatar,viewer.portraitCamera,screen);
                        if ((uint)group<8) viewer.EditReviewFace(group);
                    }
                    else if (_focus && !viewer.Comparing && !viewer.DialoguePanel && viewer.Group == _pickedGroup &&
                        (e.mousePosition - _pickedAt).sqrMagnitude <= 36)
                        viewer.Zoom = Mathf.Max(viewer.Zoom, PortraitFraming.DetailZoom);
                    else
                    {
                        _pickedAt = e.mousePosition;
                        _pickedGroup = viewer.PickFeature(screen, _focus) ? viewer.Group : -1;
                    }
                }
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
            bool body = viewer.BodyOpen, clothes = viewer.ClothesOpen;
            bool details = viewer.DetailsOpen;
            if (!clothes) StopWardrobeInput();
            bool family = viewer.FamilyOpen, movement = viewer.MovementOpen;
            bool extra = details || body || clothes || family || movement;
            bool colors = !dialogue && !extra && viewer.Group == PortraitFraming.Colors;
            Text(new Rect(x, y + 15, 135, 22), "ВНЕШНОСТЬ", _small, Pine);
            bool active = GUI.enabled;
            var back = new Rect(x + 154, y + 10, 87, 30);
            var forward = new Rect(x + 247, y + 10, 91, 30);
            GUI.enabled = active && !viewer.Comparing && viewer.Face.CanUndo;
            if (Button(back, "Назад", Stone, GUI.enabled ? Pine : Muted)) viewer.Face.Undo();
            GUI.enabled = active && !viewer.Comparing && viewer.Face.CanRedo;
            if (Button(forward, "Вперёд", Stone, GUI.enabled ? Pine : Muted)) viewer.Face.Redo();
            GUI.enabled = active;
            bool shaping = viewer.Sculpting && !colors && !extra && !dialogue;
            Text(new Rect(x, y + 44, 225, 40), family ? "Сходство" : viewer.RestTools ? "Выражение" : movement ? "Движение" :
                body ? "Фигура" : clothes ? "Стиль" : details ? "Детали" : dialogue ? "Диалог" : colors ? "Палитра RGB" : shaping ? "Форма лица" : "Черты лица", _title, Ink);
            if (shaping)
            {
                GUI.enabled = active && !viewer.Comparing && !viewer.Fitting;
                if (Button(new Rect(x + 218, y + 45, 120, 38), "6 форм", Pine, Paper)) viewer.BrowseShapes();
                GUI.enabled = active;
            }
            else if (Button(new Rect(x + 218, y + 45, 120, 38), colors || extra ? "К лицу" : dialogue ? "К лицу   D" : "Диалог   D", Pine, Paper))
            {
                if (extra) { viewer.MovementOpen = viewer.FamilyOpen = viewer.BodyOpen = viewer.ClothesOpen = viewer.DetailsOpen = false; viewer.Group = 0; }
                else if (colors) viewer.Group = 0;
                else viewer.DialoguePanel = !dialogue;
            }
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !viewer.Comparing;
            if (dialogue) DialogueTab(viewer, x, y);
            else if (family) Family(viewer, x, y);
            else if (movement) Movement(viewer, x, y);
            else if (body) Body(viewer, x, y, bottom);
            else if (clothes) Clothes(viewer, x, y);
            else if (details) Details(viewer, x, y, bottom);
            else if (colors) Palette(viewer, x, y);
            else Traits(viewer, x, y, bottom);
            GUI.enabled = enabled;
            string tip = viewer.Comparing ? "Правки сохранены в черновике" :
                back.Contains(Event.current.mousePosition) ? "Ctrl + Z    Отменить правку внешности" :
                forward.Contains(Event.current.mousePosition) ? "Ctrl + Y    Повторить правку внешности" :
                dialogue ? "Мимика не меняет форму лица" :
                family ? "V    Закрепить группы черт" :
                movement ? "Настройки сохраняются вместе с образом" :
                clothes && _transferring ? "Esc    Закрыть предпросмотр без изменений" :
                EditingInner(viewer) ? "Щёлкните по числу или коду HEX для ввода" :
                clothes ? "G    Вернуться к лицу" :
                body ? "Повторный щелчок по шагу ставит паузу" :
                MarksOpen(viewer) && _layerPage == 0 ? "Выберите слой, затем рисунок" :
                colors || MarksOpen(viewer) && _layerPage == 2 ? (_field == 3 ? "Шесть цифр HEX    ·    Enter подтверждает" :
                _field >= 0 ? "Число от 0 до 255    ·    Enter подтверждает" :
                "Щёлкните по числу или коду HEX для ввода") :
                _entry != null ? "Введите от −100 до 100     Enter — готово" :
                MarksOpen(viewer) ? "Shift + щелчок по числу для точного ввода" :
                _selected != null ? "Стрелки   ·   Enter — число   ·   Клик — сброс" :
                "Нажмите на число для сброса одной черты";
            Text(new Rect(x, bottom - 173, 338, 23), tip, _hint, Muted);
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
            GUI.enabled = GUI.enabled && !viewer.Fitting && !(clothes && _transferring);
            if (Button(new Rect(x + 154, bottom - 65, 184, 44), "Применить", Pine, Paper)) Finish(viewer, true);
            GUI.enabled = enabled;
            if (Button(new Rect(x, bottom - 65, 144, 44), clothes && _transferring ? "Отменить всё" : "Отмена   Esc", Stone, Ink)) Finish(viewer, false);
        }

        private void Traits(CharacterEditor viewer, float x, float y, float bottom)
        {
            for (int i = 0; i < Groups.Length; i++)
            {
                var rect = new Rect(x + i % 3 * 115, y + 96 + i / 3 * 40, 108, 34);
                bool active = i == viewer.Group;
                if (Button(rect, Groups[i], active ? Pine : _hover == i ? Gold : Stone, active ? Paper : Ink))
                    viewer.Group = i;
            }
            float row = y + 224;
            float space = bottom - row - 174;
            int count = 0;
            foreach (var t in viewer.Face.Traits) if (t.Group == viewer.Group) count++;
            if (count == 0)
                Text(new Rect(x, row, 338, 36), "У этого облика нет параметров этой зоны", _hint, Muted);
            float pitch = space / Mathf.Max(5, count);
            foreach (var t in viewer.Face.Traits)
            {
                if (t.Group != viewer.Group) continue;
                Slider(viewer.Face, t, x, row, viewer.Comparing);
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
            string time = clip == null ? "А   И   У" : $"{viewer.SpeechPosition:F1} / {clip.length:F1} с";
            Text(new Rect(x + 185, y + 457, 153, 22), time, _hint, Muted);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled;
            if (Button(new Rect(x, y + 488, 338, 42), viewer.Speaking ? "Остановить    R" : clip == null ? "Голосовая проба    R" : "Произнести    R",
                viewer.Speaking ? Gold : Ink, viewer.Speaking ? Ink : Paper)) viewer.ToggleSpeech();
            GUI.enabled = enabled;
            Fill(new Rect(x, y + 538, 338, 4), Line, 2);
            if (clip != null && viewer.Speaking)
                Fill(new Rect(x, y + 538, 338 * Mathf.Clamp01(viewer.SpeechPosition / clip.length), 4), Pine, 2);
        }

        private void Slider(FaceProfile face, FaceProfile.Trait trait, float x, float y, bool original)
        {
            var d = trait.Draft;
            var e = Event.current;
            var track = new Rect(x, y + 25, 338, 28);
            int id = GUIUtility.GetControlID(FocusType.Passive, track);
            if (GUI.enabled && e.button == 0 && e.type == EventType.MouseDown && track.Contains(e.mousePosition))
            {
                _selected = trait.Id;
                face.BeginEdit();
                _pressX = e.mousePosition.x;
                _thumbStart = d.Value;
                _pairedStart = Mirror(face, trait)?.Value ?? 0;
                float centerX = x + 9 + 320 * Mathf.InverseLerp(d.Min, d.Max, _thumbStart);
                _grabbedThumb = Mathf.Abs(centerX - _pressX) <= 9;
                GUIUtility.hotControl = id;
            }
            if (GUI.enabled && GUIUtility.hotControl == id &&
                (e.type == EventType.MouseDown || e.type == EventType.MouseDrag || e.type == EventType.MouseUp))
            {
                // Захват за край ручки сохраняет смещение. Без сдвига значение остаётся точным.
                d.Value = _grabbedThumb
                    ? _thumbStart + (e.mousePosition.x - _pressX) * (d.Max - d.Min) / 320
                    : Mathf.Lerp(d.Min, d.Max, Mathf.InverseLerp(x + 9, x + 329, e.mousePosition.x));
                if (Mirror(face, trait) is FaceDraft other)
                    other.Value = _grabbedThumb && d.Value == _thumbStart ? _pairedStart : d.Value;
                if (e.type == EventType.MouseUp)
                {
                    GUIUtility.hotControl = 0;
                    face.EndEdit();
                }
                e.Use();
            }
            float value = original ? d.Original : d.Value;
            int amount = FaceSculpt.Amount(d, value);
            bool selected = _selected == trait.Id;
            Text(new Rect(x, y, 272, 24), trait.Label, _label, selected ? Pine : Ink);
            string number = selected && _entry != null ? _entry + "|" : amount.ToString("+0;-0;0");
            if (Button(new Rect(x + 282, y - 2, 56, 27), number, selected ? Gold : Stone, Pine))
            {
                _selected = trait.Id;
                if (e.shift) _entry = "";
                else
                {
                    face.BeginEdit();
                    d.Reset();
                    Mirror(face, trait)?.Reset();
                    face.EndEdit();
                }
            }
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
