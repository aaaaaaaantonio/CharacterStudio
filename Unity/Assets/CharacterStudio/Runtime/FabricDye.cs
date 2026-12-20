#nullable enable
using System.Collections.Generic;
using System.Linq;
using UMA.CharacterSystem;
using UnityEngine;

namespace CharacterStudio
{
    internal sealed class FabricDye
    {
        // Поддёвка имеет собственный цвет внутри наряда. Остальные каналы совпадают с палитрой v3.
        private enum Piece
        {
            None=0, Top=(int)ToneChannel.Top, Bottom=(int)ToneChannel.Bottom, Shoes=(int)ToneChannel.Shoes,
            Accessory=(int)ToneChannel.Accessory, Inner
        }
        private readonly SkinnedMeshRenderer _renderer;
        private readonly List<(int slot, Piece channel, Material source)> _slots = new();
        private readonly Dictionary<Piece, Material> _paint = new();
        public bool IsTop(int index) => _slots.Exists(item => item.slot == index && item.channel == Piece.Top);
        private readonly Transform _hand, _elbow;
        private GameObject? _band;
        private Mesh? _ring;

        public FabricDye(DynamicCharacterAvatar model, SkinnedMeshRenderer renderer, Dictionary<string, Transform> bones)
        {
            _renderer = renderer;
            _hand = bones["LeftHand"];
            _elbow = bones["LeftForeArm"];
            var mesh = renderer.sharedMesh;
            var materials = renderer.sharedMaterials.ToList();
            var zones = new Piece[mesh.vertexCount];
            var body = new bool[mesh.vertexCount];
            bool jacket = false, joggers = false, hoodie = false, innerTop = false;
            foreach (var slot in model.umaRecipe.GetAllSlots())
            {
                if (slot == null || slot.asset == null || slot.asset.meshData == null) continue;
                string id = slot.slotName.ToLowerInvariant();
                if (id.StartsWith("uma30_body_udim"))
                {
                    int from = Mathf.Max(0,slot.vertexOffset);
                    int to = Mathf.Min(body.Length,slot.vertexOffset + slot.asset.meshData.vertexCount);
                    if (from<to) System.Array.Fill(body,true,from,to-from);
                    continue;
                }
                if (id.StartsWith("male_")) id = id.Substring(5);
                jacket |= id.StartsWith("jacket");
                hoodie |= id.StartsWith("hoodie");
                innerTop |= id.StartsWith("underwear_bra");
                joggers |= id.StartsWith("sweatpants");
                Piece channel;
                if (id.StartsWith("underwear_bra") || id.StartsWith("underwear_white_granit_top")) channel=Piece.Inner;
                else if (id.StartsWith("shoe") || id.Contains("boots")) channel = Piece.Shoes;
                else if (id.StartsWith("skirt") || id.StartsWith("tights") || id.StartsWith("shorts") || id.Contains("pants")) channel = Piece.Bottom;
                else if (id.StartsWith("jacket") || id.StartsWith("tshirt") || id.StartsWith("hoodie") || id.StartsWith("sportswear")) channel = Piece.Top;
                else continue;
                int end = Mathf.Min(zones.Length, slot.vertexOffset + slot.asset.meshData.vertexCount);
                for (int i = Mathf.Max(slot.vertexOffset, 0); i < end; i++) zones[i] = channel;
            }
            // Атлас одежды может объединить три предмета. Небольшой припуск на нижнем крае
            // верха не даёт поясу выступать при сгибе. Исходная сетка UMA остаётся общей.
            var baked = new Mesh();
            renderer.BakeMesh(baked);
            var positions = baked.vertices;
            Object.Destroy(baked);
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            float hip = bones["Hips"].position.y;
            float floor = model.transform.position.y;
            float shoulder = bones.TryGetValue("LeftArm", out var arm) ? arm.position.y : float.PositiveInfinity;
            for (int i = 0; i < vertices.Length && i < normals.Length; i++)
            {
                var world = renderer.transform.TransformPoint(positions[i]);
                float y = world.y;
                if (jacket && body[i])
                {
                    // Под закрытым рукавом сетка тела сгибается иначе, чем шов куртки.
                    float side = Mathf.Abs(model.transform.InverseTransformPoint(world).x);
                    float cuff = Mathf.InverseLerp(.064f,.122f,side) * Mathf.InverseLerp(.41f,.28f,side);
                    float depth = Mathf.InverseLerp(.24f,.11f,Mathf.Abs(y-shoulder+.068f));
                    vertices[i] -= normals[i] * (.043f * cuff * depth);
                }
                if (zones[i] == Piece.Top)
                {
                    float hem = .019f * Mathf.Clamp01(1 - Mathf.Abs(y - hip - .022f) / .18f);
                    // Оставляем посадку горловины, отводим ткань только на плечах.
                    float side = Mathf.Abs(model.transform.InverseTransformPoint(world).x);
                    float sleeve = .0024f * Mathf.InverseLerp(.089f, .137f, side) *
                        Mathf.Clamp01(1 - Mathf.Abs(y - shoulder) / .14f);
                    float lining = jacket ? .004f * Mathf.InverseLerp(.038f,.092f,side) : 0;
                    if (jacket)
                    {
                        // При сгибе плеча пройме нужен запас по обе стороны шва.
                        float armhole = Mathf.InverseLerp(.08f,.14f,side) * Mathf.InverseLerp(.38f,.25f,side);
                        lining += .016f * armhole * Mathf.Clamp01(1 - Mathf.Abs(y-shoulder+.065f)/.22f);
                    }
                    // У открытой толстовки материал внутреннего топа выступал на груди и вблизи бретелей.
                    if (hoodie && innerTop)
                    {
                        float chest = Mathf.InverseLerp(shoulder-.37f,shoulder-.22f,y) *
                            Mathf.InverseLerp(shoulder+.1f,shoulder+.03f,y);
                        lining += .012f * chest * Mathf.InverseLerp(.21f,.14f,side);
                    }
                    vertices[i] += normals[i] * (hem + sleeve + lining);
                }
                if (zones[i] == Piece.Bottom && y < floor + .27f)
                    // У узких манжет нет запаса для подворота внутрь обуви.
                    vertices[i] += normals[i] * ((joggers ? .002f : -.019f) * Mathf.Clamp01((floor + .27f - y) / .105f));
            }
            mesh.vertices = vertices;
            // Работаем на копии, созданной для индивидуальной окраски глаз.
            int count = mesh.subMeshCount;
            for (int i = 0; i < count; i++)
            {
                int[] tri = mesh.GetTriangles(i);
                if (tri.Length == 0 || !tri.Any(v => zones[v] >= Piece.Top)) continue;
                var partitions = new SortedDictionary<Piece, List<int>>();
                for (int j = 0; j < tri.Length; j += 3)
                {
                    var c = zones[tri[j]];
                    if (!partitions.TryGetValue(c, out var part)) partitions.Add(c, part = new List<int>());
                    part.Add(tri[j]);
                    part.Add(tri[j+1]);
                    part.Add(tri[j+2]);
                }
                bool first = true;
                foreach (var pair in partitions)
                {
                    int n = i;
                    if (!first)
                    {
                        n = materials.Count;
                        materials.Add(materials[i]);
                        mesh.subMeshCount = n + 1;
                    }
                    if (pair.Key == Piece.Top && materials[n].shader.name == "Shader Graphs/UMA3_Lit(Specular)")
                    {
                        // У этого шейдера односторонняя отрисовка. Через вырез видна изнанка воротника.
                        var collar = pair.Value;
                        int countBefore = collar.Count;
                        for (int j = 0; j < countBefore; j += 3)
                        {
                            var p = renderer.transform.TransformPoint(positions[collar[j]]);
                            if (p.y < shoulder - .085f ||
                                Mathf.Abs(model.transform.InverseTransformPoint(p).x) > .14f) continue;
                            collar.Add(collar[j]);
                            collar.Add(collar[j+2]);
                            collar.Add(collar[j+1]);
                        }
                    }
                    if (partitions.Count > 1 || pair.Value.Count != tri.Length) mesh.SetTriangles(pair.Value, n, false);
                    if (pair.Key >= Piece.Top) _slots.Add((n, pair.Key, materials[n]));
                    first = false;
                }
            }
            renderer.sharedMaterials = materials.ToArray();
        }

