#nullable enable
using System;
using UnityEngine;

namespace CharacterStudio
{
    // Один клиент получает весь ввод редактора до завершения запроса.
    public sealed class StudioHost : MonoBehaviour
    {
        public CharacterEditor template = null!;
        public Camera portraitCamera = null!;
        private HostedEditor? _editor;
        public bool IsBusy => _editor != null;
        public bool IsReady => _editor != null && _editor.Interactive;
        public CharacterEditor? Editor => IsReady ? _editor : null;

        public bool TryOpen(StudioLook? initial, Action<StudioResult> completed)
        {
            if (completed == null) throw new ArgumentNullException(nameof(completed));
            if (!isActiveAndEnabled || IsBusy) return false;
            foreach (var other in FindObjectsByType<CharacterEditor>())
                if (other.isActiveAndEnabled && (other.Editing || other is HostedEditor)) return false;

            StudioSession session;
            try { session = new StudioSession(initial, completed); }
            catch (ArgumentException)
            {
                completed(new StudioResult(StudioOutcome.InvalidLook, null));
                return true;
            }
            if (portraitCamera == null || template == null || template.isActiveAndEnabled ||
                template.prefab == null || template.options == null || template.options.Length is < 1 or > 4)
            {
                session.TryFinish(StudioOutcome.LoadFailed);
                return true;
            }

            // Не копируем иерархию клиента, её обработчики, предыдущий черновик или другие компоненты.
            var stage = new GameObject("CharacterStudio session");
            stage.transform.SetParent(transform, false);
            _editor = stage.AddComponent<HostedEditor>();
            _editor.Configure(this, session);
            return true;
        }

        public bool TryApply()
        {
            var editor = _editor;
            if (editor == null || !editor.Interactive || editor.Comparing || editor.Capturing ||
                editor.Conversation != null) return false;
            editor.Close(true);
            return !ReferenceEquals(_editor, editor);
        }

        public bool Cancel()
        {
            if (_editor == null) return false;
            _editor.End(StudioOutcome.Cancelled);
            return true;
        }

        internal void Detach(HostedEditor editor)
        {
            if (!ReferenceEquals(editor, _editor)) return;
            _editor = null;
            // После возврата клиент имеет право синхронно открыть ещё один сеанс.
            editor.enabled = false;
            if (editor.gameObject.activeInHierarchy) editor.gameObject.SetActive(false);
            Destroy(editor.gameObject);
        }

        private void OnDisable()
        {
            if (_editor != null) _editor.End(StudioOutcome.Interrupted);
        }
    }
}
