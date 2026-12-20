#nullable enable
using System.Collections.Generic;
using UnityEngine;

namespace CharacterStudio
{
    // Координаты пигмента привязаны к нейтральной поверхности, поэтому движутся с кожей.
    internal sealed class FacePigment
    {
        private readonly StudioAvatar _actor;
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

        public void Create()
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
            _mesh = Object.Instantiate(skin.sharedMesh);
            _mesh.name = "Studio pigment skin";
            _mesh.subMeshCount = 0;
            _mesh.subMeshCount = 1;
            _mesh.SetTriangles(indices, 0, false);
            HairSurface.Shade(skin.sharedMesh, materials, coordinates, indices);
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

        public void Apply(FaceProfile profile, bool original)
        {
            float Value(string id) => profile.Read(id, original);
            var marks = new Vector4(Value("freckles"), Value("blemish"), Value("liner"), Value("scar"));
            float decal = Value("decal");
            float age = Value("age");
            if (_surface == null || _material == null) return;
            if (_cornea != null) _cornea.SetFloat("_Glint", Value("catchLight"));

            Color Pigment(ToneChannel channel, float amount)
            {
                Color tone = _actor.Palette.Display(profile, channel, original);
                tone.a = amount;
                return tone;
            }

            _material.SetColor("_Lips", Pigment(ToneChannel.Lips, Value("lipPigment")));
            _material.SetColor("_Blush", Pigment(ToneChannel.Blush, Value("blush")));
            _material.SetColor("_Shadow", Pigment(ToneChannel.Shadow, Value("eyeShadow")));
            _material.SetColor("_Brows", Pigment(ToneChannel.Brows, !original && profile.Rgb(ToneChannel.Brows) >= 0 ? 1 : 0));
            _material.SetVector("_Marks", marks);
            _material.SetVector("_Decal", new Vector4(decal, 18 + Value("decalX") * 34,
                12 + Value("decalY") * 31, 2 + Value("decalSize") * 8));
            _material.SetVector("_Age", new Vector4(age, Value("spot"), Value("lash"), 2 * Value("lipColor") - 1));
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
