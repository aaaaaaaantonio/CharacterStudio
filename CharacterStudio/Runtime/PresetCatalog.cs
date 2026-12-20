#nullable enable
using System;
using System.Collections.Generic;
using static CharacterStudio.PresetSection;

namespace CharacterStudio
{
    // Собственные сочетания. Для анатомии числа задают процент хода до границы от исходной
    // формы, для слоёв — уровень от 0 до 100, для гардероба — номер предмета.
    internal sealed class PresetCatalog
    {
        internal sealed class Recipe
        {
            public readonly string Name;
            public readonly List<(int Zone, string Key, int Value, bool Relative)> Fields = new();
            public readonly List<(int Zone, ToneChannel Channel, int Rgb)> Colors = new();

            public Recipe(string name) => Name = name;

            public void Include(Recipe source)
            {
                Fields.AddRange(source.Fields);
                Colors.AddRange(source.Colors);
            }
        }

        private readonly Dictionary<PresetSection,List<Recipe>> _items = new();

        public int Count(PresetSection section) => _items.TryGetValue(section,out var set) ? set.Count : 0;
        public Recipe? Get(PresetSection section, int index) =>
            (uint)index < Count(section) ? _items[section][index] : null;

        private Recipe Add(PresetSection section, string name)
        {
            if (!_items.TryGetValue(section,out var set)) _items.Add(section,set = new List<Recipe>());
            var item = new Recipe(name);
            set.Add(item);
            return item;
        }

        private void Series(PresetSection section, int zone, string keys, string names, int[,] rows,
            params ToneChannel[] colors)
        {
            string[] ids = keys.Split(' '), titles = names.Split('|');
            if (titles.Length != rows.GetLength(0) || ids.Length + colors.Length != rows.GetLength(1))
                throw new InvalidOperationException(section.ToString());
            for (int i = 0; i < titles.Length; i++)
            {
                var item = Add(section,titles[i]);
                for (int j = 0; j < ids.Length; j++)
                    item.Fields.Add((zone,ids[j],rows[i,j],StudioPresets.Adjustable(section)));
                for (int j = 0; j < colors.Length; j++)
                    item.Colors.Add((zone,colors[j],rows[i,ids.Length+j]));
            }
        }

        public PresetCatalog()
        {
            Features();
            Details();
            Style();
            Silhouettes();
            Collections();
        }