        private Material Colorize(Piece channel, int color)
        {
            if (!_paint.TryGetValue(channel, out var material))
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetFloat("_Cull", 0);
                material.SetFloat("_Smoothness", channel == Piece.Accessory ? .54f : .23f);
                _paint.Add(channel, material);
            }
            material.color = PortraitPalette.Unpack(color);
            return material;
        }

        public bool Available(ToneChannel channel) => channel == ToneChannel.Accessory || _slots.Any(s => s.channel == (Piece)channel);

        public void Apply(FaceProfile profile, bool original)
        {
            var materials = _renderer.sharedMaterials;
            foreach (var (slot, channel, source) in _slots)
            {
                int rgb = channel==Piece.Inner
                    ? (Outfit.Index(profile,"inner",original)==0 ? -1 : OutfitSet.Rgb(profile,OutfitSet.Active(profile),"inner"))
                    : profile.Rgb((ToneChannel)channel);
                materials[slot] = original || rgb < 0 ? source : Colorize(channel, rgb);
            }
            _renderer.sharedMaterials = materials;
            int width = Outfit.Index(profile, "wrist", original);
            if (_band != null) _band.SetActive(width != 0);
            if (width == 0) return;
            if (_band == null)
            {
                _band = new GameObject("Studio bracelet") { layer = _renderer.gameObject.layer };
                _band.transform.SetParent(_elbow, false);
                _ring = Ring();
                _band.AddComponent<MeshFilter>().sharedMesh = _ring;
                _band.AddComponent<MeshRenderer>();
            }
            int accent = profile.Rgb(ToneChannel.Accessory);
            _band.GetComponent<MeshRenderer>().sharedMaterial = Colorize(Piece.Accessory, accent < 0 ? 0xC49558 : accent);
            _band.transform.localScale = new Vector3(.041f, width == 1 ? .009f : .023f, .041f);
            PlaceBand();
        }

