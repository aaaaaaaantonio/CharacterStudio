#nullable enable
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CharacterStudio
{
    internal sealed class HairSurface
    {
        private readonly List<Material> _owned = new();

        public static bool Matches(Material m) => m.shader.name == "Shader Graphs/UMA3_HairShader_URP" ||
            (m.name.StartsWith("UMA3_Hair_SinglePass") && m.HasProperty("_BaseColor"));

        private readonly HashSet<(Renderer, int)> _brows = new();
        private readonly List<Material> _scalp = new();
        private readonly HairDynamics _motion = new(), _reviewMotion = new();
        public void ReviewStep(Transform head,float dt,Vector3 wind,bool reset)
        {
            if (_scalp.Count>0) _reviewMotion.Integrate(head,dt,!reset,wind);
        }

        public void ShowReview()
        {
            if (_scalp.Count==0) return;
            _contacts?.Update(_scalp);
            foreach (var m in _scalp) _reviewMotion.Apply(m,_lengths);
        }
        private Material? _lashes;
        private HairContacts? _contacts;
        private HairGeometry.Waves? _waves;
        public bool CanCurl => _waves?.Supported == true;
        private Vector4 _lengths;
        private bool _hidden;

        public void SetLength(FaceProfile profile, bool original)
        {
            if (!profile.Has("hairLength")) return;
            if (profile.Has("curlStrength")) _waves?.Update(profile.Read("curlStrength",original),profile.Read("curlCycles",original));
            float Read(string id) => profile.Read(id, original) * 2 - 1;
            _lengths = new Vector4(Read("hairLength"), Read("frontLength"), Read("sideLength"), Read("backLength"));
        }

        public void HideScalp(bool hideScalp)
        {
            if (_scalp.Count == 0) return;
            if (_hidden != hideScalp)
            {
                _hidden = hideScalp;
                foreach (var m in _scalp) m.SetFloat("_HideScalp",hideScalp ? 1 : 0);
            }
        }

        public void Animate(Transform head, float dt, bool enabled, Vector3 wind)
        {
            if (_scalp.Count == 0) return;
            _contacts?.Update(_scalp);
            _motion.Advance(head, dt, enabled, wind);
            foreach (var m in _scalp) _motion.Apply(m, _lengths);
        }

        public bool IsBrow(Renderer renderer, int slot) => _brows.Contains((renderer, slot));

        public void SetLashes(float density, float left, float right)
        {
            if (_lashes == null) return;
            _lashes.SetFloat("_Density", Mathf.Clamp01(density));
            _lashes.SetVector("_Lengths", new Vector4(left, right, 0, 0));
        }

        public void LashCenters(Vector3 left, Vector3 right)
        {
            if (_lashes == null) return;
            _lashes.SetVector("_LeftEye", left);
            _lashes.SetVector("_RightEye", right);
        }

        private enum Part : byte { Hair, Beard, Brow, Lash }

        public void Bind(SkinnedMeshRenderer skin, UMA.CharacterSystem.DynamicCharacterAvatar avatar, Dictionary<string, Transform> bones, FabricDye? dye)
        {
            var shader = Shader.Find("Hidden/CharacterStudio/Strands");
            if (shader == null || !shader.isSupported) return;
            var lashShader = Shader.Find("Hidden/CharacterStudio/Lashes");
            var mesh = skin.sharedMesh;
            if (mesh == null || !mesh.isReadable || !mesh.HasVertexAttribute(VertexAttribute.TexCoord0)) return;
            var materials = skin.sharedMaterials;
            // После уточнения исходные вершины остаются на своих местах.
            var head = bones["Head"];
            var body = dye == null ? System.Array.Empty<bool>() : new bool[mesh.vertexCount];
            var parts = new Part[mesh.vertexCount];
            foreach (var slot in avatar.umaRecipe.GetAllSlots())
            {
                if (slot?.asset?.meshData == null) continue;
                string id = slot.slotName;
                int start = Mathf.Max(0, slot.vertexOffset);
                int end = Mathf.Min(parts.Length, slot.vertexOffset + slot.asset.meshData.vertexCount);
                if (dye != null && start < end &&
                    (id.StartsWith("UMA30_Body_UDIM1002") || id.StartsWith("UMA30_Body_UDIM1005")))
                    System.Array.Fill(body, true, start, end-start);
                Part kind = id == "UMA30_Eyelashes" ? Part.Lash :
                    id.StartsWith("Beard_") ? Part.Beard :
                    id == "UMA30_Eyebrows" || id.StartsWith("Eyebrows_") ? Part.Brow : Part.Hair;
                if (kind == Part.Hair) continue;
                for (int v = start; v < end; v++) parts[v] = kind;
            }
            var strips = new List<int>();
            bool layout = dye != null && !mesh.HasVertexAttribute(VertexAttribute.TexCoord4);
            bool shape = layout && !mesh.HasVertexAttribute(VertexAttribute.TexCoord5) &&
                !mesh.HasVertexAttribute(VertexAttribute.TexCoord6) &&
                mesh.HasVertexAttribute(VertexAttribute.Normal) && mesh.HasVertexAttribute(VertexAttribute.Tangent);
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m == null || i >= mesh.subMeshCount) continue;
                bool lashes = m.shader.name == "Lit/LitShaderAlpha";
                bool flatBrow = m.shader.name == "Universal Render Pipeline/Lit" &&
                    m.name.StartsWith("UMA_SRP_DiffuseAlpha_URP") && m.HasProperty("_BaseColor");
                if (!Matches(m) && !lashes && !flatBrow) continue;
                var triangles = mesh.GetTriangles(i);
                if (triangles.Length == 0) continue;
                Part kind = parts[triangles[0]];
                if (flatBrow)
                {
                    // Красим только отдельную сетку бровей. Другие части могут делить тот же атлас.
                    if (System.Array.TrueForAll(triangles, v => parts[v] == Part.Brow)) _brows.Add((skin, i));
                    continue;
                }
                if (lashes)
                {
                    if (kind != Part.Lash || lashShader == null || !lashShader.isSupported) continue;
                    _lashes = new Material(lashShader) { name = "Studio lashes" };
                    _owned.Add(_lashes);
                    materials[i] = _lashes;
                    changed = true;
                    continue;
                }
                if (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null) continue;
                bool edge = m.name.StartsWith("UMA3_Hair_2ndPass");
                bool facial = kind == Part.Beard || kind == Part.Brow;
                bool soft = edge || facial;
                if (layout && !soft) strips.AddRange(triangles);
                var hair = new Material(shader) { name = "Studio " + m.name, renderQueue = facial ? 2991 : edge ? 2995 : 2450 };
                var tone = m.GetColor("_BaseColor");
                hair.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
                hair.SetTextureOffset("_BaseMap", m.GetTextureOffset("_BaseMap"));
                hair.SetTextureScale("_BaseMap", m.GetTextureScale("_BaseMap"));
                hair.SetColor("_BaseColor", tone);
                hair.SetColor("_RootColor", m.HasProperty("_RootColor") ? m.GetColor("_RootColor") : tone);
                hair.SetColor("_Tip_Color", m.HasProperty("_Tip_Color") ? m.GetColor("_Tip_Color") : tone);
                hair.SetFloat("_Fringe", edge ? 1 : 0);
                hair.SetFloat("_Facial", kind == Part.Brow ? 2 : facial ? 1 : 0);
                hair.SetFloat("_Layout", layout && !facial ? 1 : 0);
                if (shape && !facial)
                {
                    _scalp.Add(hair);
                    hair.SetFloat("_Shaped", 1);
                }
                hair.SetFloat("_Write", soft ? 0 : 1);
                hair.SetFloat("_Coverage", soft ? 0 : 1);
                hair.SetFloat("_Src", (float)(soft ? BlendMode.SrcAlpha : BlendMode.One));
                hair.SetFloat("_Dst", (float)(soft ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                if (kind == Part.Brow) _brows.Add((skin, i));
                _owned.Add(hair);
                materials[i] = hair;
                changed = true;
            }
            if (strips.Count > 0)
            {
                var uv = mesh.uv;
                var flat = new float[uv.Length * 2];
                for (int i = 0; i < uv.Length; i++)
                {
                    flat[i*2] = uv[i].x;
                    flat[i*2+1] = uv[i].y;
                }
                var islands = StrandLayout.Build(flat, strips.ToArray());
                var coords = new Vector4[islands.Length];
                for (int i = 0; i < coords.Length; i++)
                {
                    var c = islands[i];
                    coords[i] = new Vector4(c.Across, c.Along, c.Seed, c.Width);
                }
                mesh.SetUVs(4, coords);
                if (shape)
                {
                    _waves = HairGeometry.Shape(skin, avatar.transform, head, islands);
                    if (CanCurl) foreach (var m in _scalp) m.SetFloat("_WaveMap",1);
                    if (bones.TryGetValue("LeftArm", out var left) && bones.TryGetValue("RightArm", out var right))
                        _contacts = new HairContacts(skin, avatar.transform, left, right, body, dye!);
                }
            }
            if (changed) skin.sharedMaterials = materials;
        }

        // За один проход строим локальную карту близости прядей. Шаг 3 мм, глубина по оси лица.
        public static void Shade(Mesh mesh, Material[] materials, List<Vector4> points, List<int> face)
        {
            const int columns = 75, rows = 90;
            var depth = new float[columns * rows];
            int Cell(float v) => Mathf.RoundToInt(v / 3);
            var seen = new bool[points.Count];
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null || materials[i].shader.name != "Hidden/CharacterStudio/Strands" ||
                    materials[i].GetFloat("_Facial") > 0) continue;
                foreach (int v in mesh.GetTriangles(i))
                {
                    if (seen[v]) continue;
                    seen[v] = true;
                    Vector4 p = points[v];
                    int x = Cell(p.x) + 37, y = Cell(p.y) + 25;
                    if (x < 0 || x >= columns || y < 0 || y >= rows) continue;
                    depth[y*columns+x] = Mathf.Max(depth[y*columns+x], p.z);
                }
            }

            foreach (int v in face)
            {
                if (seen[v]) continue;
                seen[v] = true;
                var p = points[v];
                int x = Cell(p.x) + 37, y = Cell(p.y) + 25;
                float coverage = 0;
                for (int dy = -3; dy <= 6; dy++)
                    for (int dx = -5; dx <= 5; dx++)
                    {
                        if (x+dx < 0 || x+dx >= columns || y+dy < 0 || y+dy >= rows) continue;
                        float z = depth[(y+dy)*columns+x+dx] - p.z;
                        if (z < -6) continue;
                        float distance = dx*dx + (dy-1)*(dy-1) + Mathf.Max(z,0)*.28f;
                        coverage += Mathf.Max(0, 1 - .034f*distance);
                    }
                p.w = Mathf.Clamp01(coverage / 20);
                points[v] = p;
            }
        }

        public void Release()
        {
            foreach (var m in _owned) Object.Destroy(m);
            _owned.Clear();
            _brows.Clear();
            _scalp.Clear();
            _waves = null;
            _contacts?.Release();
            _contacts = null;
        }
    }
}
