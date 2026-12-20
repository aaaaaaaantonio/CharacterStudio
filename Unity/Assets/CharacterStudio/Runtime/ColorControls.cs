#nullable enable
using System.Globalization;
using UnityEngine;

namespace CharacterStudio
{
    internal sealed partial class FacePanel
    {
        private static readonly ToneChannel[][] Targets =
        {
            new[] { ToneChannel.Skin, ToneChannel.Lips, ToneChannel.Blush, ToneChannel.Shadow },
            new[] { ToneChannel.Hair, ToneChannel.Roots, ToneChannel.Tips, ToneChannel.Brows },
            new[] { ToneChannel.Eyes, ToneChannel.RightEye },
            new[] { ToneChannel.Top, ToneChannel.Bottom, ToneChannel.Shoes, ToneChannel.Accessory }
        };
        private static readonly string[] ColorTitles =
            { "Кожа", "Основа", "Оба глаза", "Правый", "Губы", "Веки", "Щёки", "Корни", "Кончики", "Брови", "Верх", "Низ", "Обувь", "Браслет" };
        private ToneChannel _target;
        private int _family, _field = -1, _lastRgb = -1;
        private float _hue, _sat, _light, _paintedHue = -1;
        private string _digits = "";
        private Texture2D? _sv, _spectrum;
        private readonly Texture2D[] _bars = new Texture2D[3];

        private static Texture2D Gradient(int width, int height) =>
            new Texture2D(width, height, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };

        public void Release()
        {
            if (_sv != null) Object.Destroy(_sv);
            if (_spectrum != null) Object.Destroy(_spectrum);
            foreach (var t in _bars) if (t != null) Object.Destroy(t);
        }

        private void UpdateGradients(int rgb)
        {
            if (_spectrum == null)
            {
                _spectrum = Gradient(1, 256);
                for (int j = 0; j < 256; j++) _spectrum.SetPixel(0, j, Color.HSVToRGB(1 - j / 255f, 1, 1));
                _spectrum.Apply(false, true);
                for (int i = 0; i < 3; i++) _bars[i] = Gradient(2, 1);
            }
            if (_lastRgb != rgb)
            {
                Color color = PortraitPalette.Unpack(rgb);
                Color.RGBToHSV(color, out float hue, out float sat, out _light);
                if (sat > .001f) _hue = hue;
                if (_light > .001f) _sat = sat;
                _lastRgb = rgb;
                for (int i = 0; i < 3; i++)
                {
                    Color endpoint = color;
                    endpoint[i] = 0;
                    _bars[i].SetPixel(0, 0, endpoint);
                    endpoint[i] = 1;
                    _bars[i].SetPixel(1, 0, endpoint);
                    _bars[i].Apply(false);
                }
            }
            if (_paintedHue == _hue) return;
            _paintedHue = _hue;
            _sv ??= Gradient(128, 96);
            for (int row = 0; row < 96; row++)
                for (int col = 0; col < 128; col++)
                    _sv.SetPixel(col, row, Color.HSVToRGB(_hue, col / 127f, row / 95f));
            _sv.Apply(false);
        }

        private bool ColorKey(CharacterEditor editor, Event e)
        {
            bool layer = MarksOpen(editor) && _layerPage == 2;
            bool inner=EditingInner(editor);
            if (_field < 0 || (!layer && !inner && editor.Group != PortraitFraming.Colors) || editor.Comparing)
            { _field = -1; return false; }
            if (e.type == EventType.KeyUp) return true;
            if (e.keyCode == KeyCode.Escape) { _escapeHeld = true; _field = -1; }
            else if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                bool hex = _field == 3;
                if ((!hex || _digits.Length == 6) && int.TryParse(_digits,
                    hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out int n))
                {
                    int rgb = inner ? InnerColor(editor.Face) : layer ? SkinLayers.Read(editor.Face,LayerIndex(editor.Face)).Rgb :
                        PortraitPalette.Pack(editor.Avatar.Palette.Display(editor.Face,_target,false));
                    editor.Face.BeginEdit();
                    WriteColor(editor.Face,hex ? n : WithByte(rgb,_field,Mathf.Clamp(n,0,255)),inner ? -2 : layer ? _layerId : -1);
                    editor.Face.EndEdit();
                    _field = -1;
                }
            }
            else if (e.keyCode == KeyCode.Backspace && _digits.Length > 0) _digits = _digits.Substring(0, _digits.Length - 1);
            else
            {
                char c = char.ToUpperInvariant(e.character);
                if (_digits.Length < (_field == 3 ? 6 : 3) &&
                    ((c >= '0' && c <= '9') || (_field == 3 && c >= 'A' && c <= 'F'))) _digits += c;
            }
            return true;
        }

        private static int WithByte(int rgb, int channel, int value)
        {
            int shift = 16 - 8 * channel;
            return (rgb & ~(255 << shift)) | (value << shift);
        }

        private void WriteColor(FaceProfile face, int rgb, int layer)
        {
            if (layer==-2) { OutfitSet.WriteInner(face,rgb); return; }
            if (layer < 0) { face.SetRgb(_target,rgb); return; }
            var k = SkinLayers.For(layer);
            face.Control(k.Red).Value = (rgb >> 16) / 255f;
            face.Control(k.Green).Value = ((rgb >> 8) & 255) / 255f;
            face.Control(k.Blue).Value = (rgb & 255) / 255f;
        }

