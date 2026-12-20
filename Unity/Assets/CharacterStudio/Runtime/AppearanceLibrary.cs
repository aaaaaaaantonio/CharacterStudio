#nullable enable
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CharacterStudio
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

        internal bool CanIdentifyModels => Array.TrueForAll(_modelIds, StudioLook.ValidModelId);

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

        public bool Preview(StudioLook? item)
        {
            if (item == null || !Editing || Conversation != null) return false;
            var profile = Avatar.Profile(options[Index]);
            if (!item.Apply(profile, ModelId) || !Available(Index, profile))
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
            int index = Array.IndexOf(_modelIds, item.model);
            if (index >= 0)
            {
                var source = _bases[index].Profile(options[index]);
                if (item.Apply(source, item.model) && StudioSettings.CopyHairDye(source, Face))
                {
                    LibraryMessage = "Окраска волос перенесена";
                    return true;
                }
            }
            LibraryMessage = "Не удалось прочитать окраску";
            return false;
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
            var candidate = _bases[index].Profile(options[index]);
            if (!item.Apply(candidate, _modelIds[index]) || !Available(index, candidate) ||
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
            Capturing = true;
            try
            {
                // На время снимка скрываем элементы управления. Портрет читаем после отрисовки камеры.
                yield return null;
                yield return new WaitForEndOfFrame();
                if (!Editing || Conversation != null || ModelId != item.model) yield break;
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
