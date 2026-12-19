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

        public static string Name(ToneChannel channel, int index) =>
            index == 0 ? "Исходный" : Shades[(int)channel][index - 1].Name;
        public static Color Sample(ToneChannel channel, int index) => Shades[(int)channel][index - 1].Chip;

        private readonly List<(Renderer renderer, int slot, Material material, ToneChannel channel)> _slots = new();
        private readonly MaterialPropertyBlock _block = new();
        private readonly int[] _current = { -1, -1, -1 };

        public PortraitPalette(Transform root)
        {
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) continue;
                    ToneChannel channel;
                    if (material.shader.name == "UMA/URP/Realistic Skin SSS") channel = ToneChannel.Skin;
                    else if (material.shader.name == "UMA/URP/Eye Iris") channel = ToneChannel.Eyes;
                    else if (material.shader.name == "Shader Graphs/UMA3_HairShader_URP" ||
                        (material.name.StartsWith("UMA3_Hair_SinglePass") && material.HasProperty("_BaseColor")))
                        channel = ToneChannel.Hair;
                    else continue;
                    _slots.Add((renderer, i, material, channel));
                }
            }
        }

        public bool Available(ToneChannel channel)
        {
            foreach (var slot in _slots) if (slot.channel == channel) return true;
            return false;
        }

        public void Apply(FaceProfile profile, bool original)
        {
            for (int i = 0; i < _current.Length; i++)
            {
                var channel = (ToneChannel)i;
                int index = original ? 0 : profile.Tone(channel);
                if (_current[i] == index) continue;
                _current[i] = index;
                foreach (var (renderer, slot, material, kind) in _slots)
                {
                    if (kind != channel) continue;
                    // Общие материалы не меняем. Сохраняем чужие свойства каждого подмеша.
                    renderer.GetPropertyBlock(_block, slot);
                    Color tint = index == 0 ? Color.white : Shades[i][index - 1].Tint;
                    if (channel == ToneChannel.Skin)
                    {
                        _block.SetColor("_Base_Color", index == 0 ? material.GetColor("_Base_Color") : tint);
                        _block.SetVector("_Smoothness_Remap", new Vector4(.14f, .49f, 0, 0));
                        _block.SetFloat("_OilSmoothness", .56f);
                    }
                    else if (channel == ToneChannel.Hair)
                    {
                        _block.SetColor("_BaseColor", index == 0 ? material.GetColor("_BaseColor") : tint);
                        if (material.HasProperty("_Tip_Color"))
                        {
                            _block.SetColor("_RootColor", index == 0 ? material.GetColor("_RootColor") :
                                Color.Lerp(tint, Color.black, .27f));
                            _block.SetColor("_Tip_Color", index == 0 ? material.GetColor("_Tip_Color") :
                                Color.Lerp(tint, new Color(.93f, .8f, .66f), .06f));
                            _block.SetFloat("_SpecularMultiplier", .31f);
                            _block.SetFloat("_Smoothness", .255f);
                        }
                    }
                    else
                    {
                        var iris = index == 0 ? material.GetColor("_Tint1_0") : tint;
                        // У стандартного пресета почти чёрная заглушка скрывает волокна радужки.
                        bool plain = iris.maxColorComponent < .12f;
                        if (plain) iris = new Color(.48f, .39f, .25f);
                        _block.SetColor("_Tint1_0", iris);
                        _block.SetColor("_IrisInnerColor", index == 0 && !plain ? material.GetColor("_IrisInnerColor") :
                            new Color(.66f, .44f, .22f, .62f));
                        _block.SetColor("_IrisLimbalColor", index == 0 && !plain ? material.GetColor("_IrisLimbalColor") :
                            new Color(iris.r * .36f, iris.g * .38f, iris.b * .42f, .89f));
                        _block.SetFloat("_Smoothness", .68f);
                    }
                    renderer.SetPropertyBlock(_block, slot);
                }
            }
        }
    }
}