        private void ColorDrag(FaceProfile profile, Rect r, int rgb, int axis, int layer)
        {
            var type = Event.current.type;
            if (!Drag(r, out var p)) return;
            if (type == EventType.MouseDown) profile.BeginEdit();
            float x = Mathf.InverseLerp(r.x, r.xMax, p.x);
            float y = Mathf.InverseLerp(r.y, r.yMax, p.y);
            int next;
            if (axis < 0)
            {
                if (axis == -2) { _sat = x; _light = 1 - y; }
                else _hue = y;
                next = PortraitPalette.Pack(Color.HSVToRGB(_hue, _sat, _light));
            }
            else next = WithByte(rgb, axis, Mathf.RoundToInt(x * 255));
            WriteColor(profile,next,layer);
            if (type == EventType.MouseUp) profile.EndEdit();
        }

        private void Palette(CharacterEditor editor, float x, float y)
        {
            for (int i = 0; i < Channels.Length; i++)
                if (Button(new Rect(x + i * 86, y + 97, 80, 35), Channels[i],
                    _family == i ? Pine : Stone, _family == i ? Paper : Ink))
                {
                    _family = i;
                    _target = Targets[i][0];
                }
            editor.FabricColor = _family == 3;
            var face = editor.Face;
            var palette = editor.Avatar.Palette;
            var items = Targets[_family];
            float width = 344f / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                var id = items[i];
                string name = id == ToneChannel.Eyes && face.Rgb(ToneChannel.RightEye) >= 0 ? "Левый" : ColorTitles[(int)id];
                if (Button(new Rect(x + i * width, y + 139, width - 6, 32), name, id == _target ? Gold : Stone, Ink))
                    _target = id;
            }
            if (!palette.Available(_target))
            {
                Text(new Rect(x, y + 210, 338, 42), "У этой модели нет подходящего материала", _hint, Muted);
                return;
            }
            ColorPicker(face,x,y,palette.Display(face,_target,editor.Comparing),-1);
        }

        private void ColorPicker(FaceProfile face, float x, float y, Color color, int layer)
        {
            int rgb = PortraitPalette.Pack(color);
            UpdateGradients(rgb);
            float offset = layer < 0 ? 0 : 42;
            var field = new Rect(x,y+186+offset,296,146-offset);
            var hueBar = new Rect(x+308,field.y,30,field.height);
            GUI.DrawTexture(field, _sv);
            GUI.DrawTexture(hueBar, _spectrum);
            ColorDrag(face, field, rgb, -2,layer);
            ColorDrag(face, hueBar, rgb, -1,layer);
            float cx = x + _sat * field.width, cy = field.yMax - _light * field.height;
            Fill(new Rect(cx - 8, cy - 8, 16, 16), Ink, 8);
            Fill(new Rect(cx - 6, cy - 6, 12, 12), Color.white, 6);
            Fill(new Rect(cx - 4, cy - 4, 8, 8), color, 4);
            var mark = new Rect(hueBar.x - 3, hueBar.y + _hue * hueBar.height - 3, 36, 6);
            Fill(mark, Ink, 3);
            Fill(new Rect(mark.x + 1, mark.y + 1, 34, 4), Color.white, 2);

            Fill(new Rect(x, y + 347, 82, 34), color, 7);
            if (Button(new Rect(x + 90, y + 347, 129, 34), "#" + (_field == 3 ? _digits + "|" : rgb.ToString("X6")),
                _field == 3 ? Gold : Stone, Ink)) { _field = 3; _digits = ""; }
            string reset = layer == -1 && _target == ToneChannel.RightEye ? "Связать" : "Сброс";
            if (Button(new Rect(x + 227, y + 347, 111, 34), reset, Stone, Ink))
            {
                if (layer == -2) OutfitSet.SetInnerRgb(face,-1);
                else if (layer < 0) face.SetTone(_target,0);
                else
                {
                    face.BeginEdit();
                    WriteColor(face,DefaultInk(SkinLayers.Read(face,LayerIndex(face)).Pattern),layer);
                    face.EndEdit();
                }
            }
            for (int i = 0; i < 3; i++)
            {
                int value = (rgb >> (16 - 8 * i)) & 255;
                float top = y + 399 + 46 * i;
                Text(new Rect(x, top, 24, 30), "RGB"[i].ToString(), _button, Pine);
                var strip = new Rect(x + 34, top + 8, 225, 14);
                var uv = new Rect(.25f, 0, .5f, 1);
                GUI.DrawTextureWithTexCoords(strip, _bars[i], uv);
                ColorDrag(face, new Rect(strip.x, top, strip.width, 30), rgb, i,layer);
                float thumb = strip.x + strip.width * value / 255;
                Fill(new Rect(thumb - 5, top + 3, 10, 24), Ink, 4);
                Fill(new Rect(thumb - 3, top + 5, 6, 20), Color.white, 3);
                if (Button(new Rect(x + 277, top, 61, 30), _field == i ? _digits + "|" : value.ToString(),
                    _field == i ? Gold : Stone, Ink)) { _field = i; _digits = ""; }
            }
        }
    }
}