        private void Features()
        {
            Series(Jaw,0,"headWidth jawsSize jawsPosition mandibleSize",
                "Узкий|Мягкий|Чёткий|Трапеция|Широкий|Сердце",new int[,]
            {
                {-46,-33,  5,-17}, { 25,-26, 18,-32}, {  9, 56,-27, 24},
                {-18, 43,-13, 30}, { 62, 31, 12, 14}, { 32,-53,-21,-31}
            });
            Series(Chin,1,"chinSize chinPosition chinPronounced chinTaper",
                "Круглый|Острый|Малый|Длинный|Сильный|Пологий",new int[,]
            {
                { 28, 12,-12,-30}, {-49,-23, 18, 64}, {-32, 54,-33, 16},
                { -6,-58, 24, 21}, { 46,-22, 56,-36}, { 19, 16,-64, -8}
            });
            Series(Cheeks,2,"cheekWidth cheekPronounced cheekSize cheekHeight lowCheekPosition lowCheekPronounced highCheek",
                "Высокие|Округлые|Точёные|Низкие|Впадины|Широкие",new int[,]
            {
                { 21, 33, -8, 63, 23,-19, 40}, { 36, 16, 48,  5, 27, 51, 13},
                { 16, 55,-22, 30,-14,-44, 35}, { -9,-18, 21,-64,-45, 28,-31},
                {-27, 31,-53, 13, -7,-52, -9}, { 58, 16, 13, -9,-11, 12, 20}
            });
            Series(Eyes,3,"eyeSize eyeSpacing eyeRotation EyePosition outerLids",
                "Круглые|Миндаль|Близкие|Широкие|Взлёт|Мягкие",new int[,]
            {
                { 51, 12,  1, 23, 16}, { -7,  8, 29, -7, 49}, {  8,-56,-10, 15, -9},
                { 20, 52, -2,  8, 30}, { -8,  4, 55,-11, 60}, {-25, -5,-36, -6,-48}
            });
            Series(Nose,4,"noseSize noseWidth nosePronounced noseCurve noseInclination nosePosition bridge tipLift",
                "Тонкий|Короткий|Широкий|Прямой|Курносый|С горбинкой",new int[,]
            {
                {-14,-47, 15,-18,  0,  4, 19,  0}, {-45,  7,-29, 20, 34, 24,-19, 33},
                { 23, 54, 18, 14,-13,-10, -8, -9}, { 26,-17, 36, -6, -7,  0, 30, -5},
                {-21, 19,  7,-36, 55, 11,-28, 62}, { 35, -1, 40, 58,-25,-14, 53,-29}
            });
            Series(Lips,5,"mouthSize lipsSize lipBow leftCorner rightCorner",
                "Тонкие|Широкие|Полные|Бантик|Малые|Изгиб",new int[,]
            {
                {-19,-45,-18, -6, -6}, { 48,  9, -9,  4,  4}, {  5, 54, 24,  8,  8},
                {-15, 23, 65, 17, 17}, {-53,-12, 27, -7, -7}, { 19, 22,-15, 35, 18}
            });
            Series(Forehead,6,"foreheadSize foreheadPosition",
                "Покатый|Прямой|Высокий|Низкий|Рельеф|Плоский",new int[,]
            {
                {-32, 26}, { 21, 20}, {  4, 59}, { -9,-55}, { 62,-22}, {-59,-10}
            });
            Series(Ears,7,"earsSize earsPosition earsRotation earsPitch earsYaw",
                "Малые|Высокие|Прижаты|Разворот|Крупные|Низкие",new int[,]
            {
                {-61,  0, -4,  7,-17}, {-12, 54, -9,-13, 14}, { 12,  2,-11,-19,-58},
                {  4,  9, 37, 24, 54}, { 59,-16,  6, 14, 17}, { 13,-54,-28, -6, 10}
            });
        }

