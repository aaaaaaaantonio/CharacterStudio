#nullable enable
using System;

namespace CharacterStudio
{
    public enum Role { First, Second }

    [Serializable]
    public class ConversationLine
    {
        public Role speaker;
        public string text = "";
        public Emotion mood, response;
        public float reactAfter = .6f;
        public float seconds = 3;
        public SpeechCue[] cues = Array.Empty<SpeechCue>();
        public virtual float Length => seconds;
    }

    public readonly struct ConversationFrame
    {
        public readonly int Index;
        public readonly float Elapsed;
        public readonly bool Speaking, Finished;
        private readonly Role _speaker;
        private readonly Emotion _mood, _response;
        private readonly float _reactionTime;

        internal ConversationFrame(int index, ConversationLine line, float elapsed, bool finished, bool releasing)
        {
            Index = index;
            Elapsed = elapsed;
            Finished = finished;
            Speaking = elapsed >= 0 && elapsed < line.Length && !finished;
            _speaker = line.speaker;
            _mood = releasing ? Emotion.Neutral : line.mood;
            _response = releasing ? Emotion.Neutral : line.response;
            _reactionTime = releasing ? -1 : elapsed - Math.Clamp(line.reactAfter, 0, line.Length);
        }

        public bool Talking(Role role) => Speaking && role == _speaker;

        public Emotion Mood(Role role)
        {
            if (Elapsed < 0) return Emotion.Neutral;
            if (role == _speaker) return _mood;
            return _reactionTime < 0 ? Emotion.Neutral : _response;
        }

        // Короткое движение слушателя после смыслового акцента. Глаза компенсируют наклон головы.
        public float Nod(Role role)
        {
            if (role == _speaker || _reactionTime <= 0 || _reactionTime >= .52f) return 0;
            float wave = MathF.Sin(MathF.PI * _reactionTime / .52f);
            return wave * wave * (_response switch
            {
                Emotion.Surprise or Emotion.Fear => 2.8f,
                Emotion.Neutral => -1.3f,
                _ => -3.2f
            });
        }
    }

    public sealed class Conversation
    {
        private readonly ConversationLine[] _lines;
        private readonly float[] _starts;
        public float Duration { get; }
        public float StartOf(int index) => _starts[index];

        private static bool Valid(ConversationLine? line) => line != null &&
            float.IsFinite(line.Length) && line.Length > 0 && float.IsFinite(line.reactAfter) &&
            (uint)line.speaker <= 1 && (line.cues == null || LipSync.Ordered(line.cues));

        public static bool CanPlay(ConversationLine[]? lines)
        {
            if (lines == null || lines.Length == 0) return false;
            foreach (var line in lines)
                if (!Valid(line)) return false;
            return true;
        }

        public Conversation(ConversationLine[] lines)
        {
            if (lines == null || lines.Length == 0) throw new ArgumentException("Expected lines.", nameof(lines));
            _lines = lines;
            _starts = new float[lines.Length];
            float time = .38f;
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (!Valid(line))
                    throw new ArgumentException("Invalid conversation line " + i, nameof(lines));
                _starts[i] = time;
                time += line.Length + .18f;
            }
            Duration = time + .65f;
        }

        // Единая позиция для звука, обеих ролей и субтитров, в том числе при повторе.
        public ConversationFrame At(float seconds)
        {
            float t = float.IsFinite(seconds) ? Math.Clamp(seconds, 0, Duration) : 0;
            int index = Array.BinarySearch(_starts, t);
            if (index < 0) index = Math.Max(0, ~index - 1);
            return new ConversationFrame(index, _lines[index], t - _starts[index], t >= Duration, t >= Duration - .65f);
        }
    }
}
