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

        public void Bind(SkinnedMeshRenderer skin)
        {
            var shader = Shader.Find("Hidden/CharacterStudio/Strands");
            if (shader == null || !shader.isSupported) return;
            var materials = skin.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var m = materials[i];
                if (m == null || !Matches(m) || !m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null)
                    continue;
                bool edge = m.name.StartsWith("UMA3_Hair_2ndPass");
                var hair = new Material(shader) { name = "Studio " + m.name, renderQueue = edge ? 2995 : 2450 };
                var tone = m.GetColor("_BaseColor");
                hair.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));
                hair.SetTextureOffset("_BaseMap", m.GetTextureOffset("_BaseMap"));
                hair.SetTextureScale("_BaseMap", m.GetTextureScale("_BaseMap"));
                hair.SetColor("_BaseColor", tone);
                hair.SetColor("_RootColor", m.HasProperty("_RootColor") ? m.GetColor("_RootColor") : tone);
                hair.SetColor("_Tip_Color", m.HasProperty("_Tip_Color") ? m.GetColor("_Tip_Color") : tone);
                hair.SetFloat("_Fringe", edge ? 1 : 0);
                hair.SetFloat("_Write", edge ? 0 : 1);
                hair.SetFloat("_Coverage", edge ? 0 : 1);
                hair.SetFloat("_Src", (float)(edge ? BlendMode.SrcAlpha : BlendMode.One));
                hair.SetFloat("_Dst", (float)(edge ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                _owned.Add(hair);
                materials[i] = hair;
                changed = true;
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
                if (materials[i] == null || materials[i].shader.name != "Hidden/CharacterStudio/Strands") continue;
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
        }
    }
}
