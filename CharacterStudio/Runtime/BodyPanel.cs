#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        public bool BodyOpen { get => Page == StudioPage.Body; set => SetPage(StudioPage.Body, value); }
        public bool ClothesOpen { get => Page == StudioPage.Clothes; set => SetPage(StudioPage.Clothes, value); }
        public int BodyGroup { get; set; } = StudioSettings.Frame;
        public StudioPose Pose { get; set; }
        internal int StyleTab { get; set; }
        public bool StyleCloseup
        {
            get => StyleTab == 2;
            set => StyleTab = value ? 2 : 0;
        }
        internal bool FabricColor { get; set; }
        internal bool FullFigure => MovementOpen && WalkPreview || BodyOpen || ClothesOpen && !StyleCloseup ||
            Page == StudioPage.Face && Group == PortraitFraming.Colors && FabricColor;
        private GameObject? _seat;
        private Material? _seatMaterial;
        private float _bodyTime;
        public bool WalkPaused { get; set; }

        public bool HairPhysics { get; set; } = true;
        public bool TurningHead => _turnTime >= 0;
        private float _turnTime = -1;
        private FaceMotion _turnStart;
        private bool _resetHair;

        public void PreviewHairTurn()
        {
            if (!Editing || !ClothesOpen || !StyleCloseup || Fitting || Comparing) return;
            _turnStart = CurrentMotion;
            _turnTime = 0;
        }

        private FaceMotion TurnForHair(FaceMotion pose, float dt)
        {
            if (!TurningHead) return pose;
            if (!Editing || !ClothesOpen || !StyleCloseup || Comparing || Fitting || _turnTime >= 1.65f)
            {
                _turnTime = -1;
                return pose;
            }
            float t = _turnTime;
            _turnTime += dt;
            // Быстрый поворот, пауза, смена направления и спокойное возвращение.
            float ease = Mathf.SmoothStep(0, 1, t/.24f);
            float cross = Mathf.SmoothStep(0, 1, (t-.45f)/.32f);
            float back = Mathf.SmoothStep(0, 1, (t-1.08f)/.40f);
            float yaw = ease - 2*cross + back;
            // Повтор начинается с текущего положения. В конце подхватываем живую позу.
            float from = 1-ease;
            return new FaceMotion(pose.Blink, _turnStart.Yaw*from + 14*yaw + pose.Yaw*back,
                pose.Pitch, pose.Brow, pose.Warmth,
                _turnStart.Turn*from + 10*yaw + pose.Turn*back,
                _turnStart.Tilt*from + 4*yaw + pose.Tilt*back,
                _turnStart.Nod*from + 2.5f*Mathf.Abs(yaw) + pose.Nod*back);
        }

        private void BodyPreview(float dt)
        {
            bool full = Editing && FullFigure;
            bool seated = full && Pose == StudioPose.Seat;
            if (_seat != null) _seat.SetActive(seated);
            if (!full) return;
            if (!Comparing && !WalkPaused)
                _bodyTime += dt;
            Avatar.Body.Apply(Variant ?? Face, Comparing && Variant == null, Pose, _bodyTime);
            if (!seated) return;
            if (_seat == null)
            {
                _seatMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color32(72,92,88,255) };
                _seat = new GameObject("Studio seat");
                _seat.transform.SetParent(transform, false);
                void Support(Vector3 p, Vector3 s)
                {
                    var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(part.GetComponent<Collider>());
                    part.transform.SetParent(_seat.transform, false);
                    part.transform.localPosition = p;
                    part.transform.localScale = s;
                    part.GetComponent<Renderer>().sharedMaterial = _seatMaterial;
                }
                Support(new Vector3(0, -.025f, 0), new Vector3(.51f,.05f,.43f));
                for (int i = 0; i < 4; i++)
                    Support(new Vector3(i % 2 == 0 ? -.215f : .215f, -.24f, i < 2 ? -.18f : .18f),
                        new Vector3(.037f,.45f,.037f));
            }
            var root = Avatar.Root;
            float offset = Face.Has("beard") ? .132f : .104f;
            Vector3 seat = Avatar.Hips.position - Vector3.up * offset + root.forward * .022f;
            _seat.transform.SetPositionAndRotation(seat, root.rotation);
            _seat.transform.localScale = new Vector3(1, Mathf.Max(.1f, (seat.y - Stage.y) / .465f), 1);
        }

        private void FrameBody(ref Vector3 target, ref float size)
        {
            float height = Mathf.Max(1.35f, Avatar.Head.position.y - Stage.y + .21f);
            if (Pose == StudioPose.Reach) height += .34f;
            size = (height + .09f) / 1.4f / Zoom;
            target = Stage + Vector3.up * (height * .5f + .006f);
            if (Pose == StudioPose.Seat) target += Avatar.Root.forward * .13f;
        }
    }

    internal sealed partial class FacePanel
    {
        private static readonly string[] BodyPoses = { "Покой", "Шаг", "Присед", "Сесть", "Руки" };
        private static readonly string[] Builds = { "Пропорции", "Объём", "Конечности" };
        private static readonly string[] Filters = { "Комплект", "Предметы", "Причёска" };
        private static readonly string[] Occasions = { "Базовый", "Спорт", "Прогулка" };
        private int _part;
        private FaceProfile? _clipboard;
        private string _copiedModel = "", _piece = "";

        private void PoseButtons(CharacterEditor viewer, float x, float y)
        {
            for (int i = 0; i < BodyPoses.Length; i++)
            {
                bool on = viewer.Pose == (StudioPose)i;
                if (Button(new Rect(x + i * 69, y, 62, 33),
                    on && i == 1 && viewer.WalkPaused ? "Далее" : BodyPoses[i], on ? Pine : Stone, on ? Paper : Ink))
                {
                    viewer.WalkPaused = on && i == 1 && !viewer.WalkPaused;
                    viewer.Pose = (StudioPose)i;
                }
            }
        }

        private void Body(CharacterEditor viewer, float x, float y, float bottom)
        {
            PoseButtons(viewer, x, y + 97);
            for (int i = 0; i < Builds.Length; i++)
            {
                int group = StudioSettings.Frame + i;
                bool on = group == viewer.BodyGroup;
                if (Button(new Rect(x + i * 115, y + 139,108,36), Builds[i], on ? Gold : Stone, Ink))
                {
                    viewer.BodyGroup = group;
                    _selected = null;
                }
            }
            float row = y + 192;
            float spacing = Mathf.Min(70, (bottom - row - 174) / 6f);
            foreach (var t in viewer.Face.All)
            {
                if (t.Group != viewer.BodyGroup) continue;
                Slider(viewer.Face, t, x, row, viewer.Comparing);
                row += spacing;
            }
        }

        private static readonly string[] PieceNames = { "Верх", "Низ", "Обувь", "Запястье" };
        private static readonly string[] PieceIds = { "top", "bottom", "shoes", "wrist" };
        private static readonly string[] Bands = { "Без браслета", "Узкий", "Широкий" };

        private void Clothes(CharacterEditor v, float x, float y)
        {
            for (int i = 0; i < Filters.Length; i++)
            {
                bool on = v.StyleTab == i;
                if (Button(new Rect(x + 115*i, y+96,108,35), Filters[i], on ? Pine : Stone, on ? Paper : Ink))
                {
                    v.StyleTab = i;
                    v.Zoom = 1;
                }
            }
            var face = v.Face;
            void Row(string id, string label, int count, float top)
            {
                Text(new Rect(x, y+top, 338, 23), label, _small, Pine);
                float width = 344f / Mathf.Min(3, count);
                for (int i = 0; i < count; i++)
                {
                    string? name = id == "wrist" ? Bands[i] : i == 0 ? "Исходный" : v.Item(id, i)?.label;
                    if (name == null) continue;
                    bool on = Outfit.Index(face, id) == i;
                    if (Button(new Rect(x+i%3*width, y+top+29+i/3*42, width-6,36), name, on ? Gold : Stone, Ink))
                        Outfit.Pick(face, id, i);
                }
            }
            if (v.StyleTab == 2)
            {
                Row("hairStyle", "ПРИЧЁСКА", 5, 151);
                if (face.Has("beard")) Row("beard", "БОРОДА", 4, 277);
                else Text(new Rect(x,y+301,338,34), "Борода доступна на четвёртой основе", _hint, Muted);
                bool interactive = GUI.enabled;
                GUI.enabled = interactive && !v.Comparing && !v.Fitting;
                if (Button(new Rect(x,y+395,163,38), v.TurningHead ? "Повторить" : "Поворот головы", Stone, Ink))
                    v.PreviewHairTurn();
                if (Button(new Rect(x+173,y+395,165,38), v.HairPhysics ? "Физика вкл" : "Физика выкл",
                    v.HairPhysics ? Gold : Stone, Ink)) v.HairPhysics = !v.HairPhysics;
                GUI.enabled = interactive;
            }
            else
            {
                PoseButtons(v, x, y+141);
                if (v.StyleTab == 0)
                {
                    Text(new Rect(x, y+202,338,25), "ВЫБРАТЬ КОМПЛЕКТ", _small, Pine);
                    for (int i = 0; i < Occasions.Length; i++)
                    {
                        bool enabled = GUI.enabled;
                        GUI.enabled = enabled && v.CanWear(i);
                        if (Button(new Rect(x, y+239+i*50,338,42), Occasions[i], Stone, GUI.enabled ? Ink : Muted))
                            Outfit.Set(face, i);
                        GUI.enabled = enabled;
                    }
                    Text(new Rect(x, y+401,338,26), "Предметы можно заменить по одному", _hint, Muted);
                }
                else
                {
                    for (int i = 0; i < 4; i++)
                        if (Button(new Rect(x+i*86,y+190,80,34), PieceNames[i], _part == i ? Pine : Stone,
                            _part == i ? Paper : Ink)) _part = i;
                    string id = PieceIds[_part];
                    if (id == "wrist" && Outfit.Index(face,"top") == 2)
                        Text(new Rect(x,y+248,338,46), "Длинные рукава закрывают запястье", _hint, Muted);
                    else
                    {
                        Row(id, "ПОДХОДИТ К ЭТОМУ ОБЛИКУ", _part == 2 ? 2 : 3, 244);
                        if (Button(new Rect(x,y+343,164,37), "Копировать", Stone, Ink))
                        {
                            _clipboard = v.Avatar.Profile(v.options[v.Index]);
                            StudioLook.Capture(face, v.ModelId, "Copy").Apply(_clipboard,v.ModelId);
                            _copiedModel = v.ModelId;
                            _piece = id;
                        }
                        bool enabled = GUI.enabled;
                        GUI.enabled = enabled && _clipboard != null && _piece == id && _copiedModel == v.ModelId;
                        if (Button(new Rect(x+174,y+343,164,37), "Вставить с RGB", Stone, GUI.enabled ? Ink : Muted))
                            Outfit.Transfer(_clipboard!,face,id);
                        GUI.enabled = enabled;
                    }
                    Text(new Rect(x,y+396,338,26), "Скопируйте вещь и смените комплект", _hint, Muted);
                }
            }
            if (Button(new Rect(x,y+445,338,41), v.StyleTab == 2 ? "Цвет волос" : "Цвет одежды", Pine, Paper))
            {
                v.ClothesOpen = false;
                v.Group = PortraitFraming.Colors;
                _family = v.StyleTab == 2 ? 1 : 3;
                _target = Targets[_family][v.StyleTab == 1 ? _part : 0];
                v.FabricColor = _family == 3;
            }
            Text(new Rect(x,y+496,338,35), v.WardrobeNotice, _hint, Muted);
        }
    }
}
