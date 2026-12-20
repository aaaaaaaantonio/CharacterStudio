#nullable enable
using System.Collections;
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        private const int PageSize = 6;
        private readonly Texture2D?[] _cards = new Texture2D?[PageSize];
        private StudioAvatar? _mannequin;
        private int _photoKey = -1, _photoIndex = -1, _sheetVersion, _drawnVersion = -1;
        private int _sheetIndex = -1, _sheetPins, _sheetRevision;
        internal bool CardsReady => _drawnVersion == _sheetVersion;
        private bool _photographing, _outfitSheet;
        private bool OnOutfits => ClothesOpen && StyleTab==0 && !HidePanel;
        private bool ShowCards => OptionsOpen || OnOutfits;
        private Camera? _photoCamera;
        private Light? _photoKeyLight, _photoFill;

        public Texture2D? PresetThumb(int cell) =>
            _sheetIndex == Index && OnOutfits == _outfitSheet &&
            (_outfitSheet ? _sheetRevision == Face.Revision && (uint)cell < OutfitSet.Count : (uint)cell < PageSize)
                ? _cards[cell] : null;

        // Данные карточки не зависят от того, какой из четырёх нарядов сейчас выбран.
        // Сравниваем значения точно, чтобы не показывать устаревшие снимки после Undo.
        private sealed class OutfitPortrait
        {
            private static readonly string[] Slots = { "top", "bottom", "shoes", "inner", "wrist" };
            private readonly float[] _shared;
            private readonly int[] _tones = new int[(int)ToneChannel.Top];
            private readonly int[] _items = new int[Slots.Length*2];

            private static bool Shared(FaceProfile.Trait t) =>
                t.Group!=Outfit.Group || t.Id=="hairStyle" || t.Id=="beard";

            public OutfitPortrait(FaceProfile face,int index)
            {
                _shared=new float[face.All.Count];
                for (int i=0; i<_shared.Length; i++)
                    if (Shared(face.All[i])) _shared[i]=face.All[i].Draft.Value;
                for (int i=0; i<_tones.Length; i++) _tones[i]=face.Tone((ToneChannel)i);
                for (int i=0; i<Slots.Length; i++)
                {
                    _items[2*i]=OutfitSet.Item(face,index,Slots[i]);
                    _items[2*i+1]=OutfitSet.Rgb(face,index,Slots[i]);
                }
            }

            public bool Matches(FaceProfile face,int index)
            {
                if (_shared.Length!=face.All.Count) return false;
                for (int i=0; i<_shared.Length; i++)
                    if (Shared(face.All[i]) && _shared[i]!=face.All[i].Draft.Value) return false;
                for (int i=0; i<_tones.Length; i++)
                    if (_tones[i]!=face.Tone((ToneChannel)i)) return false;
                for (int i=0; i<Slots.Length; i++)
                    if (_items[2*i]!=OutfitSet.Item(face,index,Slots[i]) ||
                        _items[2*i+1]!=OutfitSet.Rgb(face,index,Slots[i])) return false;
                return true;
            }
        }

        private readonly OutfitPortrait?[] _outfitPhotos = new OutfitPortrait?[OutfitSet.Count];

        private void RefreshOutfitCards()
        {
            bool redraw=false;
            for (int i=0; i<OutfitSet.Count; i++)
            {
                if (_outfitPhotos[i]?.Matches(Face,i)==true && _cards[i]!=null) continue;
                if (_cards[i]!=null) Destroy(_cards[i]);
                _cards[i]=null;
                _outfitPhotos[i]=null;
                redraw=true;
            }
            if (redraw) _sheetVersion++;
        }

        private void ClearCards()
        {
            _sheetVersion++;
            System.Array.Clear(_outfitPhotos,0,_outfitPhotos.Length);
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] != null) Destroy(_cards[i]);
                _cards[i] = null;
            }
        }

        private void ReleaseMannequin()
        {
            if (_mannequin == null) return;
            _mannequin.Release();
            Destroy(_mannequin.Root.gameObject);
            _mannequin = null;
        }

        private void UpdateCards()
        {
            if (!Editing || !ShowCards || Conversation != null)
            {
                if (_sheetIndex >= 0)
                {
                    ClearCards();
                    _sheetIndex = -1;
                    ReleaseMannequin();
                    ResetPresetChoice();
                }
                return;
            }
            if (_sheetIndex != Index || _outfitSheet != OnOutfits)
            {
                _outfitSheet = OnOutfits;
                if (!_outfitSheet && Section == PresetSection.Beard && !Face.Has("beard")) BrowsePresets(PresetSection.Cut);
                _sheetIndex = Index;
                ResetPresetChoice();
                ClearCards();
            }
            // Карточки одной секции заменяют те же поля. История и ручные правки
            // могут затронуть другие поля, поэтому обновляем их по версии черновика.
            if (_sheetRevision != Face.Revision)
            {
                _sheetRevision = Face.Revision;
                if (_outfitSheet) RefreshOutfitCards();
                else if (SelectedPreset < 0) ClearCards();
            }
            if (_sheetPins != Variation.Mask)
            {
                _sheetPins = Variation.Mask;
                _chosen = -1;
                ClearCards();
            }
            if (!_photographing && (_outfitSheet || !_pinSheet) && !Fitting && !Comparing && _sheetVersion != _drawnVersion)
                StartCoroutine(Photograph(_sheetVersion));
        }

        private IEnumerator Photograph(int version)
        {
            _photographing = true;
            int actor = Index;
            bool outfits=_outfitSheet;
            bool Current() => version == _sheetVersion && Editing && ShowCards && OnOutfits == outfits && actor == Index &&
                Conversation == null && Variation.Mask == _sheetPins && (!outfits || _sheetRevision == Face.Revision);
            try
            {
                // Если пролистывают несколько страниц подряд, не строим промежуточные образы.
                yield return null;
                yield return null;
                if (!Current()) yield break;
                var basis = StudioLook.Capture(Face,ModelId,"Preview");
                int first = outfits ? 0 : PresetPage * PageSize;
                int count = outfits ? OutfitSet.Count : StudioPresets.Count(Section);
                for (int cell = 0; cell < PageSize && first+cell < count; cell++)
                {
                    while (Current() && Fitting) yield return null;
                    if (!Current()) yield break;
                    if (outfits && _cards[cell]!=null) continue;
                    int index = first+cell;
                    var draft = Avatar.Profile(options[actor]);
                    if (!basis.Apply(draft,ModelId)) continue;
                    if (outfits)
                    {
                        if (!OutfitSet.Select(draft,index) || !Available(actor,draft)) continue;
                    }
                    else if (!CanPickPreset(index) || !StudioPresets.Apply(draft,Variation,Section,index)) continue;
                    int key = Outfit.Key(draft,false);
                    if (_mannequin == null || _photoIndex != actor || _photoKey != key)
                    {
                        ReleaseMannequin();
                        yield return Assemble(actor, key, (model, _) =>
                        {
                            _mannequin = model;
                            _photoIndex = actor;
                            _photoKey = key;
                            model.ShapeApplied += model.RelaxArms;
                            model.Show(false);
                        });
                    }
                    if (!Current()) yield break;
                    if (_mannequin != null)
                    {
                        _cards[cell] = PhotographCard(_mannequin,draft,outfits);
                        if (outfits) _outfitPhotos[cell]=new OutfitPortrait(Face,index);
                    }
                    yield return null;
                }
                if (Current()) _drawnVersion = version;
            }
            finally
            {
                _photographing = false;
                if (!Current() && !(outfits && OnOutfits && actor==Index && Editing)) ReleaseMannequin();
            }
        }

        private Texture2D PhotographCard(StudioAvatar actor, FaceProfile draft, bool outfits)
        {
            if (_photoCamera == null)
            {
                _photoCamera = new GameObject("Preset camera").AddComponent<Camera>();
                _photoCamera.transform.SetParent(transform,false);
                _photoCamera.enabled = false;
                _photoCamera.orthographic = true;
                _photoCamera.clearFlags = CameraClearFlags.SolidColor;
                _photoCamera.backgroundColor = new Color(.71f,.76f,.73f);
                _photoCamera.nearClipPlane = .05f;
                _photoCamera.farClipPlane = 4;
                _photoKeyLight = PortraitLight("Preset key",new Color(1,.95f,.89f),2.03f);
                _photoFill = PortraitLight("Preset fill",new Color(.83f,.92f,1),.48f);
            }
            var camera = _photoCamera;
            var target = RenderTexture.GetTemporary(176,160,24);
            var prior = RenderTexture.active;
            actor.Show(true);
            try
            {
                actor.Body.Restore();
                var root = actor.Root;
                root.SetPositionAndRotation(Stage + Vector3.down*120,Quaternion.Euler(0,145,0));
                actor.Apply(options[Index],draft,false,!outfits && Section == PresetSection.Ears);
                actor.Rig.Restore();
                bool figure = outfits || FigureSection;
                if (figure)
                    actor.Body.Apply(draft,false,!outfits && Section == PresetSection.Motion ? StudioPose.Walk : StudioPose.Standing,.24f);
                actor.Palette.AnimateHair(actor.Head,0,false,Vector3.zero);
                Vector3 center = actor.Head.position + root.up*.041f;
                float size = .15f, angle = 9;
                if (outfits)
                {
                    float stature = Mathf.Max(1.35f, actor.Head.position.y - root.position.y + .21f);
                    center = root.position + root.up * (stature * .5f);
                    size = (stature + .12f) * .5f;
                    angle = 6;
                }
                else switch (Section)
                {
                    case PresetSection.Look: size = .18f; break;
                    case PresetSection.Eyes: case PresetSection.Iris: case PresetSection.Brows:
                        center = actor.Rig.CurrentEyes + root.up*.007f;
                        size = .055f;
                        angle = 0;
                        break;
                    case PresetSection.Lips: case PresetSection.Chin: case PresetSection.Beard:
                        center = actor.Head.position - root.up*.009f + root.forward*.103f;
                        size = Section == PresetSection.Lips ? .061f : .093f;
                        angle = Section == PresetSection.Chin ? 39 : 12;
                        break;
                    case PresetSection.Nose:
                        center = actor.Head.position + root.TransformDirection(new Vector3(0,.039f,.111f));
                        size = .074f; angle = 48; break;
                    case PresetSection.Ears: angle = 87; size = .08f; center -= root.up*.012f; break;
                    case PresetSection.Forehead: angle = 54; center += root.up*.055f; size = .099f; break;
                    case PresetSection.Cut: case PresetSection.Dye: size = .225f; angle = 33; break;
                    case PresetSection.Marks:
                        // Показать и метку у левой скулы, и родинку на противоположной стороне.
                        center = actor.Head.position + root.TransformDirection(new Vector3(0,.032f,.104f));
                        angle = 0; size = .049f; break;
                    case PresetSection.Cheeks: angle = 22; size = .127f; break;
                    case PresetSection.Skin: case PresetSection.Makeup: size = .122f; break;
                    case PresetSection.Motion: case PresetSection.Clothes: case PresetSection.Body:
                        center = root.position + root.up*.89f;
                        size = .992f; angle = Section == PresetSection.Motion ? 55 : 9;
                        break;
                }
                var rotation = Quaternion.Euler(1.5f,angle-35,0);
                camera.transform.SetPositionAndRotation(center - rotation*Vector3.forward*2,rotation);
                camera.orthographicSize = size;
                camera.targetTexture = target;
                _photoKeyLight!.transform.position = center + root.TransformDirection(new Vector3(.71f,.55f,1.07f));
                _photoFill!.transform.position = center + root.TransformDirection(new Vector3(-.57f,.17f,.81f));
                _photoKeyLight.enabled = _photoFill.enabled = true;
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                image.Apply(false,false);
                return image;
            }
            finally
            {
                actor.Show(false);
                _photoKeyLight!.enabled = _photoFill!.enabled = false;
                RenderTexture.active = prior;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
            }
        }
    }
}
