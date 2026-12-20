#nullable enable
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace CharacterStudio
{
    // Одна итерация на копии после деления материалов. Исходные индексы UMA остаются на месте.
    internal static class PortraitMesh
    {
        public static void Refine(SkinnedMeshRenderer skin, Transform head, Transform root, HashSet<Material> headSkin)
        {
            var mesh = skin.sharedMesh;
            if (mesh.blendShapeCount != 0 || !mesh.HasVertexAttribute(VertexAttribute.Normal) ||
                !mesh.HasVertexAttribute(VertexAttribute.Tangent) || mesh.GetBonesPerVertex().Length == 0) return;
            // Объединение двух списков должно помещаться в один байт.
            foreach (var count in mesh.GetBonesPerVertex()) if (count > 127) return;
            for (int k = 0; k < 8; k++)
                if (mesh.HasVertexAttribute(VertexAttribute.TexCoord0 + k) &&
                    mesh.GetVertexAttributeDimension(VertexAttribute.TexCoord0 + k) > 2) return;

            var baked = new Mesh();
            skin.BakeMesh(baked);
            var positions = baked.vertices;
            Object.Destroy(baked);
            var local = Quaternion.Inverse(root.rotation);
            for (int i = 0; i < positions.Length; i++)
                positions[i] = local * (skin.transform.TransformPoint(positions[i]) - head.position);

            var points = new List<Vector3>(mesh.vertices);
            var normals = new List<Vector3>(mesh.normals);
            var tangents = new List<Vector4>(mesh.tangents);
            var counts = new List<byte>(mesh.GetBonesPerVertex().ToArray());
            var weights = new List<BoneWeight1>(mesh.GetAllBoneWeights().ToArray());
            var offset = new int[points.Count + 1];
            for (int i = 0; i < points.Count; i++) offset[i+1] = offset[i] + counts[i];
            var colors = new List<Color>(mesh.colors);
            var maps = new List<Vector2>[8];
            for (int i = 0; i < maps.Length; i++) mesh.GetUVs(i, maps[i] = new List<Vector2>());
            var mids = new Dictionary<(int, int), int>();
            var faces = new int[mesh.subMeshCount][];
            var materials = skin.sharedMaterials;

            int Mid(int a, int b, bool hair)
            {
                var key = Key(a, b);
                if (mids.TryGetValue(key, out int index)) return index;
                index = points.Count;
                mids.Add(key, index);
                var edge = points[b] - points[a];
                var na = normals[a];
                var nb = normals[b];
                var normal = (na + nb).normalized;
                float lift = SurfaceDetail.Lift(Vector3.Dot(edge,na), Vector3.Dot(edge,nb),
                    Vector3.Dot(na,nb), hair ? .0017f : .00047f);
                points.Add((points[a] + points[b]) * .5f + normal * lift);
                normals.Add(normal.sqrMagnitude > .5f ? normal : na);
                var t = (tangents[a] + tangents[b]) * .5f;
                t.w = tangents[key.Item1].w;
                tangents.Add(t);
                counts.Add(Mix(weights, offset, a, b));
                if (colors.Count > 0) colors.Add((colors[a] + colors[b]) * .5f);
                foreach (var map in maps) if (map.Count > 0) map.Add((map[a] + map[b]) * .5f);
                return index;
            }

            bool OnFace(int v)
            {
                var p = positions[v];
                return p.y > -.052f && p.y < .17f && p.z > -.042f && Mathf.Abs(p.x) < .113f;
            }
            for (int i = 0; i < faces.Length; i++)
            {
                var src = faces[i] = mesh.GetTriangles(i);
                if (materials[i] == null) continue;
                bool hair = HairSurface.Matches(materials[i]);
                if (!hair && materials[i].shader.name != "UMA/URP/Realistic Skin SSS") continue;
                // На границе кожи с соседним участком оставляем ребро исходной длины.
                var seen = new HashSet<(int,int)>();
                var shared = new HashSet<(int,int)>();
                if (!hair)
                {
                    for (int j = 0; j < src.Length; j += 3)
                    {
                        if (!OnFace(src[j]) || !OnFace(src[j+1]) || !OnFace(src[j+2])) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            var key = Key(src[j+k], src[j+(k+1)%3]);
                            if (!seen.Add(key)) shared.Add(key);
                        }
                    }
                    if (shared.Count == 0) continue;
                    headSkin.Add(materials[i]);
                }
                int Split(int a, int b) => hair || shared.Contains(Key(a,b)) ? Mid(a,b,hair) : -1;
                var dst = new List<int>(src.Length * 4);
                void Tri(int x, int y, int z) { dst.Add(x); dst.Add(y); dst.Add(z); }
                for (int j = 0; j < src.Length; j += 3)
                {
                    int a = src[j], b = src[j+1], c = src[j+2];
                    int ab = Split(a,b), bc = Split(b,c), ca = Split(c,a);
                    if (ab < 0 && bc < 0 && ca < 0) { Tri(a,b,c); continue; }
                    if (ab >= 0 && bc >= 0 && ca >= 0)
                    {
                        Tri(a,ab,ca); Tri(ab,b,bc); Tri(ca,bc,c); Tri(ab,bc,ca);
                        continue;
                    }
                    // Разворачиваем треугольник, чтобы начало цепочки делений было на первом ребре.
                    while (ab < 0 || ca >= 0)
                    {
                        (a,b,c) = (b,c,a);
                        (ab,bc,ca) = (bc,ca,ab);
                    }
                    Tri(a,ab,c);
                    if (bc < 0) Tri(ab,b,c);
                    else { Tri(ab,b,bc); Tri(ab,bc,c); }
                }
                faces[i] = dst.ToArray();
            }

            if (mids.Count == 0) return;
            if (points.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            using var perVertex = new NativeArray<byte>(counts.ToArray(), Allocator.Temp);
            using var influences = new NativeArray<BoneWeight1>(weights.ToArray(), Allocator.Temp);
            mesh.SetBoneWeights(perVertex, influences);
            if (colors.Count > 0) mesh.SetColors(colors);
            for (int i = 0; i < maps.Length; i++)
                if (maps[i].Count > 0) mesh.SetUVs(i, maps[i]);
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i, false);
            mesh.RecalculateBounds();
        }

        private static (int, int) Key(int a, int b) => a < b ? (a,b) : (b,a);

        // Не отбрасываем пятую и следующие кости век, щёк и губ.
        private static byte Mix(List<BoneWeight1> weights, int[] offset, int a, int b)
        {
            int first = weights.Count;
            void Append(int vertex)
            {
                for (int i = offset[vertex]; i < offset[vertex+1]; i++)
                {
                    var item = weights[i];
                    item.weight *= .5f;
                    int j = first;
                    while (j < weights.Count && weights[j].boneIndex != item.boneIndex) j++;
                    if (j == weights.Count) weights.Add(item);
                    else
                    {
                        item.weight += weights[j].weight;
                        weights[j] = item;
                    }
                }
            }
            Append(a);
            Append(b);
            for (int i = first + 1; i < weights.Count; i++)
            {
                var item = weights[i];
                int j = i;
                while (j > first && weights[j-1].weight < item.weight)
                {
                    weights[j] = weights[j-1];
                    j--;
                }
                weights[j] = item;
            }
            return (byte)(weights.Count - first);
        }
    }
}
