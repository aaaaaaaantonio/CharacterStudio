#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    internal enum StudioPage { Face, Dialogue, Library, Options, Check, Details, Body, Clothes, Movement, Family }

    public partial class CharacterEditor
    {
        internal StudioPage Page { get; private set; }
        private void SetPage(StudioPage page, bool visible)
        {
            if (!visible && Page != page) return;
            if (CheckOpen && page!=StudioPage.Check) LeaveReview();
            if (page == StudioPage.Body || page == StudioPage.Clothes || FullFigure) Zoom = 1;
            if (page != StudioPage.Movement || !visible) EndPair();
            if (page != StudioPage.Movement || !visible) WalkPreview = false;
            Page = visible ? page : StudioPage.Face;
            if (Page != StudioPage.Movement) RestTools = false;
            if (Page != StudioPage.Details) GazeFixed = false;
            else if (DetailGroup == StudioSettings.Iris) FrameEyes();
            if (Page != StudioPage.Face) Sculpting = false;
        }

        public bool DetailsOpen { get => Page == StudioPage.Details; set => SetPage(StudioPage.Details, value); }
        private int _detailGroup = StudioSettings.Contour;
        private bool _gazeFixed;
        public bool GazeFixed
        {
            get => _gazeFixed && Editing && DetailsOpen && DetailGroup == StudioSettings.Iris;
            set => _gazeFixed = value && Editing && DetailsOpen && DetailGroup == StudioSettings.Iris;
        }

        public int DetailGroup
        {
            get => _detailGroup;
            set
            {
                _detailGroup = value;
                if (value != StudioSettings.Iris) GazeFixed = false;
                else if (DetailsOpen) FrameEyes();
                if (DetailsOpen && value == StudioSettings.Marks) { Group = 2; Zoom = 1.52f; }
            }
        }

        private void FrameEyes()
        {
            Group = 3;
            Zoom = Mathf.Max(Zoom, PortraitFraming.DetailZoom);
        }
        internal int ActiveGroup => FamilyOpen ? StudioSettings.Age : MovementOpen ? (RestTools ? StudioSettings.Rest : StudioSettings.Movement) :
            BodyOpen ? BodyGroup : DetailsOpen ? DetailGroup : Group;
    }

    internal sealed partial class FacePanel
    {
        private bool _linkSides = true;
        private static readonly string[] DetailLabels =
            { "Контур", "Стороны", "Кожа", "Макияж", "Глаза", "Волосы", "Метки", "RGB" };

        private FaceDraft? Mirror(FaceProfile face, FaceProfile.Trait trait) =>
            (trait.Extension == "eyes" ? _eyeSide == 0 : _linkSides) ? StudioSettings.Partner(face, trait) : null;

        // Выбор стороны меняет только видимый регулятор. Синхронизация начинается с первого изменения.
        private int _eyeSide;
        private bool _eyeFinish;

        private bool VisibleEyeField(FaceProfile.Trait trait)
        {
            if (_eyeFinish) return trait.Extension.Length == 0;
            return trait.Extension == "eyes" &&
                trait.Id.StartsWith(_eyeSide > 0 ? "right" : "left", System.StringComparison.Ordinal);
        }

        private void EyeDetails(CharacterEditor viewer, float x, float y)
        {
            void Switch()
            {
                _selected = _entry = null;
                viewer.Face.EndEdit();
            }
            for (int i = -1; i <= 1; i++)
            {
                bool on = i == _eyeSide;
                if (Button(new Rect(x+115*(i+1),y+184,108,33),i < 0 ? "Левый" : i > 0 ? "Правый" : "Оба",
                    on ? Gold : Stone,Ink))
                {
                    Switch();
                    _eyeSide = i;
                    _eyeFinish = false;
                }
            }
            if (Button(new Rect(x,y+224,108,33),"Форма",_eyeFinish ? Stone : Pine,_eyeFinish ? Ink : Paper))
            {
                Switch();
                _eyeFinish = false;
            }
            if (Button(new Rect(x+115,y+224,108,33),"Отделка",_eyeFinish ? Pine : Stone,_eyeFinish ? Paper : Ink))
            {
                Switch();
                _eyeFinish = true;
            }
            if (Button(new Rect(x+230,y+224,108,33),"Цвет RGB",Stone,Ink))
            {
                Switch();
                _family = 2;
                _target = _eyeSide > 0 ? ToneChannel.RightEye : ToneChannel.Eyes;
                viewer.DetailsOpen = false;
                viewer.Group = PortraitFraming.Colors;
                return;
            }
            float row = y+265;
            foreach (var t in viewer.Face.All)
            {
                if (t.Group != StudioSettings.Iris || !VisibleEyeField(t)) continue;
                Slider(viewer.Face,t,x,row,viewer.Comparing);
                row += 58;
            }
            if (Button(new Rect(x,y+503,338,36),viewer.GazeFixed ? "Вернуть движение взгляда" : "Зафиксировать взгляд",
                viewer.GazeFixed ? Gold : Stone,Ink)) viewer.GazeFixed = !viewer.GazeFixed;
        }

        private void Details(CharacterEditor viewer, float x, float y, float bottom)
        {
            for (int i = 0; i < DetailLabels.Length; i++)
            {
                bool on = viewer.DetailGroup == StudioSettings.Contour + i;
                if (Button(new Rect(x + (i % 4) * 86, y + 96 + (i / 4) * 40, 80, 34),
                    DetailLabels[i], on ? Pine : Stone, on ? Paper : Ink))
                {
                    _selected = null;
                    if (i == 7) { viewer.DetailsOpen = false; viewer.Group = PortraitFraming.Colors; return; }
                    viewer.DetailGroup = StudioSettings.Contour + i;
                }
            }
            int group = viewer.DetailGroup;
            if (group == StudioSettings.Marks)
            {
                LayerDetails(viewer,x,y);
                return;
            }
            if (group == StudioSettings.Iris)
            {
                EyeDetails(viewer, x, y);
                return;
            }
            float row = y + 185;
            if (group == StudioSettings.Asymmetry)
            {
                if (Button(new Rect(x, row-5, 338, 30), _linkSides ? "Стороны связаны" : "Стороны раздельно",
                    _linkSides ? Gold : Stone, Ink)) _linkSides = !_linkSides;
                row += 32;
            }
            if (group == StudioSettings.Makeup)
            {
                if (Button(new Rect(x, row, 338, 32), "Снять макияж", Stone, Ink))
                    StudioSettings.ClearMakeup(viewer.Face);
                row += 44;
            }
            int count = 0;
            foreach (var t in viewer.Face.All) if (t.Group == group) count++;
            float step = Mathf.Min(70, (bottom - row - 174) / Mathf.Max(1, count));
            foreach (var t in viewer.Face.All)
            {
                if (t.Group != group) continue;
                Slider(viewer.Face, t, x, row, viewer.Comparing);
                row += step;
            }
        }
    }
}
