#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    // Цвет образца на панели и оттенок для умножения на исходную текстуру различаются.
    internal sealed class PortraitPalette
    {
        private readonly struct Shade
        {
            public readonly string Name;
            public readonly Color Chip, Tint;

            public Shade(string name, int sample, int tint)
            {
                static Color Rgb(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
                Name = name;
                Chip = Rgb(sample);
                Tint = Rgb(tint);
            }
        }

        private static readonly Shade[][] Shades =
        {
            new[]
            {
                new Shade("Фарфор", 0xF2D5C6, 0xFFF9FA), new Shade("Персик", 0xE9BAA1, 0xFFE9D9),
                new Shade("Песочный", 0xD4A583, 0xEEDCC3), new Shade("Оливковый", 0xBB8A69, 0xD8C6A7),
                new Shade("Бронзовый", 0x9E674D, 0xBD9074), new Shade("Каштановый", 0x774A38, 0x926450),
                new Shade("Эбеновый", 0x53332B, 0x684940)
            },
            new[]
            {
                new Shade("Графит", 0x28272A, 0x100F12), new Shade("Шоколад", 0x4A332B, 0x301C12),
                new Shade("Каштан", 0x784736, 0x4D2819), new Shade("Медь", 0xAE5B35, 0x693019),
                new Shade("Русый", 0x99765A, 0x61442F), new Shade("Пшеница", 0xD7B579, 0x987344),
                new Shade("Пепельный", 0xC5BEB0, 0x837E76)
            },
            new[]
            {
                new Shade("Карие", 0x533626, 0x805133), new Shade("Янтарные", 0xA4723A, 0xD89D51),
                new Shade("Ореховые", 0x85804B, 0xADA566), new Shade("Зелёные", 0x597D5D, 0x7EAB83),
                new Shade("Серые", 0x829092, 0xA0B1B6), new Shade("Голубые", 0x75A6BB, 0x8ECBE9),
                new Shade("Синие", 0x425F81, 0x557FAA)
            }
        };

        private readonly List<(Renderer renderer, int slot, Material material, ToneChannel channel)> _slots = new();
        private readonly MaterialPropertyBlock _block = new();
        private static readonly string[] Settings =
        {
            "warmth", "lightness", "matte", "irisRing", "irisFibre", "catchLight", "roots", "tips", "hairShine", "rightIris", "lash",
            "leftPupil", "rightPupil", "leftIrisDetail", "rightIrisDetail", "leftLash", "rightLash",
            "rootEnd", "tipStart", "linkBrows", "linkBeard"
        };
        private readonly int[] _colors = new int[14];
        private readonly float[] _settings = new float[Settings.Length];
        private readonly int[] _base = { 0xDAAC92, 0x533930, 0x665039, 0, 0xAC3A4C, 0x684357, 0xCA6659, 0x33231D, 0x7A5B3E, 0x4A3429, 0x77A4A1, 0x3D535D, 0xB7ABA1, 0xC49558 };
        private bool _ready;
        private Mesh? _eyeMesh;
        private readonly FabricDye? _dye;
        private readonly HashSet<Material> _headSkin = new();
        private readonly HairSurface _hair = new();
        private int _wrist, _innerRgb;
        private Texture2D? _pores;

        private Texture2D PoreMap()
        {
            if (_pores != null) return _pores;
            _pores = new Texture2D(SurfaceDetail.Size, SurfaceDetail.Size, TextureFormat.RGBA32, true, true)
            {
                name = "Studio skin detail", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            _pores.SetPixelData(SurfaceDetail.Pores(), 0);
            _pores.Apply(true, true);
            return _pores;
        }

        public void Release()
        {
            _dye?.Release();
            _hair.Release();
            if (_pores != null) Object.Destroy(_pores);
            if (_eyeMesh != null) Object.Destroy(_eyeMesh);
        }

        // Меняем развёртку только у радужек на собственной копии сетки.
        // Внешний край остаётся на месте, а при сбросе возвращаются исходные UV.
        private sealed class PupilMap
        {
            private readonly Mesh _mesh;
            private readonly Vector2[] _uv;
            private readonly List<(int index, Vector2 original, Vector2 shift, bool right)> _points = new();
            private float _left, _right;

            public PupilMap(Mesh mesh, Material[] materials, int rightEye)
            {
                _mesh = mesh;
                _uv = mesh.uv;
                if (_uv.Length != mesh.vertexCount) return;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    var mat = materials[slot];
                    if (mat == null || mat.shader.name != "UMA/URP/Eye Iris" ||
                        !mat.HasProperty("_UV_Offset1") || !mat.HasProperty("_IrisRadii")) continue;
                    var rect = mat.GetVector("_UV_Offset1");
                    var iris = mat.GetVector("_IrisRadii");
                    if (rect.z <= 0 || rect.w <= 0 || iris.y <= 0) continue;
                    var center = new Vector2(rect.x+rect.z*iris.z, rect.y+rect.w*iris.w);
                    foreach (int i in new HashSet<int>(mesh.GetTriangles(slot)))
                    {
                        Vector2 delta = _uv[i] - center;
                        float r = new Vector2(delta.x/rect.z, delta.y/rect.w).magnitude / iris.y;
                        if (r <= 0 || r >= 1) continue;
                        _points.Add((i, _uv[i], delta * (1.84f * (1-r) * (1-r)), slot == rightEye));
                    }
                }
            }

            public void Set(float left, float right)
            {
                if (left == _left && right == _right) return;
                _left = left;
                _right = right;
                foreach (var point in _points)
                    _uv[point.index] = point.original - point.shift * (point.right ? right : left);
                _mesh.uv = _uv;
            }
        }

        private PupilMap? _pupils;
        internal void LashCenters(Vector3 left, Vector3 right) => _hair.LashCenters(left, right);

        // Разделяем треугольники глаз, сохраняя исходные веса и скелет.
        private int SplitEyes(SkinnedMeshRenderer renderer, Transform root)
        {
            var materials = renderer.sharedMaterials;
            int index = System.Array.FindIndex(materials, m => m != null && m.shader.name == "UMA/URP/Eye Iris");
            if (index < 0 || !renderer.sharedMesh.isReadable || renderer.sharedMesh.subMeshCount != materials.Length)
                return -1;
            var baked = new Mesh();
            renderer.BakeMesh(baked);
            var vertices = baked.vertices;
            Object.Destroy(baked);
            var triangles = renderer.sharedMesh.GetTriangles(index);
            var left = new List<int>();
            var right = new List<int>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                float x = root.InverseTransformPoint(renderer.transform.TransformPoint(vertices[triangles[i]])).x;
                var list = x > 0 ? right : left;
                list.Add(triangles[i]);
                list.Add(triangles[i + 1]);
                list.Add(triangles[i + 2]);
            }
            if (left.Count == 0 || right.Count == 0) return -1;
            _eyeMesh = Object.Instantiate(renderer.sharedMesh);
            // У двупроходных волос могут совпадать диапазоны индексов. Перестраиваем их подряд.
            _eyeMesh.subMeshCount = 0;
            _eyeMesh.subMeshCount = materials.Length + 1;
            for (int i = 0; i < materials.Length; i++)
            {
                if (i == index) _eyeMesh.SetTriangles(left, index, false);
                else _eyeMesh.SetTriangles(renderer.sharedMesh.GetTriangles(i), i, false);
            }
            _eyeMesh.SetTriangles(right, materials.Length, false);
            renderer.sharedMesh = _eyeMesh;
            var copy = new List<Material>(materials) { materials[index] };
            renderer.sharedMaterials = copy.ToArray();
            return materials.Length;
        }

        public static Color Unpack(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        public static int Pack(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;

        public Color Display(FaceProfile profile, ToneChannel channel, bool original)
        {
            int key = original ? 0 : profile.Tone(channel);
            if (key >= FaceProfile.FirstRgb) return Unpack(key - FaceProfile.FirstRgb);
            if (key > 0) return Shades[(int)channel][key - 1].Chip;
            if (channel == ToneChannel.RightEye) return Display(profile, ToneChannel.Eyes, original);
            return Unpack(_base[(int)channel]);
        }

        private Color Tint(int i, Material material, string name, float strength)
        {
            int key = _colors[i];
            if (key == 0) return material.GetColor(name);
            if (key < FaceProfile.FirstRgb) return Shades[i][key - 1].Tint;
            Color c = Unpack(key - FaceProfile.FirstRgb);
            if (i == 0) return new Color(c.r / .855f, c.g / .675f, c.b / .573f);
            return new Color(c.r * strength, c.g * strength, c.b * strength);
        }

        public PortraitPalette(Transform root, UMA.CharacterSystem.DynamicCharacterAvatar avatar, Dictionary<string, Transform> bones)
        {
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int rightEye = SplitEyes(renderer, root);
                if (rightEye >= 0)
                {
                    _dye = new FabricDye(avatar, renderer, bones);
                    PortraitMesh.Refine(renderer, bones["Head"], root, _headSkin);
                }
                _hair.Bind(renderer, avatar, bones, rightEye >= 0 ? _dye : null);
                var materials = renderer.sharedMaterials;
                if (rightEye >= 0) _pupils = new PupilMap(renderer.sharedMesh, materials, rightEye);
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) continue;
                    ToneChannel channel;
                    if (material.shader.name == "UMA/URP/Realistic Skin SSS")
                    {
                        channel = ToneChannel.Skin;
                        _base[0] = Pack(material.GetColor("_Base_Color") * Unpack(0xDAAC92));
                    }
                    else if (material.shader.name == "UMA/URP/Eye Iris") channel = i == rightEye ? ToneChannel.RightEye : ToneChannel.Eyes;
                    else if (_hair.IsBrow(renderer, i)) channel = ToneChannel.Brows;
                    else if (material.shader.name == "Hidden/CharacterStudio/Strands" || HairSurface.Matches(material))
                        channel = ToneChannel.Hair;
                    else continue;
                    _slots.Add((renderer, i, material, channel));
                }
            }
        }

        public bool CanCurl => _hair.CanCurl;

        internal void ReviewHairStep(Transform head,float dt,Vector3 wind,bool reset) => _hair.ReviewStep(head,dt,wind,reset);
        internal void ShowReviewHair() => _hair.ShowReview();

        public void AnimateHair(Transform head, float dt, bool enabled, Vector3 wind) => _hair.Animate(head, dt, enabled, wind);

        public bool Available(ToneChannel channel)
        {
            if (channel >= ToneChannel.Top) return _dye?.Available(channel) ?? false;
            if (channel == ToneChannel.Roots || channel == ToneChannel.Tips) channel = ToneChannel.Hair;
            else if (channel > ToneChannel.RightEye) channel = ToneChannel.Skin;
            foreach (var slot in _slots) if (slot.channel == channel) return true;
            return false;
        }

        public void Apply(FaceProfile profile, bool original, bool hideScalp)
        {
            _hair.HideScalp(hideScalp);
            int wrist = Outfit.Index(profile, "wrist", original);
            int liningRgb = original ? -1 : OutfitSet.Rgb(profile,OutfitSet.Active(profile),"inner");
            bool changed = !_ready || _wrist != wrist || _innerRgb != liningRgb;
            _innerRgb = liningRgb;
            _wrist = wrist;
            for (int i = 0; i < _colors.Length; i++)
            {
                int color = original ? 0 : profile.Tone((ToneChannel)i);
                changed |= color != _colors[i];
                _colors[i] = color;
            }
            for (int i = 0; i < _settings.Length; i++)
            {
                float value = profile.Has(Settings[i]) ? profile.Read(Settings[i], original) - .5f : 0;
                changed |= _settings[i] != value;
                _settings[i] = value;
            }
            _hair.SetLength(profile, original);
            if (!changed) return;
            _ready = true;
            _dye?.Apply(profile, original);
            _hair.SetLashes(_settings[10] + .5f, _settings[15], _settings[16]);
            _pupils?.Set(_settings[11], _settings[12]);
            foreach (var (renderer, slot, material, channel) in _slots)
            {
                renderer.GetPropertyBlock(_block, slot);
                if (channel == ToneChannel.Skin)
                {
                    float warmth = _settings[0] * .38f, light = 1 + _settings[1] * .74f;
                    var tint = Tint(0, material, "_Base_Color", 1);
                    _block.SetColor("_Base_Color", tint * new Color(light * (1 + warmth), light, light * (1 - warmth)));
                    bool face = _headSkin.Count == 0 || _headSkin.Contains(material);
                    float matte = _settings[2] + (face ? 0 : .22f);
                    _block.SetVector("_Smoothness_Remap", new Vector4(.164f, .475f - .325f * matte, 0, 0));
                    _block.SetFloat("_BumpScale", .82f);
                    if (material.GetTexture("_DetailNormalMap") == null)
                    {
                        _block.SetTexture("_DetailNormalMap", PoreMap());
                        _block.SetVector("_Detail_Tiling", face ? new Vector4(19, 19, 0, 0) : new Vector4(33, 33, 0, 0));
                        _block.SetFloat("_DetailNormalMapScale", .91f);
                        _block.SetFloat("_Detail_Normal_Scale", face ? .215f : .092f);
                        _block.SetFloat("_Detail_Gloss_Scale", .12f);
                    }
                    _block.SetFloat("_SSSBlend", .63f);
                    _block.SetColor("_SubsurfaceColor", new Color(1, .49f, .36f));
                    _block.SetFloat("_ScatterRadiusMM", 2.45f);
                    _block.SetFloat("_DiffusionWrap", .114f);
                    _block.SetFloat("_CurvatureScale", 1.24f);
                    _block.SetFloat("_OilLobeWeight", Mathf.Max(.01f, .133f - matte * .23f));
                    _block.SetFloat("_OilSmoothness", .603f - .235f * matte);
                    _block.SetFloat("_SpecularAA", .63f);
                }
                else if (channel == ToneChannel.Brows)
                {
                    bool strands = material.HasProperty("_Facial");
                    var source = _settings[19] > 0 ? ToneChannel.Hair : ToneChannel.Brows;
                    var tint = Tint((int)source, material, "_BaseColor", strands ? .64f : 1);
                    tint.a = material.GetColor("_BaseColor").a;
                    _block.SetColor("_BaseColor", tint);
                    if (strands) _block.SetColor("_RootColor", _colors[(int)source] == 0 ? material.GetColor("_RootColor") : tint);
                }
                else if (channel == ToneChannel.Hair && material.HasProperty("_Facial") &&
                    material.GetFloat("_Facial") > .5f && _settings[20] <= 0)
                {
                    _block.SetColor("_BaseColor", material.GetColor("_BaseColor"));
                    _block.SetColor("_RootColor", material.GetColor("_RootColor"));
                }
                else if (channel == ToneChannel.Hair)
                {
                    var tint = Tint(1, material, "_BaseColor", .64f);
                    _block.SetColor("_BaseColor", tint);
                    if (material.HasProperty("_Tip_Color"))
                    {
                        var roots = _colors[7] != 0 ? Tint(7, material, "_RootColor", .64f) :
                            _colors[1] == 0 ? material.GetColor("_RootColor") : Color.Lerp(tint, Color.black, .27f);
                        var tips = _colors[8] != 0 ? Tint(8, material, "_Tip_Color", .64f) :
                            _colors[1] == 0 ? material.GetColor("_Tip_Color") : Color.Lerp(tint, Color.white, .045f);
                        Color Strength(Color c, float s) => new Color(c.r * s, c.g * s, c.b * s, c.a);
                        _block.SetColor("_RootColor", Strength(roots, 1 - _settings[6]));
                        _block.SetColor("_Tip_Color", Strength(tips, 1 + _settings[7]));
                        if (material.HasProperty("_DyeRange"))
                        {
                            bool custom = _colors[1] >= FaceProfile.FirstRgb || _colors[7] >= FaceProfile.FirstRgb ||
                                _colors[8] >= FaceProfile.FirstRgb;
                            _block.SetVector("_DyeRange", new Vector4(_settings[17], _settings[18], custom ? 1 : 0, 0));
                        }
                        _block.SetFloat("_SpecularMultiplier", .31f + _settings[8] * .48f);
                        _block.SetFloat("_Smoothness", .255f + _settings[8] * .33f);
                    }
                }
                else
                {
                    int eye = channel == ToneChannel.RightEye && _colors[3] != 0 ? 3 : 2;
                    var iris = Tint(eye, material, "_Tint1_0", 1.18f);
                    bool plain = _colors[eye] == 0 && iris.maxColorComponent < .12f;
                    if (plain) iris = new Color(.48f, .39f, .25f);
                    if (channel == ToneChannel.RightEye)
                        iris *= new Color(1 + _settings[9], 1 + _settings[9], 1 + _settings[9], 1);
                    _block.SetColor("_Tint1_0", iris * new Color(1.04f,1.04f,1.04f));
                    _block.SetColor("_Tint0_0", new Color(.63f, .605f, .585f));
                    _block.SetColor("_SpecColor", new Color(.072f,.072f,.072f));
                    _block.SetFloat("_BumpScale", .1f);
                    // У готового узора UMA ширина кольца и длина волокон зафиксированы.
                    _block.SetFloat("_IrisPattern", 0);
                    _block.SetFloat("_IrisBlendSoftness", .54f);
                    bool fromPreset = _colors[eye] == 0 && !plain;
                    var inner = material.GetColor("_IrisInnerColor");
                    var rim = material.GetColor("_IrisLimbalColor");
                    float detail = _settings[channel == ToneChannel.RightEye ? 14 : 13];
                    if (!fromPreset || inner.a <= 0) inner = new Color(.49f, .305f, .152f, .5f);
                    inner.a = Mathf.Clamp01(inner.a + .69f * detail);
                    _block.SetColor("_IrisInnerColor", inner);
                    _block.SetFloat("_IrisBlendPosition", Mathf.Clamp01(material.GetFloat("_IrisBlendPosition") + detail*.38f));
                    _block.SetColor("_IrisLimbalColor", fromPreset && rim.a > 0 ? rim :
                        new Color(iris.r * .36f, iris.g * .38f, iris.b * .42f, .89f));
                    _block.SetFloat("_IrisLimbalWidth", Mathf.Clamp(material.GetFloat("_IrisLimbalWidth") + _settings[3] * .28f, 0, .6f));
                    _block.SetFloat("_IrisStreaks", Mathf.Clamp(material.GetFloat("_IrisStreaks") + _settings[4]*2 + detail*2.8f, 0, 3));
                    _block.SetFloat("_IrisFibreInfluence", Mathf.Clamp01(.35f + .7f * (_settings[4] + detail)));
                    _block.SetFloat("_Smoothness", .51f + _settings[5] * .24f);
                }
                renderer.SetPropertyBlock(_block, slot);
            }
        }
    }
}
