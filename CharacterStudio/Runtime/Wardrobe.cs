#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace CharacterStudio
{
    [Serializable]
    public sealed class StyleItem
    {
        public string slot = "", label = "";
        public int number;
        public UMATextRecipe? recipe;
        public bool Accepts(string race) => recipe == null || recipe.compatibleRaces.Contains(race);
    }

    public partial class CharacterEditor
    {
        [Header("Optional Human 3.0 wardrobe")]
        public StyleItem[] wardrobe = Array.Empty<StyleItem>();
        private static readonly string[] Slots = { "hairStyle", "beard", "top", "bottom", "shoes" };
        private readonly Dictionary<(int index, int key), StudioAvatar> _looks = new();
        private StudioAvatar[] _bases = null!;
        private readonly HashSet<StudioAvatar> _acceptedModels = new();
        private (int index, int key)? _failure;
        private bool _fitting;
        public bool Fitting => _fitting || _ready && Avatar != Model(Index, Desired);
        public string WardrobeNotice { get; private set; } = "";
        private int Desired => Outfit.Key(Variant ?? Face, Comparing && Variant == null);

        public StyleItem? Item(string slot, int n) => Catalog(Index, slot, n);

        private StyleItem? Catalog(int index, string slot, int n)
        {
            string target = TargetSlot(slot);
            string race = options[index].Definition.RaceName;
            return Array.Find(wardrobe, i => i != null && i.slot == slot && i.number == n &&
                (i.recipe == null ? slot == "beard" && n == 1 : i.recipe.wardrobeSlot == target && i.Accepts(race)));
        }

        private static string TargetSlot(string slot) => slot switch
        {
            "hairStyle" => "Hair", "beard" => "Beard", "top" => "Chest", "bottom" => "Legs", _ => "Feet"
        };

        private bool Available(int index, FaceProfile candidate)
        {
            foreach (string slot in Slots)
            {
                int n = Outfit.Index(candidate, slot);
                if (n != 0 && Catalog(index, slot, n) == null) return false;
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
            var copy = Instantiate(options[index]);
            GameObject? go = null;
            bool stored = false;
            try
            {
                var set = copy.WardrobeRecipes.Where(r => r != null).ToList();
                var face = Variant ?? Face;
                foreach (string slot in Slots)
                {
                    int n = Outfit.Index(face, slot);
                    if (n == 0) continue;
                    var item = Item(slot, n);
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
                go.transform.position = Stage;
                var avatar = new StudioAvatar(dca, options[index]);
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
            }
            finally
            {
                if (!stored)
                {
                    if (go != null) Destroy(go);
                    _failure = (index, key);
                    WardrobeNotice = "Предмет недоступен. Отмените правку";
                }
                Destroy(copy);
                _fitting = false;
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
