#nullable enable
using System;

namespace CharacterStudio
{
    // Номер 0 зарезервирован за исходным предметом. Значения стабильны при расширении каталога.
    public static class Outfit
    {
        public const int Group = 19;
        public static void Attach(FaceProfile profile, bool beard)
        {
            void Slot(string id, string label, int limit) => profile.Define(Group, id, label, 0, limit / 8f, 8);
            Slot("hairStyle", "Причёска", 8);
            if (beard) Slot("beard", "Борода", 5);
            Slot("top", "Верх", 3);
            Slot("bottom", "Низ", 3);
            Slot("shoes", "Обувь", 2);
            Slot("wrist", "Браслет", 2);
            profile.Outfits = new OutfitSet(profile,Group);
            profile.CombinationAllowed = OutfitSet.Allowed;
        }

        public static int Index(FaceProfile face, string slot, bool original = false) =>
            (int)Math.Round(face.Read(slot, original) * 8);

        // Ключ кэша живёт только в сеансе. В профиле v3 остаются исходные номера с шагом 1/8.
        public static int Key(FaceProfile face, bool original) =>
            Index(face, "hairStyle", original) | Index(face, "beard", original) << 4 |
            Index(face, "top", original) << 8 | Index(face, "bottom", original) << 12 |
            Index(face, "shoes", original) << 16 | Index(face, "inner", original) << 20;

        private static bool Valid(FaceProfile face, string id, int index) =>
            face.Has(id) && face.Control(id).Steps == 8 && index >= 0 && index <= 8 * face.Control(id).Max &&
            OutfitSet.CanWear(face,id,index);

        private static void Wear(FaceProfile face, string slot, int n)
        {
            face.Control(slot).Value = n / 8f;
            if (slot=="top") OutfitSet.ClearIncompatible(face,n);
        }

        public static bool Pick(FaceProfile face, string id, int index)
        {
            if (!Valid(face, id, index)) return false;
            face.BeginEdit();
            Wear(face, id, index);
            face.EndEdit();
            return true;
        }

        public static void Set(FaceProfile face, int set)
        {
            if ((uint)set > 2 || !face.Has("top")) return;
            face.BeginEdit();
            Wear(face, "top", set);
            Wear(face, "inner", 0);
            OutfitSet.WriteInner(face,-1);
            Wear(face, "bottom", set);
            Wear(face, "shoes", set == 1 ? 1 : 0);
            Wear(face, "wrist", set == 1 ? 2 : 0);
            face.ClearTone(ToneChannel.Top);
            face.ClearTone(ToneChannel.Bottom);
            face.ClearTone(ToneChannel.Shoes);
            face.ClearTone(ToneChannel.Accessory);
            face.EndEdit();
        }

        public static bool Transfer(FaceProfile source, FaceProfile target, string slot)
        {
            int index = Index(source, slot);
            if (!source.Has(slot) || !Valid(target, slot, index)) return false;
            ToneChannel color = slot switch
            {
                "top" => ToneChannel.Top, "bottom" => ToneChannel.Bottom, "shoes" => ToneChannel.Shoes,
                "wrist" => ToneChannel.Accessory, _ => ToneChannel.Hair
            };
            target.BeginEdit();
            Wear(target, slot, index);
            if (slot=="inner") OutfitSet.WriteInner(target,OutfitSet.Rgb(source,OutfitSet.Active(source),slot));
            else target.CopyTone(source, color);
            if (slot == "hairStyle")
            {
                foreach (var t in source.All)
                    if (t.Group == StudioSettings.Haircut && target.Has(t.Id))
                        target.Control(t.Id).Value = t.Draft.Value;
                target.CopyTone(source, ToneChannel.Roots);
                target.CopyTone(source, ToneChannel.Tips);
            }
            target.EndEdit();
            return true;
        }
    }
}
