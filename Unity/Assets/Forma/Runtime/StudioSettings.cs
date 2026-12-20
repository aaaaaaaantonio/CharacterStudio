#nullable enable
namespace Forma
{
    // Эти параметры дополняют исходную форму. Все они участвуют в одной истории.
    public static class StudioSettings
    {
        public const int Contour = 9, Asymmetry = 10, Skin = 11, Makeup = 12, Iris = 13, Hair = 14, Marks = 15;

        public static FaceDraft? Partner(FaceProfile face, FaceProfile.Trait trait)
        {
            string? partner = PartnerId(trait);
            return partner != null && face.Has(partner) ? face.Control(partner) : null;
        }

        internal static string? PartnerId(FaceProfile.Trait trait)
        {
            if (trait.Group != Asymmetry && trait.Extension != "eyes" && trait.Extension != NoseSection) return null;
            return trait.Id.StartsWith("left", System.StringComparison.Ordinal)
                ? "right" + trait.Id.Substring(4) : "left" + trait.Id.Substring(5);
        }

        public static void ClearMakeup(FaceProfile profile)
        {
            profile.EndEdit();
            profile.BeginEdit();
            foreach (var t in profile.All) if (t.Group == Makeup) t.Draft.Reset();
            profile.ClearTone(ToneChannel.Lips);
            profile.ClearTone(ToneChannel.Shadow);
            profile.ClearTone(ToneChannel.Blush);
            profile.EndEdit();
        }

        public const int Frame = 16, Build = 17, Limbs = 18, Movement = 20, Age = 21, Haircut = 22, Rest = 23,
            HairDye = 24, HairLinks = 25, NoseWings = 26;
        internal const string NoseSection = "noseWings";

        public static bool CopyHairDye(FaceProfile source, FaceProfile target) =>
            HairDyeRecipe.Capture(source)?.Apply(target) == true;

        public static void SetCurl(FaceProfile profile, float strength, float cycles)
        {
            if (!(strength >= 0 && strength <= 1 && cycles >= 0 && cycles <= 1) ||
                !profile.Has("curlStrength") || !profile.Has("curlCycles")) return;
            profile.EndEdit();
            profile.BeginEdit();
            profile.Control("curlStrength").Value = strength;
            profile.Control("curlCycles").Value = cycles;
            profile.EndEdit();
        }

        public static void SetRest(FaceProfile profile, float brow, float eyes, float corners)
        {
            static bool Valid(float v) => v >= 0 && v <= 1;
            if (!Valid(brow) || !Valid(eyes) || !Valid(corners) ||
                !profile.Has("restBrow") || !profile.Has("restEyes") || !profile.Has("restCorners")) return;
            profile.BeginEdit();
            profile.Control("restBrow").Value = brow;
            profile.Control("restEyes").Value = eyes;
            profile.Control("restCorners").Value = corners;
            profile.EndEdit();
        }

        public static void Attach(FaceProfile profile) => Attach(profile, null);

