#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        public bool FamilyOpen { get => Page == StudioPage.Family; set => SetPage(StudioPage.Family, value); }
        public string FamilyNotice { get; private set; } = "";

        public bool Resemble(float firstWeight, uint seed)
        {
            if (Comparing || !Editing || Conversation != null) return false;
            FaceProfile? From(int slot)
            {
                var item = SavedVariant(slot);
                var result = Avatar.Profile(options[Index]);
                return item != null && item.Apply(result, ModelId) ? result : null;
            }
            var a = From(0);
            var b = From(1);
            if (a == null)
            {
                Remember(0);
                a = From(0);
            }
            if (a == null) return false;
            int pins = 0;
            for (int i = 0; i < 9; i++) if (Variation.Locked(i)) pins |= 1 << i;
            FamilyTraits.Generate(Face, a, b, firstWeight, seed, pins);
            FamilyNotice = (b == null ? "По A" : "По A и B") + "    ·    вариант " + seed;
            return true;
        }
    }

    internal sealed partial class FacePanel
    {
        private float _likeness = .62f;
        private uint _seed = 1;

        private void Family(CharacterEditor v, float x, float y)
        {
            var face = v.Face;
            foreach (var t in face.All)
                if (t.Id == "age") Slider(face, t, x, y + 100, v.Comparing);
            Text(new Rect(x, y + 160, 338, 23), "ВЗРОСЛЫЕ ВАРИАНТЫ", _small, Pine);
            for (int i = 0; i < 3; i++)
            {
                float age = .5f * i;
                if (Button(new Rect(x + 115*i, y+189,108,36), i == 0 ? "Исходный" : i == 1 ? "Зрелый" : "Старший",
                    Mathf.Approximately(face.Read("age"), age) ? Gold : Stone, Ink))
                {
                    face.BeginEdit();
                    face.Control("age").Value = age;
                    face.EndEdit();
                }
            }
            Text(new Rect(x, y+246,338,24), "СХОДСТВО С ОБРАЗАМИ", _small, Pine);
            for (int i = 0; i < 2; i++)
            {
                string name = i == 0 ? "A" : "B";
                bool saved = v.SavedVariant(i) != null;
                if (Button(new Rect(x+174*i,y+280,164,37), (saved ? "Обновить " : "Записать ") + name, saved ? Gold : Stone, Ink))
                    v.Remember(i);
            }
            var track = new Rect(x, y+354,338,31);
            if (Drag(track, out Vector2 p)) _likeness = Mathf.InverseLerp(x + 8, x + 330, p.x);
            string label = "Сходство с A     " + Mathf.RoundToInt(_likeness*100) + "%";
            Text(new Rect(x,y+326,338,28), label, _label, Ink);
            Fill(new Rect(x+8,y+366,322,5),Line,2);
            Fill(new Rect(x+8,y+366,322*_likeness,5),Pine,2);
            Fill(new Rect(x+322*_likeness,y+360,17,17), Pine,9);
            if (Button(new Rect(x,y+395,54,34),"−",Stone,Ink) && _seed > 1) _seed--;
            Text(new Rect(x+59,y+395,220,34),"Вариант   " + _seed, _button, Ink);
            if (Button(new Rect(x+284,y+395,54,34),"+",Stone,Ink) && _seed < 99999) _seed++;
            if (Button(new Rect(x,y+442,338,43), "Создать похожий образ", Pine, Paper)) v.Resemble(_likeness,_seed);
            string help = v.SavedVariant(0) == null ? "Первый образ сохранится как A" :
                v.SavedVariant(1) == null ? "Можно добавить второй образ B" : "Используются A и B этого облика";
            Text(new Rect(x,y+490,338,26), help, _hint, Muted);
            Text(new Rect(x,y+518,338,26), v.FamilyNotice, _hint, Pine);
        }
    }
}
