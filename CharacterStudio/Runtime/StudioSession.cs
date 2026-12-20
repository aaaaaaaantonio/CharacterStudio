#nullable enable
using System;

namespace CharacterStudio
{
    public enum StudioOutcome { Applied, Cancelled, Interrupted, InvalidLook, LoadFailed }

    // Вне Applied приложение продолжает пользоваться собственным неизменённым обликом.
    public sealed class StudioResult
    {
        public StudioOutcome Outcome { get; }
        public StudioLook? Look { get; }

        internal StudioResult(StudioOutcome outcome, StudioLook? look)
        {
            Outcome = outcome;
            Look = look;
        }
    }

    // Сеансом управляет адаптер игры в одном потоке. Состояние не зависит от цикла отрисовки.
    public sealed class StudioSession
    {
        private Action<StudioResult>? _completed;
        public StudioLook? Initial { get; }
        public bool IsFinished => _completed == null;

        public StudioSession(StudioLook? initial, Action<StudioResult> completed)
        {
            _completed = completed ?? throw new ArgumentNullException(nameof(completed));
            if (initial != null)
                Initial = initial.Snapshot() ?? throw new ArgumentException("Invalid appearance data.", nameof(initial));
        }

        public bool TryFinish(StudioOutcome outcome, StudioLook? result = null)
        {
            var notify = _completed;
            if (notify == null) return false;
            StudioLook? copy = null;
            switch (outcome)
            {
                case StudioOutcome.Applied:
                    copy = result?.Snapshot();
                    if (copy == null) return false;
                    break;
                case StudioOutcome.Cancelled:
                case StudioOutcome.Interrupted:
                case StudioOutcome.InvalidLook:
                case StudioOutcome.LoadFailed:
                    if (result != null) return false;
                    break;
                default:
                    return false;
            }
            // Клиент может сразу открыть другой редактор, выгрузить сцену или выбросить исключение.
            _completed = null;
            notify(new StudioResult(outcome, copy));
            return true;
        }
    }
}