        private void Details()
        {
            Series(Brows,3,"BrowPosition browAngle leftBrow rightBrow lash",
                "Прямые|Дуга|Излом|Низкие|Вразлёт|Акцент",new int[,]
            {
                {51,40,49,49,14,0x523C31}, {61,77,64,64,29,0x694C37},
                {56,87,42,42,47,0x352C2A}, {39,28,40,40,19,0x46342D},
                {66,59,61,61,33,0x8B6B4E}, {48,71,68,49,64,0x342325}
            },ToneChannel.Brows);
            Series(Skin,9,"warmth lightness matte freckles blemish",
                "Лён|Румянец|Веснушки|Песок|Мёд|Олива|Карамель|Бронза|Корица|Какао|Каштан|Умбра",new int[,]
            {
                {45,54,59, 0, 0,0xF1CEB8}, {53,52,45, 5, 0,0xEDBDAE},
                {58,52,51,71,13,0xE2B194}, {55,51,60, 9, 0,0xDAAE86},
                {60,52,42,23, 8,0xC79270}, {46,51,57, 0, 4,0xC5AC8A},
                {54,53,49,33, 0,0xC69877}, {54,51,42, 4, 7,0xBF947A},
                {58,52,54,10, 0,0xB88671}, {48,50,45, 5,13,0xA57964},
                {53,48,54,14, 0,0x966B59}, {49,46,47, 0, 7,0x78554A}
            },ToneChannel.Skin);
            Series(Iris,3,"irisRing irisFibre catchLight rightIris",
                "Кофе|Орех|Янтарь|Олива|Мох|Хвоя|Лагуна|Небо|Сталь|Сланец|Шалфей|Два тона",new int[,]
            {
                {73,62,47,50,0x67422F,-1}, {64,69,55,50,0x947047,-1},
                {59,81,58,50,0xBD8B43,-1}, {70,49,51,50,0x8E904B,-1},
                {58,72,61,50,0x678854,-1}, {80,63,59,50,0x446958,-1},
                {66,75,69,50,0x52A1A7,-1}, {53,64,63,50,0x769EC1,-1},
                {77,41,46,50,0x89969B,-1}, {64,47,52,50,0x425D73,-1},
                {57,51,48,50,0x9BAB8E,-1}, {69,78,58,54,0x618F9B,0xA0783C}
            },ToneChannel.Eyes,ToneChannel.RightEye);
            Series(Makeup,10,"lipColor lipPigment blush eyeShadow liner",
                "Чистый|Тёплый|Нюд|Пудра|Персик|Коралл|Роза|Терракота|Мокко|Вино|Слива|Графика",new int[,]
            {
                {50, 0, 0, 0, 0,      -1,      -1,      -1},
                {54,32,14,18,16,0xAC6253,0xD9886C,0x896957},
                {49,28, 8,13,11,0xB4776D,0xBF8371,0x936E5C},
                {43,38,19,19,20,0xC08A8B,0xB96C79,0xAA888C},
                {47,44,21,24,16,0xD67C63,0xDA8967,0xA46442},
                {58,58,23,22,25,0xCD5241,0xD47260,0xAA785D},
                {61,59,19,28,34,0xAB475B,0xCB7D83,0x955B69},
                {63,67,18,35,26,0xA3422C,0xBE6A4D,0x77412D},
                {52,52,13,41,39,0x8A5145,0x955946,0x4C362E},
                {57,81,16,30,44,0x791D35,0xA74751,0x624250},
                {61,73,17,52,47,0x723150,0xAE617B,0x51384B},
                {44,55,11,42,82,0xA36563,0xC7837A,0x322F37}
            },ToneChannel.Lips,ToneChannel.Blush,ToneChannel.Shadow);
            Series(Marks,11,"scar spot decal decalX decalY decalSize",
                "Без меток|Родинка|Шрам|Ромб|Высоко|У скулы",new int[,]
            {
                { 0, 0, 0,50,50,50}, { 0,77, 0,50,50,50}, {72, 0, 0,50,50,50},
                { 0, 0,68,47,52,35}, { 0, 0,50,25,76,23}, { 0, 0,77,73,37,43}
            });
        }

