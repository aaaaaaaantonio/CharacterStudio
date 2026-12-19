#nullable enable
using System;

namespace CharacterStudio
{
    public enum Viseme { Rest, Closed, Open, Round, Wide, Teeth, Narrow, Soft }

    [Serializable]
    public struct SpeechCue
    {
        public float seconds;
        public Viseme shape;

        public SpeechCue(float seconds, Viseme shape)
        {
            this.seconds = seconds;
            this.shape = shape;
        }
    }

    public readonly struct MouthPose
    {
        public readonly float Open, Width, Contact;
        private readonly bool _speaking;

        // Сохраняем небольшой вклад эмоции, оставляя диапазон для узких гласных и тихих звуков.
        public float JawOpening(ExpressionPose expression) => _speaking
            ? Open + (1 - Open) * expression.Jaw * .15f * (1 - Contact)
            : expression.Jaw;

        internal MouthPose(float open, float width, float contact = 0)
        {
            _speaking = true;
            Open = open;
            Width = width;
            Contact = contact;
        }

        internal static MouthPose For(Viseme shape) => shape switch
        {
            Viseme.Closed => new(0, 0, 1),
            Viseme.Open => new(.91f, .08f),
            Viseme.Round => new(.54f, -.94f),
            Viseme.Wide => new(.32f, .91f),
            Viseme.Teeth => new(.1f, .4f, .65f),
            Viseme.Narrow => new(.18f, -.47f),
            Viseme.Soft => new(.36f, .15f),
            _ => default
        };
    }

    public sealed class LipSync
    {
        private readonly SpeechCue[] _keys;

        public LipSync(SpeechCue[] cues)
        {
            _keys = (SpeechCue[])cues.Clone();
            if (!Ordered(_keys))
                throw new ArgumentException("Expected increasing speech times in seconds.", nameof(cues));
        }

        internal static bool Ordered(SpeechCue[] cues)
        {
            for (int i = 0; i < cues.Length; i++)
            {
                float t = cues[i].seconds;
                if (!float.IsFinite(t) || t < 0 || (i > 0 && t <= cues[i - 1].seconds)) return false;
            }
            return true;
        }

        // Поиск по абсолютному времени поддерживает перемотку, паузу и повтор фразы.
        public MouthPose At(float seconds)
        {
            if (!float.IsFinite(seconds) || seconds < 0 || _keys.Length == 0) return default;
            int lo = 0, hi = _keys.Length;
            while (lo < hi)
            {
                int mid = lo + (hi - lo) / 2;
                if (_keys[mid].seconds <= seconds) lo = mid + 1;
                else hi = mid;
            }

            // Переход начинается немного раньше звука. Короткие согласные всё равно успевают сомкнуть губы.
            int i = lo - 1;
            if (lo < _keys.Length && (i < 0 || _keys[lo].seconds - seconds < seconds - _keys[i].seconds)) i = lo;
            var key = _keys[i];
            float radius = .033f;
            if (i > 0) radius = Math.Min(radius, .44f * (key.seconds - _keys[i - 1].seconds));
            if (i + 1 < _keys.Length) radius = Math.Min(radius, .44f * (_keys[i + 1].seconds - key.seconds));
            var a = i == 0 ? default : MouthPose.For(_keys[i - 1].shape);
            var b = MouthPose.For(key.shape);
            float t = Math.Clamp(.5f + .5f * (seconds - key.seconds) / radius, 0, 1);
            t *= t * (3 - 2 * t);
            return new MouthPose(a.Open + (b.Open - a.Open) * t, a.Width + (b.Width - a.Width) * t,
                a.Contact + (b.Contact - a.Contact) * t);
        }

        // Для неразмеченного звука оцениваем громкость и долю высоких частот в коротком окне.
        public static MouthPose Analyze(float[] pcm, int channels, int sampleRate)
        {
            if (channels <= 0 || sampleRate < 8000 || pcm.Length < channels || pcm.Length % channels != 0)
                return default;
            double power = 0, treble = 0;
            float smooth = 0, alpha = 1 - MathF.Exp(-2 * MathF.PI * 1150 / sampleRate);
            for (int i = 0; i < pcm.Length; i += channels)
            {
                float sample = 0;
                for (int c = 0; c < channels; c++) sample += pcm[i + c];
                sample /= channels;
                if (!float.IsFinite(sample)) return default;
                smooth += alpha * (sample - smooth);
                power += sample * sample;
                treble += (sample - smooth) * (sample - smooth);
            }
            float rms = (float)Math.Sqrt(power / (pcm.Length / channels));
            if (rms <= .004f) return new MouthPose(0, 0);
            float energy = Math.Clamp((rms - .004f) / .096f, 0, 1);
            float bright = Math.Clamp((float)(treble / power) * 2.4f, 0, 1);
            return new MouthPose(MathF.Sqrt(energy) * (.8f - .42f * bright),
                energy * (1.22f * bright - .43f));
        }
    }
}
