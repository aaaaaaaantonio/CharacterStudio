#nullable enable
using System;
using System.Collections;
using UnityEngine;

namespace CharacterStudio
{
    // Временный экземпляр с собственными моделями, освещением, вводом и историей.
    internal sealed class HostedEditor : CharacterEditor
    {
        private StudioHost _host = null!;
        private StudioSession? _session;
        private StudioOutcome _exit = StudioOutcome.Cancelled;
        private bool _presented;
        protected override bool ShowLauncher => false;
        internal bool Interactive => _presented && Editing && !Fitting && portraitCamera != null && _session != null;

        internal void Configure(StudioHost host, StudioSession session)
        {
            _host = host;
            _session = session;
            var source = host.template;
            portraitCamera = host.portraitCamera;
            prefab = source.prefab;
            options = (UMA.CharacterSystem.UMAPreset[])source.options.Clone();
            wardrobe = (StyleItem[]?)source.wardrobe?.Clone() ?? Array.Empty<StyleItem>();
            modelIds = (string[]?)source.modelIds?.Clone() ?? Array.Empty<string>();
            previewSpeech = source.previewSpeech;
            speechCues = (SpeechCue[]?)source.speechCues?.Clone() ?? Array.Empty<SpeechCue>();
            conversationPreset = source.conversationPreset;
        }

        protected override IEnumerator Start()
        {
            if (portraitCamera == null || prefab == null ||
                prefab.GetComponent<UMA.CharacterSystem.DynamicCharacterAvatar>() == null)
            {
                End(StudioOutcome.LoadFailed);
                yield break;
            }
            var loading = base.Start();
            while (_session != null)
            {
                if (portraitCamera == null)
                {
                    End(StudioOutcome.LoadFailed);
                    yield break;
                }
                bool more;
                try { more = loading.MoveNext(); }
                catch (Exception failure) when (_session != null)
                {
                    Debug.LogWarning("CharacterStudio model load failed: " + failure.Message, this);
                    End(StudioOutcome.LoadFailed);
                    yield break;
                }
                if (!more) yield break;
                yield return loading.Current;
            }
        }

        protected override void Ready()
        {
            if (_session == null) return;
            if (!CanIdentifyModels)
            {
                End(StudioOutcome.LoadFailed);
                return;
            }
            Open();
            if (_session.Initial == null) return;
            if (!RestoreLook(_session.Initial))
            {
                End(StudioOutcome.InvalidLook);
                return;
            }
            // Исходный облик игры — исходная точка истории, без лишнего шага отмены.
            Face.Commit();
        }

        protected override void LateUpdate()
        {
            if (_session == null) return;
            if (portraitCamera == null || WardrobeFailed)
            {
                End(StudioOutcome.LoadFailed);
                return;
            }
            base.LateUpdate();
            if (Editing && !Fitting) _presented = true;
        }

        protected override void OnGUI()
        {
            if (_session == null) return;
            if (!_presented)
            {
                GUI.Box(new Rect(16, 16, 233, 38), "Загрузка модели…");
                if (Event.current.type == EventType.KeyUp && Event.current.keyCode == KeyCode.Escape)
                {
                    Event.current.Use();
                    End(StudioOutcome.Cancelled);
                }
                return;
            }
            base.OnGUI();
        }

        internal void End(StudioOutcome reason)
        {
            if (_session == null) return;
            _exit = reason;
            if (Editing) Close(false);
            else Closed(false);
        }

        protected override void Closed(bool applied)
        {
            var session = _session;
            if (session == null) return;
            _session = null;
            var result = applied ? StudioLook.Capture(Face, ModelId, session.Initial?.title ?? "Персонаж") : null;
            _host.Detach(this);
            // Даже несовместимый результат адаптера должен разблокировать клиент игры.
            if (!session.TryFinish(applied ? StudioOutcome.Applied : _exit, result))
                session.TryFinish(StudioOutcome.LoadFailed);
        }

        protected override void OnDisable() => End(StudioOutcome.Interrupted);
    }
}