        private void Style()
        {
            Series(Cut,12,"hairStyle hairLength frontLength sideLength backLength",
                "Каре|Боб|С чёлкой|Каскад|Длинные|На плечи|Ультра|Пробор|Прямые|Пучок|С прядями|Гладко|Овал|Волна|До плеч|Гладь|Хвост|Длинный",new int[,]
            {
                {1,55,47,63,46}, {1,18,33,23,17}, {1,80,74,16,92},
                {3,62,18,28,92}, {3,93,64,76,88}, {3,16,25,19,21},
                {4, 4,18,15,12}, {6,55,66,21,30}, {8,55,49,46,54},
                {2,50,45,46,53}, {2,80,96,88,55}, {2,22,10,14,26},
                {5,22,30,20,18}, {5,89,61,92,83}, {8, 6, 8, 4, 8},
                {8,97,88,98,93}, {7,21,30,31,17}, {7,95,66,72,97}
            });
            Series(Dye,12,"roots tips hairShine",
                "Графит|Эспрессо|Шоколад|Орех|Тёмно-русый|Медь|Янтарь|Пшеница|Песочный|Пепел|Серебро|Вишня",new int[,]
            {
                {45,48,54,0x211F24,0x18181D,0x302E35}, {56,46,41,0x33231E,0x211816,0x422C24},
                {55,46,50,0x52342A,0x35231E,0x6E4535}, {58,51,46,0x714A33,0x4F3127,0x936341},
                {57,51,47,0x796350,0x49392F,0x927860}, {57,50,57,0xA44823,0x693022,0xC36936},
                {62,54,62,0xA36A35,0x69432A,0xC79558}, {53,48,55,0xC89C63,0x896A48,0xE3C48B},
                {61,49,49,0xAC916C,0x725D49,0xD5BD94}, {52,52,47,0x999082,0x605850,0xBBB2AB},
                {49,51,59,0xC9C8C5,0x848489,0xE4E2DB}, {57,52,48,0x62303A,0x321D21,0x894554}
            },ToneChannel.Hair,ToneChannel.Roots,ToneChannel.Tips);
            Series(Beard,13,"beard","Исходная|Гладко|Короткая|Эспаньолка|Круглая|Шкипер",new int[,] { {0}, {1}, {2}, {3}, {4}, {5} });
            Series(Clothes,15,"top bottom shoes wrist",
                "Город|Лето|Стадион|Деним|Вечер|Терра|Лес|Метро|Океан|Молочный|Сирень|Песок|Колледж|Арктика|Кедр|Закат|Сливовый|Залив",new int[,]
            {
                {0,2,1,1,0xE4DACF,0x353942,0xEAE5DC,0x83573C},
                {0,1,1,0,0xEDBF84,0x476780,0xF5F0DC,0xBA8D42},
                {1,1,1,2,0x963735,0x222736,0xEEEDEF,0x22334D},
                {1,2,0,1,0x577898,0x30425C,0x343032,0xAC793E},
                {0,0,0,2,0x37303B,0x1C2126,0x3D2726,0xBB915E},
                {1,0,1,0,0xAD5C40,0xCCAF85,0xF1E5CF,0x985736},
                {2,2,0,0,0x4A6959,0x373F3D,0x594133,0x2F4038},
                {2,0,1,0,0x474758,0x292635,0xD3D7DA,0x69697B},
                {2,1,1,0,0x28778A,0xD5C9AE,0xF4EEE0,0x629BB4},
                {1,2,1,2,0xE1DCCD,0x92816B,0xF1EDE5,0x4A3830},
                {0,1,0,1,0x9E809E,0x554765,0xDCCCD9,0xB8A392},
                {2,2,1,0,0xCDA075,0x76513F,0xE8D8BA,0x976548},
                {3,3,2,0,0x35405C,0x9E5544,0xE9E1D2,0x9C7661},
                {3,2,1,0,0xADC3D1,0x3C4B5A,0xE8EDF2,0x56728B},
                {1,3,2,2,0x576451,0xBFA484,0x463833,0xB3906E},
                {0,3,1,1,0xD97C65,0x50516A,0xE9D1BF,0x9A7553},
                {3,0,2,0,0x6E475E,0x2F2939,0xAA8A92,0x774852},
                {3,1,2,0,0x38757A,0xEAD3AC,0x365364,0x85694C}
            },ToneChannel.Top,ToneChannel.Bottom,ToneChannel.Shoes,ToneChannel.Accessory);
        }

        private void Silhouettes()
        {
            Series(Body,14,"height neckThickness legSeparation waist posture upperMuscle lowerMuscle upperWeight lowerWeight belly legsSize armLength armWidth forearmLength forearmWidth handsSize feetSize",
                "Лёгкая|Атлет|Высокая|Плотная|Компактная|Статная|Бегун|Силовая|Прямая|Округлая|Вытянутая|Баланс",new int[,]
            {
                {-30,-34,-10,-46, 16, -24,-16,-46,-26,-35,-24, -20,-37,-16,-22,-22,-17},
                { 23, 24, 21,-23,-21,  63, 53, -8, 12,-37, 28,   7, 31,  4, 24,  9,  5},
                { 69,-18,  9,-21, -8,  -8,  8,-21,-19,-22,-19,  27,-19, 23,-11, 12, 19},
                {-13, 38, 22, 42, 18,  16, 20, 42, 39, 38, 36,  -9, 32, -5, 28, 17, 15},
                {-64,  2,-17, 12, -9,  15, 20, 11, 16, 10,  7, -25, -5,-21, -7,-21,-25},
                { 45, 16,  5, -8,-43,  21, 13, 14, 26,  6, 18,  14, 12, 13,  8,  5,  8},
                { 16,-14, 17,-38, 24,  14, 61,-30,-16,-40, 31,   8,-13,  9,-12, -5,  8},
                { 36, 52, 33, 22,-14,  77, 46, 27, 21,-17, 29,  14, 55, 10, 43, 20, 19},
                {  6,  3,-14, 28, -8,  11,  8, -8,-17, 10,-14,   9,  4,  4,  1,  7, -1},
                {-16, 13, 22, 20, 16, -12, -4, 31, 58, 33, 48,  -8, 18, -9,  8, -5, -2},
                { 58,-11, 12,-33, -9,  -3, 32,-16,  4,-24, 16,  -6,-12, -9,-11,  3, 15},
                { -6,  4, -7,-10,  7,  19, 28,  4,  9, -9,  7,   2,  7,  2,  4, -1,  3}
            });
            Series(Motion,16,"idle walk expressive response pitch",
                "Спокойно|Энергично|Плавно|Бодро|Сдержанно|Степенно",new int[,]
            {
                {-42,-23,-12,-29,-10}, {48,66,46,64,12}, {-28,-57,34,  4, 21},
                { 26, 36, 32, 27, 24}, { -9, 9,-61,-20,4}, {-58,-44,-32,-51,-37}
            });
        }

