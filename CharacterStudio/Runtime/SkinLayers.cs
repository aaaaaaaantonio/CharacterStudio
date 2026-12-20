#nullable enable
using System;
using System.Collections.Generic;

namespace CharacterStudio
{
    public enum SkinPattern { Empty = 0, Diamond = 1, Spot = 2, Scar = 3 }

    // Id остаётся у детали при перестановке. Индекс задаёт только порядок нанесения.
    public readonly struct SkinLayer
    {
        public readonly int Id, Rgb;
        public readonly SkinPattern Pattern;
        public readonly float X, Y, Size, Angle, Opacity;
        public readonly bool Visible, Left;

        internal SkinLayer(int id, SkinPattern pattern, float x, float y, float size, float angle,
            int rgb, float opacity, bool visible, bool left)
        {
            Id = id;
            Pattern = pattern;
            X = x;
            Y = y;
            Size = size;
            Angle = angle;
            Rgb = rgb;
            Opacity = opacity;
            Visible = visible;
            Left = left;
        }
    }

    public static class SkinLayers
    {
        public const int Count = 4;
        internal const string Section = "layers";

        internal sealed class Keys
        {
            public readonly string Order, Pattern, X, Y, Size, Angle, Red, Green, Blue, Opacity, Visible, Left;
            internal Keys(int id)
            {
                string key = "layer" + id;
                Order = key + "Id";
                Pattern = key + "Pattern";
                // Параметры старого ромба остаются единственным источником этих четырёх значений.
                X = id == 0 ? "decalX" : key + "X";
                Y = id == 0 ? "decalY" : key + "Y";
                Size = id == 0 ? "decalSize" : key + "Size";
                Opacity = id == 0 ? "decal" : key + "Opacity";
                Angle = key + "Angle";
                Red = key + "Red";
                Green = key + "Green";
                Blue = key + "Blue";
                Visible = key + "Visible";
                Left = key + "Left";
            }
        }

        private static readonly Keys[] Fields = { new(0), new(1), new(2), new(3) };
        private static bool ValidIndex(int index) => (uint)index < Count;
        private static bool Unit(float value) => value >= 0 && value <= 1;
        private static int Decode(float code) => (int)Math.Round(code * (Count-1));
        internal static Keys For(int id) => Fields[id];

        internal static void Attach(FaceProfile profile)
        {
            void Define(string key, string label, float value, int steps = 0) =>
                profile.Define(StudioSettings.Marks, key, label, value, steps: steps, extension: Section);

            for (int id=0; id<Count; id++)
            {
                var k = Fields[id];
                Define(k.Order, "Порядок", id / (Count-1f), Count-1);
                Define(k.Pattern, "Рисунок", 0, 3);
                if (id > 0)
                {
                    Define(k.X, "По горизонтали", .5f);
                    Define(k.Y, "По вертикали", .5f);
                    Define(k.Size, "Размер", .5f);
                    Define(k.Opacity, "Непрозрачность", 0);
                }
                Define(k.Angle, "Поворот", .5f);
                Define(k.Red, "R", 0, 255);
                Define(k.Green, "G", 0, 255);
                Define(k.Blue, "B", 0, 255);
                Define(k.Visible, "Видимость", 1, 1);
                Define(k.Left, "Сторона", 0, 1);
            }
        }

        internal static bool Validate(Dictionary<string,float> values, bool stored)
        {
            if (!values.ContainsKey(Fields[0].Order)) return !stored;
            if (!stored && values[Fields[0].Opacity] > 0)
                values[Fields[0].Pattern] = (float)SkinPattern.Diamond / 3;
            int mask = 0;
            foreach (var k in Fields)
            {
                int id = Decode(values[k.Order]);
                if (!ValidIndex(id) || (mask & 1 << id) != 0) return false;
                mask |= 1 << id;
                if (values[k.Pattern] == 0 && values[k.Opacity] != 0) return false;
            }
            return true;
        }

        public static SkinLayer Read(FaceProfile profile, int index, bool original = false)
        {
            if (!ValidIndex(index) || !profile.Has(Fields[0].Order)) return default;
            float Value(string key) => profile.Read(key,original);
            int Byte(string key) => (int)Math.Round(255 * Value(key));
            int id = Decode(Value(Fields[index].Order));
            var k = Fields[id];
            return new SkinLayer(id, (SkinPattern)Math.Round(3*Value(k.Pattern)),
                Value(k.X), Value(k.Y), Value(k.Size), Value(k.Angle),
                (Byte(k.Red)<<16) | (Byte(k.Green)<<8) | Byte(k.Blue), Value(k.Opacity),
                Value(k.Visible) > .5f, Value(k.Left) > .5f);
        }

        public static bool Set(FaceProfile profile, int index, SkinPattern pattern, float x, float y,
            float size, float angle, int rgb, float opacity, bool visible, bool left)
        {
            if (!ValidIndex(index) || !profile.Has(Fields[0].Order) || pattern < SkinPattern.Diamond ||
                pattern > SkinPattern.Scar || !Unit(x) || !Unit(y) || !Unit(size) || !Unit(angle) ||
                !Unit(opacity) || (uint)rgb > 0xFFFFFF) return false;
            var k = Fields[Read(profile,index).Id];
            profile.EndEdit();
            profile.BeginEdit();
            profile.Control(k.Pattern).Value = (int)pattern / 3f;
            profile.Control(k.X).Value = x;
            profile.Control(k.Y).Value = y;
            profile.Control(k.Size).Value = size;
            profile.Control(k.Angle).Value = angle;
            profile.Control(k.Red).Value = (rgb >> 16) / 255f;
            profile.Control(k.Green).Value = ((rgb >> 8) & 255) / 255f;
            profile.Control(k.Blue).Value = (rgb & 255) / 255f;
            profile.Control(k.Opacity).Value = opacity;
            profile.Control(k.Visible).Value = visible ? 1 : 0;
            profile.Control(k.Left).Value = left ? 1 : 0;
            profile.EndEdit();
            return true;
        }

        public static bool Move(FaceProfile profile, int from, int to)
        {
            if (!ValidIndex(from) || !ValidIndex(to) || from == to ||
                Read(profile,from).Pattern == SkinPattern.Empty) return false;
            profile.EndEdit();
            profile.BeginEdit();
            float moving = profile.Read(Fields[from].Order);
            int step = Math.Sign(to-from);
            for (int n=from; n!=to; n+=step)
                profile.Control(Fields[n].Order).Value = profile.Read(Fields[n+step].Order);
            profile.Control(Fields[to].Order).Value = moving;
            profile.EndEdit();
            return true;
        }

        public static bool Remove(FaceProfile profile, int index)
        {
            var layer = Read(profile,index);
            if (layer.Pattern == SkinPattern.Empty) return false;
            var k = Fields[layer.Id];
            profile.EndEdit();
            profile.BeginEdit();
            foreach (var key in new[]{ k.Pattern,k.X,k.Y,k.Size,k.Angle,k.Red,k.Green,k.Blue,k.Opacity,k.Visible,k.Left })
                profile.Control(key).Reset();
            profile.EndEdit();
            return true;
        }

        internal static void UseLegacyPreset(FaceProfile profile)
        {
            foreach (var t in profile.All) if (t.Extension == Section) t.Draft.Reset();
            if (profile.Read("decal") > 0)
                profile.Control(Fields[0].Pattern).Value = (float)SkinPattern.Diamond / 3;
        }
    }
}