        public void PlaceBand()
        {
            if (_band == null || !_band.activeSelf) return;
            var axis = (_hand.position - _elbow.position).normalized;
            _band.transform.position = _hand.position - axis * .043f;
            _band.transform.up = axis;
        }

        private static Mesh Ring()
        {
            const int count = 32;
            var points = new Vector3[count * 4];
            var indices = new List<int>();
            for (int i = 0; i < count; i++)
            {
                float angle = 2 * Mathf.PI * i / count;
                Vector3 p = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                for (int k = 0; k < 4; k++)
                {
                    int a = i * 4 + k, b = i * 4 + (k + 1) % 4;
                    points[a] = p * (k < 2 ? 1 : .9f) + Vector3.up * (k == 1 || k == 2 ? .5f : -.5f);
                    int c = (a + 4) % points.Length, d = (b + 4) % points.Length;
                    indices.AddRange(new[] { a,b,c,b,d,c });
                }
            }
            var ring = new Mesh { vertices = points, triangles = indices.ToArray() };
            ring.RecalculateNormals();
            return ring;
        }

        public void Release()
        {
            foreach (var material in _paint.Values) Object.Destroy(material);
            if (_ring != null) Object.Destroy(_ring);
            if (_band != null) Object.Destroy(_band);
        }
    }
}
