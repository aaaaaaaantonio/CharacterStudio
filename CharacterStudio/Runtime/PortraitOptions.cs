#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        private FaceVariation[] _variations = null!;
        private Texture2D[] _portraits = null!;
        public bool OptionsOpen { get => Page == StudioPage.Options; set => SetPage(StudioPage.Options, value); }
        public FaceVariation Variation => _variations[Index];
        public Texture2D Portrait(int index) => _portraits[index];

        private void CreatePortraits()
        {
            _variations = new FaceVariation[options.Length];
            _portraits = new Texture2D[options.Length];
            var preview = new GameObject("Studio contact sheet").AddComponent<Camera>();
            preview.enabled = false;
            preview.orthographic = true;
            preview.orthographicSize = .144f;
            preview.clearFlags = CameraClearFlags.SolidColor;
            preview.backgroundColor = new Color(.65f, .72f, .69f);
            preview.nearClipPlane = .05f;
            preview.farClipPlane = 3;
            var target = RenderTexture.GetTemporary(128, 128, 24);
            var prior = RenderTexture.active;
            preview.targetTexture = target;
            _light.enabled = true;
            try
            {
                for (int i = 0; i < options.Length; i++)
                {
                    _variations[i] = new FaceVariation();
                    var avatar = _people[i];
                    avatar.Show(true);
                    avatar.Apply(options[i], _faces[i], true);
                    avatar.Root.SetPositionAndRotation(Stage, Quaternion.Euler(0, 145, 0));
                    avatar.Rig.Restore();
                    var center = avatar.Head.position + Vector3.up * .05f;
                    var angle = Quaternion.Euler(0, -35, 0);
                    _light.transform.position = center + avatar.Root.rotation * new Vector3(.35f, .4f, 1.15f);
                    preview.transform.SetPositionAndRotation(center - angle * Vector3.forward, angle);
                    preview.Render();
                    RenderTexture.active = target;
                    var image = new Texture2D(128, 128, TextureFormat.RGB24, true);
                    image.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
                    image.Apply(true, true);
                    _portraits[i] = image;
                    avatar.Show(false);
                }
            }
            finally
            {
                _light.enabled = false;
                RenderTexture.active = prior;
                preview.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
                Destroy(preview.gameObject);
            }
        }
    }

    internal sealed partial class FacePanel
    {
        private static readonly string[] Parts = { "Овал", "Нос", "Губы" };
        private static readonly int[] PartIds = { 0, 4, 5 };
        private static readonly string[] Choices =
        {
            "Узкий", "Мягкий", "Чёткий", "Тонкий", "Короткий", "Широкий", "Тонкие", "Широкие", "Полные"
        };

        private void Options(CharacterEditor viewer, float start, float height)
        {
            float x = start + 26, y = Mathf.Max(0, (height - 728) * .5f);
            Fill(new Rect(start, 0, Width, height), Paper);
            var v = viewer.Variation;
            Text(new Rect(x, y + 15, 218, 34), "Варианты", _title, Ink);
            if (Button(new Rect(x + 238, y + 16, 100, 34), "К лицу", Pine, Paper)) viewer.OptionsOpen = false;
            Text(new Rect(x, y + 70, 338, 23), "СОХРАНИТЬ БЕЗ ИЗМЕНЕНИЙ", _small, Pine);
            for (int i = 0; i < Groups.Length; i++)
            {
                var cell = new Rect(x + i % 3 * 115, y + 104 + i / 3 * 41, 108, 35);
                if (Button(cell, Groups[i], v.Locked(i) ? Gold : Stone, Ink)) v.Toggle(i);
                if (v.Locked(i)) Fill(new Rect(cell.x + 23, cell.yMax - 5, 62, 2), Pine);
            }
            if (Button(new Rect(x, y + 242, 338, 43), "Похожий вариант", Pine, Paper))
                v.Similar(viewer.Face, v.Seed++);
            Text(new Rect(x, y + 292, 338, 25), "Меняются свободные черты и цвет глаз", _hint, Muted);
            Fill(new Rect(x, y + 332, 338, 1), Line);
            for (int row = 0; row < Parts.Length; row++)
            {
                int group = PartIds[row];
                float top = y + 346 + row * 84;
                bool locked = v.Locked(group);
                Text(new Rect(x, top, 300, 26), Parts[row] + (locked ? "    ·    закреплено" : ""), _label, Ink);
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && !locked;
                for (int n = 0; n < 3; n++)
                    if (Button(new Rect(x + n * 115, top + 32, 108, 36), Choices[row * 3 + n], Stone, Ink) &&
                        v.Preset(viewer.Face, group, n)) viewer.Group = group;
                GUI.enabled = enabled;
            }
            if (Button(new Rect(x, y + 614, 164, 37), "Назад", Stone, Ink)) viewer.Face.Undo();
            if (Button(new Rect(x + 174, y + 614, 164, 37), "Вперёд", Stone, Ink)) viewer.Face.Redo();
            if (Button(new Rect(x, y + 661, 338, 44), "Продолжить редактирование", Ink, Paper))
                viewer.OptionsOpen = false;
        }
    }
}
