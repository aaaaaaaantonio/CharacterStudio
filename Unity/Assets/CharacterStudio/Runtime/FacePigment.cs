#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    // Координаты пигмента привязаны к нейтральной поверхности, поэтому движутся с кожей.
    internal sealed class FacePigment
    {
        private readonly StudioAvatar _actor;
        private readonly Vector4[] _layers = new Vector4[3 * SkinLayers.Count];
        private SkinnedMeshRenderer? _surface;
        private Material? _material, _cornea;

        private void UpdateLids(Vector3 up, float blink, Vector3 left, Vector3 right)
        {
            if (_cornea == null) return;
            _cornea.SetVector("_Lid", new Vector4(up.x, up.y, up.z, blink));
            _cornea.SetVector("_Left", left);
            _cornea.SetVector("_Right", right);
        }
        private Mesh? _mesh;

        public FacePigment(StudioAvatar actor) => _actor = actor;

        // Пропускаем посторонние участки общего атласа. Отрицательный W обозначает внутреннюю поверхность рта.
        private static void AddMouth(UMA.CharacterSystem.DynamicCharacterAvatar avatar, Mesh mesh, Material[] materials,
            List<Vector4> coordinates, List<int> indices)
        {
            foreach (var slot in avatar.umaRecipe.GetAllSlots())
            {
                if (slot?.asset?.meshData == null || slot.slotName != "UMA30_InnerMouth") continue;
                int start = slot.vertexOffset;
                int count = slot.asset.meshData.vertexCount;
                if (start < 0 || count <= 0 || count > coordinates.Count - start) return;
                int end = start + count;
                bool Inside(int v) => v >= start && v < end;
                for (int v = start; v < end; v++)
                {
                    var point = coordinates[v];
                    point.w = -1;
                    coordinates[v] = point;
                }
                for (int i = 0; i < materials.Length && i < mesh.subMeshCount; i++)
                {
                    if (materials[i] == null || materials[i].shader.name != "Shader Graphs/UMA3_Lit(Metal)") continue;
                    var triangles = mesh.GetTriangles(i);
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        if (!Inside(triangles[t]) || !Inside(triangles[t+1]) || !Inside(triangles[t+2])) continue;
                        indices.Add(triangles[t]);
                        indices.Add(triangles[t+1]);
                        indices.Add(triangles[t+2]);
                    }
                }
                return;
            }
        }

        public void Create(UMA.CharacterSystem.DynamicCharacterAvatar avatar)
        {
            var skin = _actor.Skin;
            var shader = Shader.Find("Hidden/CharacterStudio/Pigment");
            if (shader == null || !skin.sharedMesh.isReadable) return;
            var baked = new Mesh();
            skin.BakeMesh(baked);
            var vertices = baked.vertices;
            Object.Destroy(baked);
            var local = Quaternion.Inverse(_actor.Root.rotation);
            var coordinates = new List<Vector4>(vertices.Length);
            foreach (var vertex in vertices)
                coordinates.Add(local * (skin.transform.TransformPoint(vertex) - _actor.Head.position) * 1000);
            var indices = new List<int>();
            var eyes = new List<int>();
            var materials = skin.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                if (materials[i].shader.name == "UMA/URP/Eye Iris") eyes.AddRange(skin.sharedMesh.GetTriangles(i));
                if (materials[i].shader.name != "UMA/URP/Realistic Skin SSS") continue;
                var triangles = skin.sharedMesh.GetTriangles(i);
                for (int k = 0; k < triangles.Length; k += 3)
                {
                    Vector4 p = coordinates[triangles[k]];
                    if (Mathf.Abs(p.x) > 85 || p.y < -58 || p.y > 160 || p.z < 45) continue;
                    indices.Add(triangles[k]);
                    indices.Add(triangles[k + 1]);
                    indices.Add(triangles[k + 2]);
                }
            }
            if (indices.Count == 0) return;
            HairSurface.Shade(skin.sharedMesh, materials, coordinates, indices);
            AddMouth(avatar, skin.sharedMesh, materials, coordinates, indices);
            _mesh = Object.Instantiate(skin.sharedMesh);
            _mesh.name = "Studio pigment skin";
            _mesh.subMeshCount = 0;
            _mesh.subMeshCount = 1;
            _mesh.SetTriangles(indices, 0, false);
            _mesh.SetUVs(2, coordinates);
            _material = new Material(shader);
            var go = new GameObject("Studio pigment") { layer = skin.gameObject.layer };
            go.transform.SetParent(skin.transform, false);
            _surface = go.AddComponent<SkinnedMeshRenderer>();
            _surface.sharedMesh = _mesh;
            _surface.bones = skin.bones;
            _surface.rootBone = skin.rootBone;
            _surface.localBounds = skin.localBounds;
            var eyeShader = Shader.Find("Hidden/CharacterStudio/Cornea");
            if (eyeShader != null && eyes.Count > 0)
            {
                _mesh.subMeshCount = 2;
                _mesh.SetTriangles(eyes, 1, false);
                _cornea = new Material(eyeShader);
                _actor.Rig.LidPose += UpdateLids;
                _surface.sharedMaterials = new[] { _material, _cornea };
            }
            else _surface.sharedMaterial = _material;
            _surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Apply(FaceProfile profile, bool original, bool hideScalp)
        {
            float Value(string id) => profile.Read(id, original);
            var marks = new Vector4(Value("freckles"), Value("blemish"), Value("liner"), Value("scar"));
            float age = Value("age");
            if (_surface == null || _material == null) return;
            if (_cornea != null) _cornea.SetFloat("_Glint", Value("catchLight"));

            Color Pigment(ToneChannel channel, float amount)
            {
                Color tone = _actor.Palette.Display(profile, channel, original);
                tone.a = amount;
                return tone;
            }

            var root = !original && profile.Rgb(ToneChannel.Roots) >= 0 ? ToneChannel.Roots : ToneChannel.Hair;
            _material.SetColor("_Hairline", Pigment(root, hideScalp ? 0 : 1));
            _material.SetColor("_Lips", Pigment(ToneChannel.Lips, Value("lipPigment")));
            _material.SetColor("_Blush", Pigment(ToneChannel.Blush, Value("blush")));
            _material.SetColor("_Shadow", Pigment(ToneChannel.Shadow, Value("eyeShadow")));
            var brows = Value("linkBrows") > .5f ? ToneChannel.Hair : ToneChannel.Brows;
            _material.SetColor("_Brows", Pigment(brows, !original && profile.Tone(brows) > 0 ? 1 : 0));
            _material.SetVector("_Marks", marks);
            for (int i=0; i<SkinLayers.Count; ++i)
            {
                var layer = SkinLayers.Read(profile,i,original);
                float theta = (layer.Angle-.5f) * 2 * Mathf.PI;
                _layers[3*i] = new Vector4((layer.Left ? -1 : 1) * (18 + layer.X * 34),
                    12 + layer.Y * 31, 2 + layer.Size * 8, (int)layer.Pattern);
                _layers[3*i+1] = new Vector4(Mathf.Cos(theta),Mathf.Sin(theta),layer.Visible ? layer.Opacity : 0,0);
                _layers[3*i+2] = PortraitPalette.Unpack(layer.Rgb);
            }
            _material.SetVectorArray("_Layers",_layers);
            _material.SetVector("_Age", new Vector4(age, Value("spot"), 2 * Value("lipColor") - 1, 0));
        }

        public void Release()
        {
            _actor.Rig.LidPose -= UpdateLids;
            if (_cornea != null) Object.Destroy(_cornea);
            if (_surface != null) Object.Destroy(_surface.gameObject);
            if (_material != null) Object.Destroy(_material);
            if (_mesh != null) Object.Destroy(_mesh);
        }
    }
}
