#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        private FaceVariation[] _variations = null!;
        private Texture2D[] _portraits = null!;
        public bool OptionsOpen { get => Page == StudioPage.Options; set => SetPage(StudioPage.Options, value); }
        public FaceVariation Variation => _variations[Index];
        public Texture2D Portrait(int index) => _portraits[index];

        private void CreatePortraits()
        {
            if (wardrobe.Length == 0) Section = PresetSection.Portrait;
            _variations = new FaceVariation[options.Length];
            _portraits = new Texture2D[options.Length];
            var preview = new GameObject("Studio contact sheet").AddComponent<Camera>();
            preview.enabled = false;
            preview.orthographic = true;
            preview.orthographicSize = .144f;
            preview.clearFlags = CameraClearFlags.SolidColor;
            preview.backgroundColor = new Color(.65f, .72f, .69f);
            preview.nearClipPlane = .05f;
            preview.farClipPlane = 3;
            var target = RenderTexture.GetTemporary(128, 128, 24);
            var prior = RenderTexture.active;
            preview.targetTexture = target;
            _light.enabled = true;
            try
            {
                for (int i = 0; i < options.Length; i++)
                {
                    _variations[i] = new FaceVariation();
                    var avatar = _people[i];
                    avatar.Show(true);
                    avatar.Apply(options[i], _faces[i], true);
                    avatar.Root.SetPositionAndRotation(Stage, Quaternion.Euler(0, 145, 0));
                    avatar.Rig.Restore();
                    var center = avatar.Head.position + Vector3.up * .05f;
                    var angle = Quaternion.Euler(0, -35, 0);
                    _light.transform.position = center + avatar.Root.rotation * new Vector3(.35f, .4f, 1.15f);
                    preview.transform.SetPositionAndRotation(center - angle * Vector3.forward, angle);
                    preview.Render();
                    RenderTexture.active = target;
                    var image = new Texture2D(128, 128, TextureFormat.RGB24, true);
                    image.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                    image.Apply(true, true);
                    _portraits[i] = image;
                    avatar.Show(false);
                }
            }
            finally
            {
                _light.enabled = false;
                RenderTexture.active = prior;
                preview.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Destroy(preview.gameObject);
            }
        }

        public PresetSection Section { get; private set; }
        public int PresetPage { get; private set; }
        private int _chosen = -1;
        private int _revision;
        private bool _pinSheet;
        internal bool PinSheet { get => _pinSheet; set => _pinSheet = value; }
        internal float PresetStrength { get; private set; } = 1;
        public int SelectedPreset => _revision == Face.Revision ? _chosen : -1;
        internal bool FigureSection => Section == PresetSection.Body || Section == PresetSection.Clothes ||
            Section == PresetSection.Motion;
        internal bool OutfitView { get; set; }
        internal bool GalleryFigure => OptionsOpen && (FigureSection || Section == PresetSection.Look && OutfitView);
        internal StudioPose ViewPose => ReviewFigure ? ReviewBody : !GalleryFigure ? Pose :
            Section == PresetSection.Motion ? StudioPose.Walk : StudioPose.Standing;

        private void ResetPresetChoice()
        {
            _chosen = -1;
            PresetStrength = 1;
            _pinSheet = false;
        }

        internal void BrowseShapes()
        {
            if (Comparing || Fitting || (uint)Group >= 8) return;
            var section = PresetSection.Jaw + Group;
            OptionsOpen = true;
            BrowsePresets(section);
        }

        public void BrowsePresets(PresetSection section, int page = 0)
        {
            if (!OptionsOpen || Comparing || (uint)page >= (StudioPresets.Count(section)+PageSize-1)/PageSize ||
                section == PresetSection.Beard && !Face.Has("beard")) return;
            Face.EndEdit();
            Section = section;
            PresetPage = page;
            OutfitView = false;
            ResetPresetChoice();
            ClearCards();
            Zoom = 1;
            Yaw = section == PresetSection.Ears ? 88 : section == PresetSection.Nose ? 37 :
                section == PresetSection.Motion ? 47 : section == PresetSection.Forehead ? 43 : 0;
        }

        private bool SupportsItem(string slot, int n) => Item(slot,n) != null;
        internal bool CanPickPreset(int index) =>
            StudioPresets.Available(Face,Variation,Section,index,SupportsItem);

        public bool PickPreset(int index)
        {
            if (!Editing || !OptionsOpen || Conversation != null || Comparing || Fitting ||
                !CanPickPreset(index) || !StudioPresets.Apply(Face,Variation,Section,index)) return false;
            _chosen = index;
            _revision = Face.Revision;
            PresetStrength = 1;
            if (Section >= PresetSection.Jaw && Section <= PresetSection.Ears)
                Group = (int)Section - (int)PresetSection.Jaw;
            return true;
        }

        private float _strengthBeforeDrag;
        internal void CancelAdjustment()
        {
            if (Face.CancelEdit() && OptionsOpen) PresetStrength = _strengthBeforeDrag;
        }

        internal void AdjustPreset(float value, bool release)
        {
            if (SelectedPreset < 0 || !StudioPresets.Adjustable(Section) || !float.IsFinite(value)) return;
            if (!Face.HasActiveEdit) _strengthBeforeDrag = PresetStrength;
            Face.BeginEdit();
            PresetStrength = Mathf.Clamp01(value);
            StudioPresets.Write(Face,Variation,Section,_chosen,PresetStrength);
            if (!release) return;
            Face.EndEdit();
            _revision = Face.Revision;
        }

        internal void DetailPreset()
        {
            OptionsOpen = false;
            Zoom = 1;
            switch (Section)
            {
                case PresetSection.Body:
                    BodyOpen = true;
                    BodyGroup = StudioSettings.Build;
                    break;
                case PresetSection.Motion:
                    MovementOpen = true;
                    WalkPreview = true;
                    break;
                case PresetSection.Clothes: case PresetSection.Cut: case PresetSection.Beard:
                    ClothesOpen = true;
                    StyleTab = Section == PresetSection.Clothes ? 1 : 2;
                    HairToolsOpen = Section == PresetSection.Cut;
                    break;
                case PresetSection.Skin: case PresetSection.Iris: case PresetSection.Makeup:
                case PresetSection.Marks: case PresetSection.Brows: case PresetSection.Dye:
                    DetailsOpen = true;
                    DetailGroup = Section switch
                    {
                        PresetSection.Skin => StudioSettings.Skin,
                        PresetSection.Iris => StudioSettings.Iris,
                        PresetSection.Makeup => StudioSettings.Makeup,
                        PresetSection.Marks => StudioSettings.Marks,
                        _ => StudioSettings.Hair
                    };
                    break;
                default:
                    Sculpting = Section >= PresetSection.Jaw && Section <= PresetSection.Ears;
                    Group = Sculpting ? (int)Section - (int)PresetSection.Jaw : 0;
                    break;
            }
        }
    }

    internal sealed partial class FacePanel
    {
        private static readonly string[] Families = { "Образы", "Черты", "Детали", "Стиль" };
        private static readonly int[] FamilyStarts = { 0, 4, 12, 17, 21 };
        private static readonly string[] Sections =
        {
            "Готовые", "Лица", "Фигура", "Движение",
            "Овал", "Подбородок", "Скулы", "Глаза", "Нос", "Губы", "Лоб", "Уши",
            "Брови", "Кожа", "Радужка", "Макияж", "Метки",
            "Укладка", "Окраска", "Борода", "Одежда"
        };
        private static readonly string[] PinLabels =
        {
            "Овал", "Подбородок", "Скулы", "Глаза", "Нос", "Губы", "Лоб", "Уши", "Цвета",
            "Кожа", "Макияж", "Метки", "Волосы", "Борода", "Фигура", "Одежда", "Движение", "Зрелость"
        };

        private void Options(CharacterEditor v, float start, float height)
        {
            float x = start + 26, y = Mathf.Max(0, (height-728)*.5f);
            Fill(new Rect(start,0,Width,height),Paper);
            bool active = GUI.enabled;
            bool edit = active && !v.Comparing && !v.Fitting;
            int locks = 0;
            for (int i = 0; i < PinLabels.Length; i++) if (v.Variation.Locked(i)) locks++;
            Text(new Rect(x,y+11,164,39),"Пресеты",_title,Ink);
            GUI.enabled = edit;
            if (Button(new Rect(x+151,y+13,111,34),v.PinSheet ? "К выбору" :
                locks == 0 ? "Закрепить" : $"Закреплено {locks}",locks > 0 || v.PinSheet ? Gold : Stone,Ink))
                v.PinSheet = !v.PinSheet;
            if (Button(new Rect(x+269,y+13,69,34),"К лицу",Pine,Paper)) v.OptionsOpen = false;

            if (v.PinSheet)
            {
                Text(new Rect(x,y+85,338,24),"СОХРАНИТЬ БЕЗ ИЗМЕНЕНИЙ",_small,Pine);
                for (int i = 0; i < PinLabels.Length; i++)
                {
                    bool pinned = v.Variation.Locked(i);
                    GUI.enabled = edit && (i != 13 || v.Face.Has("beard"));
                    var r = new Rect(x + i%3*115,y+126+i/3*48,108,40);
                    if (Button(r,PinLabels[i],pinned ? Gold : Stone,GUI.enabled ? Ink : Muted))
                        v.Variation.Toggle(i);
                }
                GUI.enabled = edit;
                Text(new Rect(x,y+434,338,26),"Цвета защищают все каналы RGB",_hint,Muted);
                Text(new Rect(x,y+462,338,26),"Закрепления действуют для этого облика",_hint,Muted);
                if (Button(new Rect(x,y+503,338,38),"Вернуться к пресетам",Pine,Paper)) v.PinSheet = false;
            }
            else
            {
                int group = 0;
                while (FamilyStarts[group+1] <= (int)v.Section) group++;
                for (int i = 0; i < Families.Length; i++)
                    if (Button(new Rect(x+i*86,y+64,80,34),Families[i],i == group ? Pine : Stone,
                        i == group ? Paper : Ink)) v.BrowsePresets((PresetSection)FamilyStarts[i]);
                for (int i = FamilyStarts[group]; i < FamilyStarts[group+1]; i++)
                {
                    var section = (PresetSection)i;
                    int j = i-FamilyStarts[group];
                    GUI.enabled = edit && (section != PresetSection.Beard || v.Face.Has("beard"));
                    var cell = new Rect(x+86*(j%4),y+105+36*(j/4),80,31);
                    Fill(cell,section == v.Section ? Gold : Stone,7);
                    Text(cell,Sections[i],_hint,GUI.enabled ? Ink : Muted);
                    if (GUI.Button(cell,GUIContent.none,GUIStyle.none)) v.BrowsePresets(section);
                }
                int count = StudioPresets.Count(v.Section);
                int page = v.PresetPage;
                int pages = (count+5)/6;
                if (FamilyStarts[group+1]-FamilyStarts[group] <= 4)
                {
                    string hint = v.Section == PresetSection.Look ? "Лицо, фигура, стиль и движение" :
                        v.Section == PresetSection.Cut ? "Длина всей причёски и отдельных зон" :
                        v.Section == PresetSection.Motion ? "Походка, темп реакции и голос" :
                        v.Section == PresetSection.Clothes ? "Верх, низ, обувь и аксессуары" :
                        v.Section == PresetSection.Portrait ? "Только форма лица" : "Выберите вариант на модели";
                    Text(new Rect(x,y+141,338,25),hint,_hint,Muted);
                }
                Text(new Rect(x,y+179,182,32),$"{Sections[(int)v.Section].ToUpperInvariant()}   ·   {count}",_small,Pine);
                if (pages > 1)
                {
                    GUI.enabled = edit;
                    if (Button(new Rect(x+191,y+179,41,31),"<",Stone,Ink))
                        v.BrowsePresets(v.Section,(page+pages-1)%pages);
                    Text(new Rect(x+232,y+179,65,31),$"{page+1} / {pages}",_button,Ink);
                    if (Button(new Rect(x+297,y+179,41,31),">",Stone,Ink))
                        v.BrowsePresets(v.Section,(page+1)%pages);
                }
                int available = 0;
                for (int i = 0; i < 6; i++)
                {
                    int n = v.PresetPage*6+i;
                    if (n >= count) break;
                    bool allowed = v.CanPickPreset(n);
                    if (allowed) available++;
                    GUI.enabled = edit && allowed;
                    var r = new Rect(x+i%3*115,y+219+i/3*131,108,124);
                    bool chosen = v.SelectedPreset == n;
                    Fill(r,chosen ? Gold : GUI.enabled && r.Contains(Event.current.mousePosition) ? Pine : Stone,9);
                    var photo = new Rect(r.x+3,r.y+3,102,93);
                    var image = v.PresetThumb(i);
                    if (image != null) GUI.DrawTexture(photo,image,ScaleMode.ScaleAndCrop,true,0,Color.white,0,6);
                    else Text(photo,!allowed ? "Недоступно" : v.CardsReady ? "Нет снимка" : "…",_hint,Muted);
                    Text(new Rect(r.x,r.y+96,108,27),StudioPresets.Name(v.Section,n),_button,
                        !allowed ? Muted : !chosen && GUI.enabled && r.Contains(Event.current.mousePosition) ? Paper : Ink);
                    if (GUI.Button(r,GUIContent.none,GUIStyle.none)) v.PickPreset(n);
                }
                GUI.enabled = edit;
                if (v.Fitting || available == 0 || v.Comparing)
                    Text(new Rect(x,y+493,338,40),v.Fitting ? v.WardrobeNotice : v.Comparing ? "Исходный облик" :
                        "Проверьте закрепления и гардероб",_hint,Muted);
                else if (StudioPresets.Adjustable(v.Section))
                {
                    GUI.enabled = edit && v.SelectedPreset >= 0;
                    Text(new Rect(x,y+487,338,23),v.SelectedPreset < 0 ?
                        (v.Section == PresetSection.Ears ? "Волосы временно скрыты" : "Выберите карточку для настройки") :
                        $"Сила формы    {Mathf.RoundToInt(v.PresetStrength*100)} %",_label,GUI.enabled ? Ink : Muted);
                    bool release = Event.current.type == EventType.MouseUp;
                    if (Drag(new Rect(x,y+511,338,29),out var p))
                        v.AdjustPreset(Mathf.InverseLerp(x+9,x+329,p.x),release);
                    Fill(new Rect(x+9,y+523,320,4),Line,2);
                    if (GUI.enabled)
                    {
                        Fill(new Rect(x+9,y+523,320*v.PresetStrength,4),Pine,2);
                        Fill(new Rect(x+320*v.PresetStrength,y+516,18,18),Pine,9);
                    }
                }
                else if (v.Section == PresetSection.Look)
                {
                    if (Button(new Rect(x,y+495,164,39),"Портрет",!v.OutfitView ? Gold : Stone,Ink))
                    { v.OutfitView = false; v.Zoom = 1; }
                    if (Button(new Rect(x+174,y+495,164,39),"В полный рост",v.OutfitView ? Gold : Stone,Ink))
                    { v.OutfitView = true; v.Zoom = 1; }
                }
                else Text(new Rect(x,y+492,338,46),v.SelectedPreset < 0 ?
                    "Выберите вариант для примерки" : "Вариант можно доработать вручную",_hint,Muted);
            }

            GUI.enabled = active && !v.Comparing && v.Face.CanUndo;
            if (Button(new Rect(x,y+557,98,37),"Назад",Stone,GUI.enabled ? Ink : Muted)) v.Face.Undo();
            GUI.enabled = active && !v.Comparing && v.Face.CanRedo;
            if (Button(new Rect(x+105,y+557,98,37),"Вперёд",Stone,GUI.enabled ? Ink : Muted)) v.Face.Redo();
            GUI.enabled = active && (!v.Fitting || v.Comparing);
            if (Button(new Rect(x+210,y+557,128,37),v.Comparing ? "К правкам" : "Сравнить",
                v.Comparing ? Gold : Stone,Ink)) v.Comparing = !v.Comparing;
            GUI.enabled = edit;
            if (Button(new Rect(x,y+603,164,39),"Похожий вариант",Stone,Ink))
            {
                v.Variation.Similar(v.Face,v.Variation.Seed++);
            }
            if (Button(new Rect(x+174,y+603,164,39),"Настроить",Pine,Paper)) v.DetailPreset();
            Fill(new Rect(x,y+650,338,1),Line);
            if (Button(new Rect(x+154,y+663,184,44),"Применить",Pine,Paper)) Finish(v,true);
            GUI.enabled = active;
            if (Button(new Rect(x,y+663,144,44),"Отмена   Esc",Stone,Ink)) Finish(v,false);
        }
    }
}
