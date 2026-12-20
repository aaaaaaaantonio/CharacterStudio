#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace Forma
{
    [Serializable]
    public sealed class StyleItem
    {
        public string slot = "", label = "", id = "";
        public int number;
        public UMATextRecipe? recipe;
        public bool Accepts(string race) => recipe == null || recipe.compatibleRaces.Contains(race);
    }

    public partial class CharacterEditor
    {
        [Header("Optional Human 3.0 wardrobe")]
        public StyleItem[] wardrobe = Array.Empty<StyleItem>();
        private static readonly string[] Slots = { "hairStyle", "beard", "top", "bottom", "shoes", "inner" };
        private readonly Dictionary<(int index, int key), StudioAvatar> _looks = new();
        private StudioAvatar[] _bases = null!;
        private readonly HashSet<StudioAvatar> _acceptedModels = new();
        private (int index, int key)? _failure;
        private bool _fitting;
        public bool Fitting => _fitting || _ready && Avatar != Model(Index, Desired);
        internal bool WardrobeFailed => _ready && _failure == (Index, Desired);
        public string WardrobeNotice { get; private set; } = "";
        private int Desired => Outfit.Key(Variant ?? Face, Comparing && Variant == null);

        public StyleItem? Item(string slot, int n) => Catalog(Index, slot, n);

        internal bool OriginalItem(string slot, int n) => n == 0 ||
            Item(slot,n)?.recipe is { } recipe && options[Index].WardrobeRecipes.Contains(recipe);

        private StyleItem? Catalog(int index, string slot, int n)
        {
            string? id = ProfileSchema.ItemId(slot, n);
            if (n <= 0 || id == null) return null;
            string target = TargetSlot(slot);
            string race = options[index].Definition.RaceName;
            StyleItem? found = null;
            foreach (var item in wardrobe)
            {
                if (item == null || item.slot != slot) continue;
                // Только старые каталоги без ID опираются на номер. Порядок карточек произволен.
                if (string.IsNullOrEmpty(item.id) ? item.number != n : item.id != id) continue;
                if (item.recipe == null ? id != "beard.shaved" :
                    item.recipe.wardrobeSlot != target || !item.Accepts(race)) continue;
                if (found != null) return null;
                found = item;
            }
            return found;
        }

        private static string TargetSlot(string slot) => slot switch
        {
            "hairStyle" => "Hair", "beard" => "Beard", "top" => "Chest", "bottom" => "Legs",
            "inner" => "TopUnderlayer", _ => "Feet"
        };

        private bool Available(int index, FaceProfile candidate)
        {
            foreach (string slot in Slots)
            {
                if (slot=="hairStyle" || slot=="beard")
                {
                    int n=Outfit.Index(candidate,slot);
                    if (n!=0 && Catalog(index,slot,n)==null) return false;
                    continue;
                }
                // Проверяем и скрытые наряды до применения файла.
                for (int set=0; set<OutfitSet.Count; set++)
                {
                    int n=OutfitSet.Item(candidate,set,slot);
                    if (n!=0 && Catalog(index,slot,n)==null) return false;
                }
            }
            return true;
        }

        internal bool CanWear(int number) => number == 0 || Item("top", number) != null &&
            Item("bottom", number) != null && (number != 1 || Item("shoes", 1) != null);

        private StudioAvatar? Model(int i, int key) =>
            key == 0 ? _bases[i] : _looks.TryGetValue((i, key), out var model) ? model : null;

        private void UpdateClothes()
        {
            int key = Desired;
            var model = Model(Index, key);
            if (model == null)
            {
                if (!_fitting && _failure != (Index, key))
                {
                    if (Available(Index, Variant ?? Face)) StartCoroutine(Fit(Index, key));
                    else WardrobeNotice = "Предмет недоступен. Отмените правку";
                }
                return;
            }
            _failure = null;
            WardrobeNotice = "";
            if (model == Avatar) return;
            Avatar.Show(false);
            _people[Index] = model;
            model.Show(true);
            _applyPending = true;
        }

        // Старый персонаж остаётся видимым до появления готового меша. Спешная смена выбора
        // не может применить предыдущий результат к другому образу.
        private IEnumerator Fit(int index, int key)
        {
            _fitting = true;
            WardrobeNotice = "Примерка…";
            bool stored = false;
            try
            {
                yield return Assemble(index, key, (avatar, dca) =>
                {
                    avatar.Root.position = Stage;
                    PrepareModel(avatar, dca);
                    avatar.Show(false);
                    _looks.Add((index, key), avatar);
                    stored = true;
                    // В памяти остаются принятые и последние примеренные комплекты.
                    foreach (var stale in _looks.Where(p => p.Value != avatar && !_people.Contains(p.Value)
                        && !_acceptedModels.Contains(p.Value)).Take(Math.Max(0, _looks.Count - 5)).ToArray())
                    {
                        _looks.Remove(stale.Key);
                        ForgetModel(stale.Value);
                        stale.Value.Release();
                        Destroy(stale.Value.Root.gameObject);
                    }
                });
            }
            finally
            {
                if (!stored)
                {
                    _failure = (index, key);
                    WardrobeNotice = "Предмет недоступен. Отмените правку";
                }
                _fitting = false;
            }
        }

        // Для карточек и примерки используем одинаковые предметы. Модель карточки
        // остаётся вне сцены портрета и не регистрируется среди участников.
        private IEnumerator Assemble(int index, int key, Action<StudioAvatar,DynamicCharacterAvatar> ready)
        {
            var copy = Instantiate(options[index]);
            GameObject? go = null;
            bool handedOff = false;
            try
            {
                var set = copy.WardrobeRecipes.Where(r => r != null).ToList();
                for (int i = 0; i < Slots.Length; i++)
                {
                    string slot = Slots[i];
                    int n = (key >> (4 * i)) & 15;
                    if (n == 0) continue;
                    var item = Catalog(index, slot, n);
                    if (item == null) yield break;
                    string target = TargetSlot(slot);
                    set.RemoveAll(r => r.wardrobeSlot == target);
                    if (item.recipe != null) set.Add(item.recipe);
                }
                copy.WardrobeRecipes = set.ToArray();
                copy.Definition.Wardrobe = set.Select(r => r.name).ToArray();
                go = Instantiate(prefab, Stage + Vector3.down * 120, Quaternion.identity, transform);
                var dca = go.GetComponent<DynamicCharacterAvatar>();
                dca.inheritGeneratorQuality = false;
                dca.markNotReadable = false;
                dca.InitializeAvatar();
                dca.InitializeFromPreset(copy);
                int count = 0;
                do
                {
                    if (count++ > 900) yield break;
                    yield return null;
                } while (go.GetComponentInChildren<SkinnedMeshRenderer>()?.sharedMesh == null);
                yield return null;
                yield return null;
                var animator = go.GetComponent<Animator>();
                if (animator != null) animator.enabled = false;
                foreach (var chain in go.GetComponentsInChildren<UMAChainJiggle>(true)) chain.enabled = false;
                var avatar = new StudioAvatar(dca, options[index]);
                ready(avatar, dca);
                handedOff = true;
            }
            finally
            {
                if (!handedOff && go != null) Destroy(go);
                Destroy(copy);
            }
        }

        protected virtual void ForgetModel(StudioAvatar actor) { }

        private void RestoreClothes()
        {
            _acceptedModels.Clear();
            for (int i = 0; i < _people.Length; i++)
            {
                var model = Model(i, Outfit.Key(_faces[i], false)) ?? _bases[i];
                _acceptedModels.Add(model);
                if (_people[i] == model) continue;
                _people[i].Show(false);
                _people[i] = model;
            }
        }
    }
}