        private void Collections()
        {
            // Каждый столбец соответствует отдельной области. Сочетания подобраны вручную.
            void Face(string title, params int[] parts)
            {
                var item = Add(Portrait,title);
                for (int i = 0; i < parts.Length; i++) item.Include(_items[(PresetSection)((int)Jaw+i)][parts[i]]);
            }
            Face("Ясность",   0,1,0,1,0,3,1,0);
            Face("Мягкость",  1,0,1,0,1,2,3,2);
            Face("Контраст",  2,4,2,4,3,0,4,1);
            Face("Характер",  3,3,5,5,5,5,2,4);
            Face("Север",     4,0,0,3,4,1,0,5);
            Face("Искра",     5,2,3,4,1,3,5,3);
            Face("Штиль",     1,5,4,2,0,4,2,1);
            Face("Строгость", 0,3,4,5,5,0,4,4);
            Face("Рельеф",    4,4,2,1,2,2,1,2);
            Face("Гармония",  5,1,1,3,3,5,2,0);
            Face("Фарфор",    0,2,3,0,4,4,3,2);
            Face("Зенит",     2,0,5,2,2,1,0,5);

            void Total(string title, int face, int skin, int iris, int brows, int makeup, int cut,
                int dye, int beard, int body, int clothes, int movement, int age)
            {
                var item = Add(Look,title);
                item.Include(_items[Portrait][face]);
                item.Include(_items[Skin][skin]);
                item.Include(_items[Iris][iris]);
                item.Include(_items[Brows][brows]);
                item.Include(_items[Makeup][makeup]);
                item.Include(_items[Cut][cut]);
                item.Include(_items[Dye][dye]);
                item.Include(_items[Beard][beard]);
                item.Include(_items[Body][body]);
                item.Include(_items[Clothes][clothes]);
                item.Include(_items[Motion][movement]);
                item.Fields.Add((17,"age",age,false));
            }
            Total("Рассвет",    0, 2, 4,1, 4, 3, 5,2, 0, 1,2, 8);
            Total("Гранит",     2, 6, 8,2, 0, 7, 0,2, 1, 7,4,38);
            Total("Лагуна",     4, 8, 1,0, 1, 9, 1,1, 6, 8,3,14);
            Total("Полынь",     6, 5,10,3, 2, 0, 4,3, 2, 6,0,43);
            Total("Корица",     1, 3, 2,4, 6, 5, 6,0, 9, 5,1,20);
            Total("Вишня",      5, 1, 5,5, 9, 2,11,1, 4, 4,3,13);
            Total("Платина",    7, 0, 9,4, 3,10,10,2, 5, 9,5,75);
            Total("Оникс",      8,11, 0,2, 8, 6, 0,0, 7, 2,1,31);
            Total("Миндаль",    9, 4, 1,1, 7,12, 2,3,10,12,2,22);
            Total("Сирень",    10, 7, 7,0,10,17, 9,1,11,15,0,17);
            Total("Причал",     3, 9, 3,3, 0,14, 3,4, 3,13,5,54);
            Total("Солнце",    11,10, 6,5, 5,16, 7,5, 8,17,3,23);
        }
    }
}
