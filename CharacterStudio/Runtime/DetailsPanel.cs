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
            if (page == StudioPage.Body || page == StudioPage.Clothes || FullFigure) Zoom = 1;
            if (page != StudioPage.Movement || !visible) EndPair();
            if (page != StudioPage.Movement || !visible) WalkPreview = false;
            Page = visible ? page : StudioPage.Face;
            if (Page != StudioPage.Face) Sculpting = false;
        }

        public bool DetailsOpen { get => Page == StudioPage.Details; set => SetPage(StudioPage.Details, value); }
        public int DetailGroup { get; set; } = StudioSettings.Contour;
        internal int ActiveGroup => FamilyOpen ? StudioSettings.Age : MovementOpen ? StudioSettings.Movement :
            BodyOpen ? BodyGroup : DetailsOpen ? DetailGroup : Group;
    }

    internal sealed partial class FacePanel
    {
        private bool _linkSides = true;
        private static readonly string[] DetailLabels =
            { "Контур", "Стороны", "Кожа", "Макияж", "Глаза", "Волосы", "Метки", "RGB" };

        private FaceDraft? Mirror(FaceProfile face, FaceProfile.Trait trait)
        {
            if (!_linkSides || trait.Group != StudioSettings.Asymmetry) return null;
            return face.Control(trait.Id.StartsWith("left") ? "right" + trait.Id.Substring(4) : "left" + trait.Id.Substring(5));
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
