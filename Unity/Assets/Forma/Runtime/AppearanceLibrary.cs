#nullable enable
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Forma
{
    public partial class CharacterEditor
    {
        [Header("Local looks")]
        public string[] modelIds = Array.Empty<string>();
        public bool LibraryOpen { get => Page == StudioPage.Library; set => SetPage(StudioPage.Library, value); }
        public string ModelId => _modelIds[Index];
        public bool Capturing { get; private set; }
        public FaceProfile? Variant { get; private set; }
        public string VariantName { get; private set; } = "";
        public string LibraryMessage { get; private set; } = "";
        private string[] _modelIds = null!;
        private StudioLook?[,] _variants = null!;
        private StudioShelf? _shelf;
        public StudioShelf Shelf => _shelf ??= new StudioShelf(Path.Combine(Application.dataPath, "..", "StudioLooks"));

        internal bool CanIdentifyModels => ProfileSchema.ValidModels(_modelIds);
        public ProfileSchema DescribeProfile() => ProfileSchema.Describe(Face, ModelId);

        private void InitializeLooks()
        {
            _variants = new StudioLook?[options.Length, 2];
            _modelIds = new string[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                if (i < modelIds.Length && !string.IsNullOrWhiteSpace(modelIds[i])) _modelIds[i] = modelIds[i].Trim();
                else
                {
                    var definition = options[i].Definition;
                    var signature = definition.RaceName + "|" + string.Join("|", definition.Dna
                        .OrderBy(item => item.Name, StringComparer.Ordinal)
                        .Select(item => item.Name + "=" + item.Value.ToString("R", CultureInfo.InvariantCulture)));
                    _modelIds[i] = Hash128.Compute(signature).ToString();
                }
            }
        }

        public void SetShelf(StudioShelf shelf)
        {
            _shelf?.Release();
            _shelf = shelf;
            LibraryMessage = shelf.Notice;
        }

        public StudioLook? SavedVariant(int n) => (uint)n < 2 ? _variants[Index, n] : null;

        public void Remember(int n)
        {
            if ((uint)n >= 2 || !Editing || Comparing || Conversation != null) return;
            _variants[Index, n] = StudioLook.Capture(Face, ModelId, n == 0 ? "Вариант A" : "Вариант B");
            LibraryMessage = "Записан вариант " + (n == 0 ? "A" : "B");
        }

        // Даже при переносе одного раздела полный файл сначала проверяем на его собственной основе.
        private FaceProfile? Candidate(StudioLook item, int index)
        {
            if (!CanIdentifyModels || (uint)index >= _modelIds.Length || item.model != _modelIds[index]) return null;
            var profile = _bases[index].Profile(options[index]);
            return item.Apply(profile, _modelIds[index]) && Available(index, profile) ? profile : null;
        }

        private bool ValidDraft() => Candidate(StudioLook.Capture(Face, ModelId, "Draft"), Index) != null;

        private bool CanTransfer => Editing && !Comparing && !Fitting && !Capturing && Conversation == null && !CheckOpen;

        public bool PasteGarment(StudioLook? source, string slot)
        {
            if (!CanTransfer || source == null || slot is not ("top" or "bottom" or "shoes" or "wrist" or "inner"))
                return false;
            var donor = Candidate(source, Index);
            return donor != null && ValidDraft() && Outfit.Transfer(donor, Face, slot);
        }

        // Все источники этой операции уже входят в проверяемые четыре комплекта.
        public bool ApplyOutfitTransfer(OutfitChange[] changes) =>
            CanTransfer && ValidDraft() && OutfitSet.Apply(Face, changes);

        public bool Preview(StudioLook? item)
        {
            if (item == null || !Editing || Conversation != null) return false;
            var profile = Candidate(item, Index);
            if (profile == null)
            {
                LibraryMessage = "Несовместимая основа или предмет";
                return false;
            }
            Variant = profile;
            VariantName = item.title;
            Comparing = true;
            return true;
        }

        public bool RestoreHairDye(StudioLook? item)
        {
            if (item == null || !Editing || Comparing || Fitting || Conversation != null || Capturing) return false;
            var source = Candidate(item, Array.IndexOf(_modelIds, item.model));
            return RestoreHairPalette(source == null ? null : HairDyeRecipe.Capture(source));
        }

        public bool RestoreHairPalette(HairDyeRecipe? recipe)
        {
            if (!Editing || Comparing || Fitting || Conversation != null || Capturing) return false;
            bool restored = recipe?.Apply(Face) == true;
            LibraryMessage = restored ? "Окраска волос перенесена" : "Не удалось прочитать окраску";
            return restored;
        }

        public bool RestoreLook(StudioLook? item, int group = -1)
        {
            if (item == null || !Editing || Conversation != null) return false;
            int index = item.model == ModelId ? Index : Array.IndexOf(_modelIds, item.model);
            if (index < 0 || (index != Index && group != -1))
            {
                LibraryMessage = "Несовместимая основа";
                return false;
            }
            if (Candidate(item, index) == null ||
                !item.Apply(_faces[index], _modelIds[index], group))
            {
                LibraryMessage = "Несовместимый облик";
                return false;
            }
            Comparing = false;
            if (index != Index) Select(index);
            LibraryMessage = group == -1 ? "Облик в черновике" : "Область восстановлена";
            return true;
        }

        public IEnumerator SaveLook(int slot, string title, bool replace)
        {
            if (!Editing || CheckOpen || Fitting || Capturing || Conversation != null || Comparing) yield break;
            var item = StudioLook.Capture(Face, ModelId, title);
            if (!item.ValidHeader) { LibraryMessage = "Дайте образу имя"; yield break; }
            if (Candidate(item,Index) == null) { LibraryMessage = "Несовместимый облик"; yield break; }
            Capturing = true;
            try
            {
                // На время снимка скрываем элементы управления. Портрет читаем после отрисовки камеры.
                yield return null;
                yield return new WaitForEndOfFrame();
                if (!Editing || Conversation != null || ModelId != item.model) yield break;
                if (Candidate(item,Index) == null) { LibraryMessage = "Несовместимый облик"; yield break; }
                item.thumbnail = PortraitIcon.Capture(portraitCamera, Avatar);
                Shelf.Save(slot, item, replace);
                LibraryMessage = Shelf.Notice;
            }
            finally { Capturing = false; }
        }

        protected virtual void OnDestroy()
        {
            ClearCards();
            ReleaseMannequin();
            _shelf?.Release();
            if (_sample != null) Destroy(_sample);
            if (_seatMaterial != null) Destroy(_seatMaterial);
            _panel?.Release();
            if (_people != null)
                foreach (var actor in _people.Concat(_bases ?? Array.Empty<StudioAvatar>()).Concat(_looks.Values).Distinct()) actor?.Release();
            if (_portraits != null)
                foreach (var image in _portraits) if (image != null) Destroy(image);
        }
    }
}
