#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    // Один набор треугольников на примерку. Обновляем только при движении костей тела или ткани.
    internal sealed class HairContacts
    {
        private readonly Transform _root, _left, _right;
        private readonly Transform[] _bones;
        private readonly Matrix4x4[] _bind, _pose;
        private readonly List<int> _used = new(), _triangles = new();
        private readonly List<(Vector3 point, int end)> _points = new();
        private readonly List<BoneWeight1> _weights = new();
        private readonly Vector3[] _posed;
        private readonly HairContactMap _map = new();
        private readonly Texture2D _surface;
        private static readonly int Contact = Shader.PropertyToID("_HairContact");
        private static readonly int Frame = Shader.PropertyToID("_HairFrame");
        private static readonly int Scale = Shader.PropertyToID("_ContactScale");

        public HairContacts(SkinnedMeshRenderer skin, Transform root, Transform left, Transform right,
            bool[] body, FabricDye dye)
        {
            _root = root;
            _left = left;
            _right = right;
            var mesh = skin.sharedMesh;
            _bones = skin.bones;
            _bind = mesh.bindposes;
            _pose = new Matrix4x4[_bind.Length];
            var vertices = mesh.vertices;
            var counts = mesh.GetBonesPerVertex();
            var weights = mesh.GetAllBoneWeights();
            var start = new int[vertices.Length+1];
            for (int i = 0; i < counts.Length; i++) start[i+1] = start[i] + counts[i];
            var remap = new int[vertices.Length];
            var active = new bool[_bind.Length];
            System.Array.Fill(remap, -1);
            int Point(int v)
            {
                if (remap[v] >= 0) return remap[v];
                for (int i = start[v]; i < start[v+1]; i++)
                {
                    var w = weights[i];
                    _weights.Add(w);
                    if (active[w.boneIndex]) continue;
                    active[w.boneIndex] = true;
                    _used.Add(w.boneIndex);
                }
                remap[v] = _points.Count;
                _points.Add((vertices[v], _weights.Count));
                return remap[v];
            }
            for (int i = 0; i < mesh.subMeshCount; i++)
            {
                bool top = dye.IsTop(i);
                var tri = mesh.GetTriangles(i);
                for (int t = 0; t < tri.Length; t += 3)
                {
                    int a = tri[t], b = tri[t+1], c = tri[t+2];
                    if (!top && !body[a] && !body[b] && !body[c]) continue;
                    _triangles.Add(Point(a));
                    _triangles.Add(Point(b));
                    _triangles.Add(Point(c));
                }
            }
            _posed = new Vector3[_points.Count];
            _surface = new Texture2D(HairContactMap.Size, HairContactMap.Size, TextureFormat.RGBAFloat, false, true)
            {
                name = "Shoulders and clothing", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
        }

        public void Update(List<Material> layers)
        {
            if (_used.Count == 0) return;
            Vector3 center = (_left.position + _right.position) * .5f;
            var frame = Matrix4x4.TRS(center, _root.rotation, Vector3.one).inverse;
            bool dirty = false;
            foreach (int i in _used)
            {
                var m = frame * _bones[i].localToWorldMatrix * _bind[i];
                for (int k = 0; k < 16; k++)
                    if (Mathf.Abs(m[k]-_pose[i][k]) > .0001f) { dirty = true; break; }
                if (dirty) break;
            }
            if (dirty)
            {
                foreach (int i in _used) _pose[i] = frame * _bones[i].localToWorldMatrix * _bind[i];
                int w = 0;
                for (int i = 0; i < _posed.Length; i++)
                {
                    var (point, end) = _points[i];
                    Vector3 p = Vector3.zero;
                    while (w < end)
                    {
                        var weight = _weights[w++];
                        p += _pose[weight.boneIndex].MultiplyPoint3x4(point) * weight.weight;
                    }
                    _posed[i] = p;
                }
                _map.Clear();
                for (int t = 0; t < _triangles.Count; t += 3)
                {
                    var a = _posed[_triangles[t]];
                    var b = _posed[_triangles[t+1]];
                    var c = _posed[_triangles[t+2]];
                    _map.Triangle(a.x,a.y,a.z, b.x,b.y,b.z, c.x,c.y,c.z);
                }
                _map.Drape();
                _surface.SetPixelData(_map.Pixels, 0);
                _surface.Apply(false, false);
            }
            foreach (var m in layers)
            {
                m.SetMatrix(Frame, frame);
                m.SetTexture(Contact, _surface);
                m.SetFloat(Scale, 1 / HairContactMap.Span);
            }
        }

        public void Release() => Object.Destroy(_surface);
    }
}
