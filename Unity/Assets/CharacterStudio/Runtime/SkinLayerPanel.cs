#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    internal sealed partial class FacePanel
    {
        private static readonly string[] LayerTabs = { "Слои", "Форма", "Цвет", "Приметы" };
        private static readonly string[] PatternNames = { "Пусто", "Ромб", "Пятно", "Шрам" };
        private int _layerId, _layerPage;
        private SkinLayer? _dragLayer;
        private Vector2 _layerTravel;

        private static bool MarksOpen(CharacterEditor editor) =>
            editor.DetailsOpen && editor.DetailGroup == StudioSettings.Marks;

        // Выбранный рисунок остаётся выбранным и после перестановки либо отмены.
        private int LayerIndex(FaceProfile face)
        {
            for (int i=0; i<SkinLayers.Count; i++)
                if (SkinLayers.Read(face,i).Id == _layerId) return i;
            return 0;
        }

        private bool VisibleLayerField(FaceProfile face, FaceProfile.Trait t)
        {
            if (_layerPage == 3) return t.Id == "spot" || t.Id == "scar";
            if (_layerPage != 1 || SkinLayers.Read(face,LayerIndex(face)).Pattern == SkinPattern.Empty) return false;
            var k = SkinLayers.For(_layerId);
            return t.Id == k.X || t.Id == k.Y || t.Id == k.Size || t.Id == k.Angle || t.Id == k.Opacity;
        }

        private static int DefaultInk(SkinPattern pattern) => pattern switch
        {
            SkinPattern.Spot => 0x6E3326,
            SkinPattern.Scar => 0xF5AE97,
            _ => 0x332024
        };

        private static void DrawStamp(SkinLayer layer, Vector2 center)
        {
            if (Event.current.type != EventType.Repaint || layer.Pattern == SkinPattern.Empty) return;
            var old = GUI.matrix;
            var tone = Color.Lerp(Paper,PortraitPalette.Unpack(layer.Rgb),.2f+.8f*layer.Opacity);
            float size = 10 + 16 * layer.Size;
            Fill(new Rect(center.x-15,center.y-15,30,30),Paper,7);
            // Поворот значка идёт в локальных координатах до масштаба интерфейса.
            float angle = 360 * (layer.Angle-.5f) + (layer.Pattern == SkinPattern.Diamond ? 45 : 0);
            GUI.matrix = old * Matrix4x4.TRS(center,Quaternion.Euler(0,0,angle),Vector3.one) *
                Matrix4x4.Translate(-center);
            if (layer.Pattern == SkinPattern.Diamond)
            {
                float r = size*.38f;
                Fill(new Rect(center.x-r,center.y-r,r*2,r*2),tone,1);
                Fill(new Rect(center.x-r*.5f,center.y-r*.5f,r,r),Paper);
            }
            else if (layer.Pattern == SkinPattern.Scar)
                Fill(new Rect(center.x-2,center.y-size*.5f,4,size),tone,2);
            else
            {
                Fill(new Rect(center.x-size*.36f,center.y-size*.46f,size*.72f,size*.92f),tone,7);
                Fill(new Rect(center.x,center.y-size*.32f,size*.42f,size*.5f),tone,4);
            }
            GUI.matrix = old;
        }

        private void LayerDetails(CharacterEditor viewer, float x, float y)
        {
            var face = viewer.Face;
            int index = LayerIndex(face);
            var active = SkinLayers.Read(face,index);
            bool filled = active.Pattern != SkinPattern.Empty;
            bool available = GUI.enabled;
            if (!filled && (_layerPage == 1 || _layerPage == 2)) _layerPage = 0;
            for (int j=0; j<LayerTabs.Length; ++j)
            {
                GUI.enabled = available && (filled || j == 0 || j == 3);
                bool selected = j == _layerPage;
                if (!Button(new Rect(x+86*j,y+184,80,33),LayerTabs[j],selected ? Gold : Stone,GUI.enabled ? Ink : Muted)) continue;
                _layerPage = j;
                _selected = _entry = null;
                face.EndEdit();
            }
            GUI.enabled = available;
            if (_layerPage == 2)
            {
                ColorPicker(face,x,y,PortraitPalette.Unpack(active.Rgb),_layerId);
                return;
            }
            if (_layerPage != 0)
            {
                float row = y+235;
                foreach (var t in face.All)
                {
                    if (t.Group != StudioSettings.Marks || !VisibleLayerField(face,t)) continue;
                    Slider(face,t,x,row,viewer.Comparing);
                    row += 61;
                }
                if (_layerPage == 3)
                    Text(new Rect(x,row,338,36),"Приметы остаются после снятия макияжа",_hint,Muted);
                return;
            }

            for (int i=0; i<SkinLayers.Count; i++)
            {
                float top = y+226+41*(SkinLayers.Count-1-i);
                var value = SkinLayers.Read(face,i);
                bool empty = value.Pattern == SkinPattern.Empty;
                string opacity = empty ? "" : $"   {Mathf.RoundToInt(value.Opacity*100)}%";
                if (Button(new Rect(x,top,227,37),$"{i+1}   {PatternNames[(int)value.Pattern]}{opacity}",
                    i == index ? Pine : Stone,i == index ? Paper : Ink))
                {
                    _layerId = value.Id;
                    _selected = null;
                }
                DrawStamp(value,new Vector2(x+21,top+18));
                if (empty) continue;
                if (Button(new Rect(x+234,top,104,37),value.Visible ? "Скрыть" : "Показать",Stone,Ink))
                {
                    face.BeginEdit();
                    face.Control(SkinLayers.For(value.Id).Visible).Value = value.Visible ? 0 : 1;
                    face.EndEdit();
                }
            }

            for (int i=1; i<=3; i++)
            {
                var pattern = (SkinPattern)i;
                if (Button(new Rect(x+115*(i-1),y+407,108,35),PatternNames[i],active.Pattern==pattern ? Gold : Stone,Ink))
                    SkinLayers.Set(face,index,pattern,active.X,active.Y,active.Size,active.Angle,
                        filled ? active.Rgb : DefaultInk(pattern),filled ? active.Opacity : .68f,true,active.Left);
            }
            GUI.enabled = available && filled && index < SkinLayers.Count-1;
            if (Button(new Rect(x,y+452,108,35),"Выше",Stone,GUI.enabled ? Ink : Muted)) SkinLayers.Move(face,index,index+1);
            GUI.enabled = available && filled && index > 0;
            if (Button(new Rect(x+115,y+452,108,35),"Ниже",Stone,GUI.enabled ? Ink : Muted)) SkinLayers.Move(face,index,index-1);
            GUI.enabled = available && filled;
            if (Button(new Rect(x+230,y+452,108,35),"Удалить",Stone,GUI.enabled ? Ink : Muted)) SkinLayers.Remove(face,index);
            for (int n=0; n<=1; n++)
            {
                bool on = filled && active.Left == (n==1);
                if (Button(new Rect(x+n*174,y+497,164,37),n==1 ? "Левая щека" : "Правая щека",
                    on ? Pine : Stone,on ? Paper : GUI.enabled ? Ink : Muted))
                {
                    face.BeginEdit();
                    face.Control(SkinLayers.For(_layerId).Left).Value = n;
                    face.EndEdit();
                }
            }
            GUI.enabled = available;
        }

        private bool LayerGesture(CharacterEditor viewer, Event e, int id)
        {
            var face = viewer.Face;
            if (_dragLayer == null)
            {
                if (e.type != EventType.MouseDown || _hover < 0 || e.button != 0 ||
                    !MarksOpen(viewer) || viewer.Comparing || _layerPage == 3) return false;
                var layer = SkinLayers.Read(face,LayerIndex(face));
                if (layer.Pattern == SkinPattern.Empty || !layer.Visible) { e.Use(); return true; }
                face.BeginEdit();
                _dragLayer = layer;
                _layerTravel = Vector2.zero;
                _press = e.mousePosition;
                GUIUtility.hotControl = id;
                e.Use();
                return true;
            }
            if (e.type == EventType.MouseDrag)
            {
                var start = _dragLayer.Value;
                var k = SkinLayers.For(start.Id);
                float mm = 2000 * viewer.portraitCamera.orthographicSize * Scale / Screen.height;
                _layerTravel += (e.mousePosition - _press) * (e.shift ? .2f*mm : mm);
                _press = e.mousePosition;
                face.Control(k.X).Value = start.X + (start.Left ? _layerTravel.x : -_layerTravel.x)/34;
                face.Control(k.Y).Value = start.Y - _layerTravel.y/31;
                e.Use();
            }
            else if (e.type == EventType.MouseUp)
            {
                EndLayerGesture(face,false);
                GUIUtility.hotControl = 0;
                e.Use();
            }
            return true;
        }

        private void EndLayerGesture(FaceProfile face, bool cancel)
        {
            if (!_dragLayer.HasValue) return;
            if (cancel)
            {
                var start = _dragLayer.Value;
                var k = SkinLayers.For(start.Id);
                face.Control(k.X).Value = start.X;
                face.Control(k.Y).Value = start.Y;
            }
            _dragLayer = null;
            face.EndEdit();
        }
    }
}
