#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    // Координаты относятся к текущей копии модели. Скелет, веса и развёртка атласа сохраняются.
    internal static class HairGeometry
    {
        private struct Strip
        {
            public Vector3 Root, Tip, Direction;
            public float Zone, Facing;
            public int Roots, Tips;
            public float Length;
        }

        // Вычисляем профиль кожи в верхней части головы. Координаты в системе персонажа.
        private sealed class Crown
        {
            private const int Size = 43;
            private readonly float[] _profile = new float[Size*Size];
            private readonly Vector3 _up;

            private static int Cell(float x) => Mathf.RoundToInt(x/.006f) + Size/2;

            public Crown(SkinnedMeshRenderer skin, Transform root, Transform head, Vector3[] positions)
            {
                var mesh = skin.sharedMesh;
                int index = System.Array.IndexOf(skin.bones, head);
                if (index < 0 || index >= mesh.bindposes.Length) return;
                _up = mesh.bindposes[index].inverse.MultiplyVector(head.InverseTransformDirection(root.up)).normalized;
                var materials = skin.sharedMaterials;
                for (int i = 0; i < materials.Length && i < mesh.subMeshCount; i++)
                {
                    if (materials[i] == null || materials[i].shader.name != "UMA/URP/Realistic Skin SSS") continue;
                    foreach (int v in mesh.GetTriangles(i))
                    {
                        Vector3 p = positions[v];
                        if (p.y < .13f) continue;
                        int x = Cell(p.x), z = Cell(p.z);
                        if (x < 0 || x >= Size || z < 0 || z >= Size) continue;
                        _profile[z*Size+x] = Mathf.Max(_profile[z*Size+x],p.y);
                    }
                }
            }

            public Vector3 Fit(Vector3 p)
            {
                if (p.y <= .13f) return Vector3.zero;
                int x = Cell(p.x), z = Cell(p.z);
                float support = 0;
                for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        if (x+dx < 0 || z+dz < 0 || x+dx >= Size || z+dz >= Size) continue;
                        float height = _profile[(z+dz)*Size+x+dx];
                        support = Mathf.Max(support, height - .00081f*(dx*dx + dz*dz));
                    }
                float lift = Mathf.Clamp(support + .0041f - p.y, 0, .009f);
                return _up * (lift * Mathf.InverseLerp(.13f,.164f,p.y));
            }
        }

        // Смещение в координатах головы. Пересчёт нужен лишь при смене формы, а не при каждом кадре ветра.
        public sealed class Waves
        {
            private readonly Mesh _mesh;
            private readonly Vector3[] _delta;
            private readonly Quaternion _toHead;
            private readonly List<(int vertex, float along, float phase, float limit, float radius)> _points = new();
            private float _strength, _frequency;
            public bool Supported => _points.Count > 0;

            public Waves(Mesh mesh, Quaternion toHead)
            {
                _mesh = mesh;
                _toHead = toHead;
                _delta = new Vector3[mesh.vertexCount];
                _mesh.SetUVs(7, _delta);
            }

            public void Add(int i, StrandLayout card, float limit, float length, Vector3 center)
            {
                if (limit == 0 || card.Along <= .12f) return;
                // Общая ось сохраняет ширину ленты. У виска радиус меньше, у хвоста — свободный.
                float free = Mathf.Max(Mathf.InverseLerp(.112f, -.032f, center.y),
                    Mathf.InverseLerp(.126f, .192f, -center.z));
                float radius = Mathf.Min(.023f, length * .078f) * (.17f + .83f*free*free);
                _points.Add((i, card.Along, card.Seed * .38f, limit, radius));
            }

            public void Update(float strength, float frequency)
            {
                if (!Supported || strength == _strength && (strength == 0 || _frequency == frequency)) return;
                _strength = strength;
                _frequency = frequency;
                float cycles = Mathf.Lerp(.75f, 2.5f, frequency);
                foreach (var p in _points)
                {
                    float turns = Mathf.Min(cycles, p.limit);
                    float dx = StrandLayout.Curl(p.along, strength, turns, p.phase);
                    float dz = StrandLayout.Curl(p.along, strength, turns, p.phase + .25f);
                    _delta[p.vertex] = _toHead * new Vector3(dx, 0, dz * .82f) * p.radius;
                }
                _mesh.SetUVs(7, _delta);
            }
        }

        public static Waves? Shape(SkinnedMeshRenderer skin, Transform root, Transform head, StrandLayout[] layout)
        {
            var mesh = skin.sharedMesh;
            var baked = new Mesh();
            skin.BakeMesh(baked);
            var positions = baked.vertices;
            Object.Destroy(baked);
            var local = Quaternion.Inverse(root.rotation);
            for (int i = 0; i < positions.Length; i++)
                positions[i] = local * (skin.transform.TransformPoint(positions[i]) - head.position);
            var crownFit = new Crown(skin, root, head, positions);
            var strips = new Dictionary<int, Strip>();
            for (int i = 0; i < layout.Length; i++)
            {
                var c = layout[i];
                if (c.Width <= 0) continue;
                if (c.Along > .1f && c.Along < .9f) continue;
                strips.TryGetValue(c.Island, out var strip);
                if (c.Along < .5f) { strip.Root += positions[i]; strip.Roots++; }
                else { strip.Tip += positions[i]; strip.Tips++; }
                strips[c.Island] = strip;
            }
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            var weights = new Vector4[layout.Length];
            var guides = new Vector3[layout.Length];
            var toHead = Quaternion.Inverse(head.rotation) * root.rotation;
            var waves = mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord7) ? null : new Waves(mesh,toHead);
            var limits = StrandLayout.CycleLimits(layout);
            for (int i = 0; i < layout.Length; i++)
            {
                var c = layout[i];
                if (c.Width <= 0 || !strips.TryGetValue(c.Island, out var strip)) continue;
                if (strip.Roots == 0 || strip.Tips == 0) continue;
                if (strip.Length == 0)
                {
                    var end = strip.Tip / strip.Tips;
                    var axis = end - strip.Root / strip.Roots;
                    strip.Length = Mathf.Max(.00001f, axis.magnitude);
                    // Переход через виски плавный, все вершины одной пряди получают одну поправку.
                    float sideWidth = Mathf.Max(.025f, Mathf.Abs(end.x) * .68f);
                    strip.Zone = Mathf.Clamp((end.z - .028f) / sideWidth, -1, 1);
                    strip.Facing = end.z > .025f ? 1 : -1;
                    float hanging = Mathf.InverseLerp(.045f, -.065f, end.y);
                    strip.Direction = toHead * Vector3.Lerp(axis.normalized, Vector3.down, .84f*hanging).normalized;
                    strips[c.Island] = strip;
                }
                float t = c.Along, x = c.Across * 2 - 1;
                Vector3 p = positions[i];
                float side = Mathf.InverseLerp(.044f, .072f, Mathf.Abs(p.x));
                float line = Mathf.InverseLerp(.101f - side*.044f, .12f - side*.044f, p.y) *
                    Mathf.InverseLerp(.041f, .082f, p.z) * (1 - Mathf.InverseLerp(.147f,.174f,p.y));
                // Пучок и короткие пряди прилегают к черепу. Свободная длина ниже ушей подвижнее.
                float free = Mathf.InverseLerp(.108f, -.024f, p.y);
                weights[i] = new Vector4(HairMotion.Flex(t, strip.Length) * (.08f + .92f*free), line, strip.Zone, strip.Facing);
                vertices[i] += crownFit.Fit(p);
                if (t <= .12f) continue;
                waves?.Add(i, c, limits[c.Island], strip.Length,
                    Vector3.Lerp(strip.Root / strip.Roots, strip.Tip / strip.Tips, t));
                float seed = c.Seed;
                float phase = seed * 31.7f;
                float length = Mathf.Min(.24f, strip.Length);
                float reach = Mathf.InverseLerp(.12f, 1f, t);
                guides[i] = strip.Direction * (Mathf.Min(.32f, strip.Length) * (.31f+.69f*free) * reach * reach);
                float bend = Mathf.SmoothStep(0, 1, (t-.12f)/.88f);
                float tip = Mathf.SmoothStep(0, 1, (t-.66f)/.34f);
                float arch = Mathf.Sin((t-.12f) * (Mathf.PI/.88f));
                float crown = Mathf.Max(0, 1-x*x);
                var n = normals[i];
                Vector3 across = ((Vector3)tangents[i]).normalized;
                Vector3 flow = Vector3.Cross(n, across) * -tangents[i].w;
                // Выпуклое сечение, плавный боковой изгиб и разная длина концов.
                float round = (.004f + .008f*seed) * crown * arch;
                float sway = .017f * Mathf.Sin(phase + 4.7f*t) * bend;
                float taper = x * (.004f+.006f*seed) * tip;
                float trim = (.039f * (seed-.53f) - .009f * x*x + .006f*x*Mathf.Sin(phase)) * tip;
                vertices[i] += length * (n * round + across * (sway - taper) + flow * trim);
            }
            mesh.vertices = vertices;
            mesh.SetUVs(5, weights);
            mesh.SetUVs(6, guides);
            var bounds = skin.localBounds;
            bounds.Expand(.38f);
            skin.localBounds = bounds;
            return waves;
        }
    }
}