        public static void Attach(FaceProfile profile, System.Collections.Generic.IReadOnlyDictionary<string, float>? genes)
        {
            void Define(int group, string key, string label, float value = .5f) =>
                profile.Define(group, key, label, value);
            Define(Contour, "bridge", "Высота переносицы");
            Define(Contour, "tipLift", "Высота кончика носа");
            Define(Contour, "lipBow", "Изгиб верхней губы");
            Define(Contour, "chinTaper", "Контур подбородка");
            Define(Contour, "outerLids", "Внешний угол глаз");
            Define(Contour, "highCheek", "Контур скул");
            Define(Asymmetry, "leftBrow", "Левая бровь");
            Define(Asymmetry, "rightBrow", "Правая бровь");
            Define(Asymmetry, "leftCorner", "Левый угол рта");
            Define(Asymmetry, "rightCorner", "Правый угол рта");
            Define(Asymmetry, "leftCheek", "Левая скула");
            Define(Asymmetry, "rightCheek", "Правая скула");
            Define(Skin, "warmth", "Подтон кожи");
            Define(Skin, "lightness", "Светлота");
            Define(Skin, "matte", "Матовость");
            Define(Skin, "freckles", "Веснушки", 0);
            Define(Skin, "blemish", "Родинка", 0);
            Define(Makeup, "lipColor", "Градиент помады");
            Define(Makeup, "lipPigment", "Помада", 0);
            Define(Makeup, "blush", "Румяна", 0);
            Define(Makeup, "eyeShadow", "Тени", 0);
            Define(Makeup, "liner", "Подводка", 0);
            Define(Iris, "rightIris", "Яркость правой радужки");
            Define(Iris, "irisRing", "Ободок радужки");
            Define(Iris, "irisFibre", "Рисунок радужки");
            Define(Iris, "catchLight", "Блик");
            Define(Haircut, "hairLength", "Общая длина");
            Define(Haircut, "frontLength", "Длина спереди");
            Define(Haircut, "sideLength", "Длина по бокам");
            Define(Haircut, "backLength", "Длина сзади");
            profile.Define(Haircut, "curlStrength", "Сила завитка", 0, extension: "waves");
            profile.Define(Haircut, "curlCycles", "Частота", .5f, extension: "waves");
            profile.Define(HairDye, "rootEnd", "Длина зоны корней", .5f, extension: "hairDye");
            profile.Define(HairDye, "tipStart", "Начало цвета кончиков", .5f, extension: "hairDye");
            profile.Define(HairLinks, "linkBeard", "Цвет бороды", 0, steps: 1, extension: "hairLinks");
            profile.Define(HairLinks, "linkBrows", "Цвет бровей", 0, steps: 1, extension: "hairLinks");
            Define(Hair, "roots", "Затемнение корней");
            Define(Hair, "tips", "Светлота кончиков");
            Define(Hair, "hairShine", "Блеск волос");
            Define(Hair, "browAngle", "Изгиб бровей");
            Define(Hair, "lash", "Густота ресниц", 0);
            Define(Marks, "scar", "Шрам на скуле", 0);
            Define(Marks, "spot", "Родимое пятно", 0);
            Define(Marks, "decal", "Непрозрачность", 0);
            Define(Marks, "decalX", "По горизонтали");
            Define(Marks, "decalY", "По вертикали");
            Define(Marks, "decalSize", "Размер метки");
            SkinLayers.Attach(profile);
            void Dna(int group, string id, string label, float span) =>
                profile.Define(group, id, label, genes != null && genes.TryGetValue(id, out float value) ? value : .5f, span);
            Dna(Frame, "height", "Рост", .16f);
            Dna(Frame, "neckThickness", "Толщина шеи", .12f);
            Dna(Frame, "legSeparation", "Постановка ног", .12f);
            Dna(Frame, "waist", "Талия", .13f);
            Define(Frame, "posture", "Осанка");
            Dna(Build, "upperMuscle", "Мышцы плечевого пояса", .2f);
            Dna(Build, "lowerMuscle", "Мышцы ног", .18f);
            Dna(Build, "upperWeight", "Объём торса", .17f);
            Dna(Build, "lowerWeight", "Объём бёдер", .16f);
            Dna(Build, "belly", "Живот", .14f);
            Dna(Build, "legsSize", "Объём ног", .16f);
            Dna(Limbs, "armLength", "Длина плеча", .15f);
            Dna(Limbs, "armWidth", "Объём рук", .16f);
            Dna(Limbs, "forearmLength", "Длина предплечья", .12f);
            Dna(Limbs, "forearmWidth", "Объём предплечья", .15f);
            Dna(Limbs, "handsSize", "Размер кистей", .13f);
            Dna(Limbs, "feetSize", "Размер стоп", .11f);
            Define(Movement, "idle", "Покой");
            Define(Movement, "walk", "Походка");
            Define(Movement, "expressive", "Выразительность");
            Define(Movement, "response", "Темп реакции");
            Define(Movement, "pitch", "Высота голоса");
            Define(Age, "age", "Зрелость лица", 0);
            void Pair(string key, string label)
            {
                profile.Define(Iris, "left" + key, label, .5f, extension: "eyes");
                profile.Define(Iris, "right" + key, label, .5f, extension: "eyes");
            }
            Pair("Pupil", "Размер зрачка");
            Pair("IrisDetail", "Волокна радужки");
            Pair("Lid", "Раскрытие века");
            Pair("Lash", "Длина ресниц");
            profile.Define(Rest, "restBrow", "Положение бровей", .5f, extension: "rest");
            profile.Define(Rest, "restEyes", "Раскрытие глаз", .5f, extension: "rest");
            profile.Define(Rest, "restCorners", "Уголки губ", .5f, extension: "rest");
            // Стороны хранятся вместе. Нейтральная пара не меняет облик из ранних v4.
            profile.Define(NoseWings, "leftNoseWing", "Левое крыло носа", .5f, extension: NoseSection);
            profile.Define(NoseWings, "rightNoseWing", "Правое крыло носа", .5f, extension: NoseSection);
        }
    }

    // Самостоятельная палитра не содержит ссылок на модель, гардероб или форму волос.
    [System.Serializable]
    public sealed class HairDyeRecipe
    {
        public int version;
        public string hair = "", roots = "", tips = "";
        public float rootShade = float.NaN, tipLight = float.NaN, rootEnd = float.NaN, tipStart = float.NaN;

        private static bool Supported(FaceProfile face) => face.Has("roots") && face.Has("tips") &&
            face.Has("rootEnd") && face.Has("tipStart");

        public static HairDyeRecipe? Capture(FaceProfile face) => !Supported(face) ? null : new HairDyeRecipe
        {
            version = 1,
            hair = StudioLook.DyeCode(face, ToneChannel.Hair),
            roots = StudioLook.DyeCode(face, ToneChannel.Roots),
            tips = StudioLook.DyeCode(face, ToneChannel.Tips),
            rootShade = face.Read("roots"), tipLight = face.Read("tips"),
            rootEnd = face.Read("rootEnd"), tipStart = face.Read("tipStart")
        };

        public bool Apply(FaceProfile target)
        {
            static bool Unit(float value) => value >= 0 && value <= 1;
            if (version != 1 || !Supported(target) || !Unit(rootShade) || !Unit(tipLight) ||
                !Unit(rootEnd) || !Unit(tipStart)) return false;
            int main = StudioLook.DyeTone(hair, ToneChannel.Hair);
            int start = StudioLook.DyeTone(roots, ToneChannel.Roots);
            int end = StudioLook.DyeTone(tips, ToneChannel.Tips);
            if (main < 0 || start < 0 || end < 0) return false;
            target.EndEdit();
            target.BeginEdit();
            target.WriteTone(ToneChannel.Hair, main);
            target.WriteTone(ToneChannel.Roots, start);
            target.WriteTone(ToneChannel.Tips, end);
            target.Control("roots").Value = rootShade;
            target.Control("tips").Value = tipLight;
            target.Control("rootEnd").Value = rootEnd;
            target.Control("tipStart").Value = tipStart;
            target.EndEdit();
            return true;
        }
    }
}
