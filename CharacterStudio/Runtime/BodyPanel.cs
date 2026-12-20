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
        internal bool FullFigure => ReviewFigure || GalleryFigure || MovementOpen && WalkPreview || BodyOpen || ClothesOpen && !StyleCloseup ||
            Page == StudioPage.Face && Group == PortraitFraming.Colors && FabricColor;
        private GameObject? _seat;
        private Material? _seatMaterial;
        private float _bodyTime;
        public bool WalkPaused { get; set; }

        public bool HairPhysics { get; set; } = true;
        public bool HairToolsOpen { get; set; }
        internal bool HairView => ClothesOpen && StyleCloseup && HairToolsOpen;
        internal float Orbit(float angle) => HairView ? Mathf.DeltaAngle(0, angle) : Mathf.Clamp(angle,-105,105);
        private float _windStrength, _windDirection = 90;
        public float WindStrength
        {
            get => _windStrength;
            set { if (float.IsFinite(value)) _windStrength = Mathf.Clamp01(value); }
        }
        public float WindDirection
        {
            get => _windDirection;
            set { if (float.IsFinite(value)) _windDirection = Mathf.Clamp(value, -180, 180); }
        }

        // Азимут относительно первого персонажа. Второй участник получает тот же мировой вектор.
        private Vector3 Airflow(Transform root) =>
            root.TransformDirection(Quaternion.Euler(0, WindDirection, 0) * Vector3.forward) * WindStrength;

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
            bool seated = full && ViewPose == StudioPose.Seat;
            if (_seat != null) _seat.SetActive(seated);
            if (!full) return;
            if (!CheckOpen && !Comparing && !WalkPaused)
                _bodyTime += dt;
            Avatar.Body.Apply(Variant ?? Face, Comparing && Variant == null, ViewPose, _bodyTime, CheckOpen ? ReviewCycle(PoseTime) : null);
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
            float offset = Avatar.Body.SeatDepth;
            Vector3 seat = Avatar.Hips.position - Vector3.up * offset + root.forward * .022f;
            _seat.transform.SetPositionAndRotation(seat, root.rotation);
            _seat.transform.localScale = new Vector3(1, Mathf.Max(.1f, (seat.y - Stage.y) / .465f), 1);
        }

        private void FrameBody(ref Vector3 target, ref float size)
        {
            float height = Mathf.Max(1.35f, Avatar.Head.position.y - Stage.y + .21f);
            if (ReviewFigure)
                height = ViewPose==StudioPose.Seat || ViewPose==StudioPose.Squat ? 1.65f : 2.03f;
            if (ViewPose == StudioPose.Reach) height += .34f;
            size = (height + .09f) / 1.4f / Zoom;
            target = Stage + Vector3.up * (height * .5f + .006f);
            if (ViewPose == StudioPose.Seat) target += Avatar.Root.forward * .13f;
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

        private static readonly string[] PieceNames = { "Верх", "Низ", "Обувь", "Браслет", "Слой" };
        private static Rect PieceRect(float x, float y, int i) =>
            new Rect(x + (i == 4 ? 279 : i * 65), y, i == 3 ? 78 : 59, 34);

        private static readonly string[] PieceIds = { "top", "bottom", "shoes", "wrist", "inner" };
        private static readonly string[] Bands = { "Без браслета", "Узкий", "Широкий" };

        private static readonly string[] Zones = { "Все", "Чёлка", "Бока", "Затылок" };
        private static readonly string[] LengthIds = { "hairLength", "frontLength", "sideLength", "backLength" };
        private int _zone;

        private static readonly string[] HairPages = { "Длина", "Завивка", "Окраска" };
        private static readonly string[] Waves = { "Прямые", "Волна", "Локоны" };
        private int _hairPage;

        private void HairTools(CharacterEditor v, float x, float y)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !v.Comparing && !v.Fitting;
            for (int i = 0; i < HairPages.Length; i++)
            {
                if (!Button(new Rect(x+115*i,y+144,108,32), HairPages[i], i == _hairPage ? Pine : Stone,
                    i == _hairPage ? Paper : Ink)) continue;
                v.Face.EndEdit();
                _hairPage = i;
                _selected = _entry = null;
            }

            var face = v.Face;
            void Bar(string key, int top)
            {
                foreach (var t in face.All)
                    if (t.Id == key) { Slider(face,t,x,y+top,v.Comparing); return; }
            }
            if (_hairPage == 1)
            {
                bool supported = v.Avatar.CanCurl;
                GUI.enabled &= supported;
                for (int i=0; i<3; i++)
                {
                    float strength = i == 0 ? 0 : i == 1 ? .57f : .91f;
                    float frequency = i == 0 ? .5f : i == 1 ? .18f : .83f;
                    bool on = supported && face.Read("curlStrength") == strength &&
                        (i == 0 || face.Read("curlCycles") == frequency);
                    if (Button(new Rect(x+115*i,y+188,108,32), Waves[i], on ? Gold : Stone, Ink))
                        StudioSettings.SetCurl(face,strength,frequency);
                }
                if (supported)
                {
                    Bar("curlStrength",234);
                    Bar("curlCycles",296);
                    Text(new Rect(x,y+352,338,34), "Короткие пряди сохраняют форму", _hint, Muted);
                }
                else
                {
                    GUI.enabled = enabled;
                    Text(new Rect(x,y+248,338,34), "У этой стрижки слишком короткие пряди", _hint, Ink);
                    Text(new Rect(x,y+287,338,34), "Выберите более длинную причёску", _hint, Pine);
                }
            }
            else if (_hairPage == 2)
            {
                Bar("rootEnd",190);
                Bar("tipStart",250);
                Text(new Rect(x,y+305,338,24), "ПОВТОРЯТЬ ЦВЕТ ВОЛОС", _small, Pine);
                void Link(string id, string label, int left)
                {
                    bool linked = face.Read(id) > .5f;
                    if (!Button(new Rect(x+left,y+334,162,36), label + (linked ? "  вкл" : "  выкл"), linked ? Gold : Stone, Ink)) return;
                    face.BeginEdit();
                    face.Control(id).Value = linked ? 0 : 1;
                    face.EndEdit();
                }
                Link("linkBrows","Брови",0);
                if (face.Has("beard")) Link("linkBeard","Борода",174);
            }
            else HairLength(v,x,y);
            GUI.enabled = enabled;
        }

        private void HairLength(CharacterEditor v, float x, float y)
        {
            for (int i = 0; i < Zones.Length; i++)
            {
                if (Button(new Rect(x+86*i,y+187,80,30), Zones[i], _zone == i ? Gold : Stone, Ink))
                {
                    _zone = i;
                    _entry = null;
                    _selected = LengthIds[i];
                }
            }
            foreach (var t in v.Face.All)
                if (t.Id == LengthIds[_zone]) Slider(v.Face, t, x, y+225, v.Comparing);

            float WindSlider(string title, float top, float ratio)
            {
                if (Drag(new Rect(x, top+23,338,28), out var p))
                    ratio = Mathf.InverseLerp(x+9, x+329, p.x);
                Text(new Rect(x,top,338,24),title,_label,GUI.enabled ? Ink : Muted);
                Fill(new Rect(x+9,top+36,320,4), Line, 2);
                Fill(new Rect(x+9,top+36,320*ratio,4), GUI.enabled ? Pine : Muted, 2);
                Fill(new Rect(x+320*ratio,top+29,18,18),GUI.enabled ? Pine : Muted,9);
                Fill(new Rect(x+5+320*ratio,top+34,8,8),Paper,4);
                return ratio;
            }

            GUI.enabled &= v.HairPhysics;
            if (Button(new Rect(x+245,y+280,93,26), "Штиль", Stone, Ink)) v.WindStrength = 0;
            v.WindStrength = WindSlider($"Ветер   {Mathf.RoundToInt(v.WindStrength*100)} %", y+281, v.WindStrength);
            float a = v.WindDirection;
            string to = Mathf.Abs(a) < 45 ? "вперёд" : Mathf.Abs(a) > 135 ? "назад" : a > 0 ? "вправо" : "влево";
            v.WindDirection = Mathf.Lerp(-180,180,WindSlider($"Куда дует   {to}   {a:+0;-0;0}°", y+335, (a+180)/360));
        }

        private void Clothes(CharacterEditor v, float x, float y)
        {
            for (int i = 0; i < Filters.Length; i++)
            {
                bool on = v.StyleTab == i;
                if (Button(new Rect(x + 115*i, y+96,108,35), Filters[i], on ? Pine : Stone, on ? Paper : Ink))
                {
                    StopWardrobeInput();
                    v.StyleTab = i;
                    v.HairToolsOpen = false;
                    v.Zoom = 1;
                }
            }
            var face = v.Face;
            void Row(string id, string label, int count, float top)
            {
                Text(new Rect(x, y+top, 338, 23), label, _small, Pine);
                int columns = count > 6 || count == 4 ? 4 : 3;
                float width = 344f / columns;
                int selected = Outfit.Index(face,id);
                if (v.OriginalItem(id,selected)) selected = 0;
                int cell = 0;
                for (int i = 0; i < count; i++)
                {
                    string? name = id == "wrist" ? Bands[i] : i == 0 ? "База" : v.Item(id, i)?.label;
                    if (name == null || i != 0 && v.OriginalItem(id,i)) continue;
                    bool on = selected == i;
                    var rect = new Rect(x+cell%columns*width,y+top+29+cell/columns*42,width-6,36);
                    if (Button(rect,name,on ? Gold : Stone,Ink) && !on) Outfit.Pick(face,id,i);
                    cell++;
                }
            }
            if (v.StyleTab == 2)
            {
                if (v.HairToolsOpen) HairTools(v, x, y);
                else
                {
                    Row("hairStyle", "ПРИЧЁСКА", 9, 151);
                    if (face.Has("beard")) Row("beard", "БОРОДА", 6, 309);
                    else Text(new Rect(x,y+324,338,34), "Борода доступна на четвёртой основе", _hint, Muted);
                }
                bool interactive = GUI.enabled;
                GUI.enabled = interactive && !v.Comparing && !v.Fitting;
                if (Button(new Rect(x,y+395,163,38), v.TurningHead ? "Повторить" : "Поворот головы", Stone, Ink))
                    v.PreviewHairTurn();
                if (Button(new Rect(x+173,y+395,165,38), v.HairPhysics ? "Физика вкл" : "Физика выкл",
                    v.HairPhysics ? Gold : Stone, Ink)) v.HairPhysics = !v.HairPhysics;
                GUI.enabled = interactive;
            }
            else if (v.StyleTab==0)
            {
                OutfitGallery(v,x,y);
                if (_transferring) return;
            }
            else
            {
                if (EditingInner(v))
                {
                    if (Button(new Rect(x,y+143,338,34),"К предметам",Stone,Ink)) _innerPalette=false;
                    ColorPicker(face,x,y,PortraitPalette.Unpack(InnerColor(face)),-2);
                    return;
                }
                _innerPalette=false;
                PoseButtons(v, x, y+141);
                for (int i=0; i<PieceNames.Length; ++i)
                    if (Button(PieceRect(x, y+190, i), PieceNames[i], _part == i ? Pine : Stone,
                        _part == i ? Paper : Ink)) _part = i;
                string id = PieceIds[_part];
                if (id=="inner" && (v.Item("inner",1)==null || Outfit.Index(face,"top")!=2))
                    Text(new Rect(x,y+242,338,60),v.Item("inner",1)==null ?
                        "Для этой основы нет второго топа" : "Выберите открытое худи во вкладке «Верх»",_hint,Muted);
                else if (id == "wrist" && Outfit.Index(face,"top") >= 2)
                    Text(new Rect(x,y+248,338,46), "Длинные рукава закрывают запястье", _hint, Muted);
                else
                {
                    Row(id, id=="inner" ? "ПОД ХУДИ" : "ПОДХОДИТ К ЭТОМУ ОБЛИКУ", id=="inner" ? 2 : _part < 2 ? 4 : 3, 244);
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
            if (v.StyleTab == 2 && Button(new Rect(x,y+445,163,41),
                v.HairToolsOpen ? "К причёскам" : "Пряди и ветер", Pine, Paper))
            {
                v.HairToolsOpen = !v.HairToolsOpen;
                _hairPage = 0;
                _selected = v.HairToolsOpen ? LengthIds[_zone] : null;
                _entry = null;
            }
            if (v.StyleTab==1 && PieceIds[_part]=="inner")
            {
                if (Outfit.Index(face,"inner")==1 && Button(new Rect(x,y+445,338,41),"Цвет топа",Pine,Paper))
                    _innerPalette=true;
                return;
            }
            var colorButton = v.StyleTab == 2 ? new Rect(x+173,y+445,165,41) : new Rect(x,y+445,338,41);
            if (Button(colorButton, v.StyleTab == 2 ? "Цвет волос" : "Цвет одежды", Pine, Paper))
            {
                v.ClothesOpen = false;
                v.Group = PortraitFraming.Colors;
                _family = v.StyleTab == 2 ? 1 : 3;
                _target = Targets[_family][v.StyleTab == 1 ? _part : 0];
                v.FabricColor = _family == 3;
            }
            string notice = v.WardrobeNotice;
            if (notice.Length == 0 && v.HairView && _hairPage == 2) notice = "L   ·   Взять окраску из образа";
            Text(new Rect(x,y+496,338,35), notice, _hint, Muted);
        }
    }
}
