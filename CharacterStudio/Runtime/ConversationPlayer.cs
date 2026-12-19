#nullable enable
using System;
using UnityEngine;

namespace CharacterStudio
{
    [Serializable]
    public sealed class SpokenLine : ConversationLine
    {
        public AudioClip? voice;
        public override float Length => voice != null ? voice.length : seconds;

        public static SpokenLine[] Example() => new[]
        {
            new SpokenLine { speaker = Role.First, text = "Лев, я нашла нашу старую камеру!",
                mood = Emotion.Joy, response = Emotion.Surprise, reactAfter = 1.65f, seconds = 3.2f },
            new SpokenLine { speaker = Role.Second, text = "Серьёзно? Я думал, мы её потеряли.",
                mood = Emotion.Surprise, response = Emotion.Sadness, reactAfter = 2.45f, seconds = 3.8f },
            new SpokenLine { speaker = Role.First, text = "А помнишь наш первый поход?",
                mood = Emotion.Joy, response = Emotion.Joy, reactAfter = 1.32f, seconds = 2.5f },
            new SpokenLine { speaker = Role.Second, text = "Когда мы всю ночь искали палатку?",
                mood = Emotion.Joy, response = Emotion.Surprise, reactAfter = 1.46f, seconds = 2.6f },
            new SpokenLine { speaker = Role.First, text = "Да! На плёнке остались те самые кадры.",
                mood = Emotion.Joy, response = Emotion.Joy, reactAfter = 2.15f, seconds = 4 },
            new SpokenLine { speaker = Role.Second, text = "Давай проявим её сегодня!",
                mood = Emotion.Joy, response = Emotion.Joy, reactAfter = 1.13f, seconds = 2.2f }
        };
    }

    public sealed class ConversationPlayer
    {
        public sealed class Participant
        {
            private readonly Dialogue _face = new();
            public FaceMotion Motion { get; private set; }
            public ExpressionPose Expression { get; private set; }
            public MouthPose Mouth { get; private set; }

            internal void Reset() => _face.Reset();

            internal void Animate(StudioAvatar actor, Vector3 target, Role role, ConversationFrame frame,
                float time, float dt, MouthPose speech)
            {
                var idle = FaceMotion.Sample(time + (role == Role.First ? .22 : 2.32));
                var local = actor.Root.InverseTransformDirection(target);
                var look = _face.Look(idle, local.x, local.y, local.z, dt);
                float nod = frame.Nod(role);
                float accent = frame.Talking(role) ? .65f * Mathf.Sin(frame.Elapsed * 4.1f) +
                    .41f * Mathf.Sin(frame.Elapsed * 6.7f) : 0;
                float pitch = nod + accent;
                Motion = new FaceMotion(look.Blink, look.Yaw, look.Pitch - pitch, look.Brow * .55f,
                    look.Warmth * .3f, look.Turn, look.Tilt - .4f * nod, look.Nod + pitch);
                var mood = frame.Mood(role);
                float strength = frame.Talking(role) ? .72f : .91f;
                if (frame.Talking(role) && mood == Emotion.Surprise)
                    strength *= 1 - .8f * Mathf.SmoothStep(0, 1, frame.Elapsed - .65f);
                Expression = _face.Express(mood, strength, dt);
                Mouth = frame.Talking(role) ? speech : default;
                actor.Rig.Apply(Motion, 0, Expression, Mouth);
            }
        }

        private readonly SpokenLine[] _lines;
        private readonly AudioSource _source;
        private readonly LipSync?[] _tracks;
        private readonly SpeechSampler _sampler = new();
        private int _playing = -1;
        public Participant First { get; } = new();
        public Participant Second { get; } = new();
        public Conversation Timeline { get; }
        public float Position { get; private set; }
        public bool Paused { get; private set; }
        public ConversationFrame Frame => Timeline.At(Position);
        public SpokenLine Line => _lines[Frame.Index];
        public int Count => _lines.Length;

        internal ConversationPlayer(SpokenLine[] lines, AudioSource source)
        {
            _source = source;
            _lines = lines;
            Timeline = new Conversation(lines);
            _tracks = new LipSync?[lines.Length];
            for (int i = 0; i < lines.Length; i++)
            {
                var clip = lines[i].voice;
                if (clip != null && clip.loadType == AudioClipLoadType.DecompressOnLoad &&
                    clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                var keys = lines[i].cues;
                if (keys != null && keys.Length > 0) _tracks[i] = new LipSync(keys);
            }
        }

        public void Replay()
        {
            _source.Stop();
            _playing = -1;
            Position = 0;
            Paused = false;
            First.Reset();
            Second.Reset();
        }

        public void TogglePause()
        {
            if (Frame.Finished) { Replay(); return; }
            Paused = !Paused;
            if (_playing < 0) return;
            if (Paused) _source.Pause();
            else _source.UnPause();
        }

        // Во время речи ведущие часы у AudioSource. Между фразами и в немой сцене идёт время просмотра.
        private void Advance(float dt)
        {
            if (_playing >= 0 && _source.isPlaying)
            {
                float start = Timeline.StartOf(_playing);
                Position = Mathf.Max(Position, start + _source.timeSamples / (float)_source.clip.frequency);
                return;
            }
            // Сбой устройства и конец записи дают одинаковый isPlaying. До конца строки
            // продолжаем по времени просмотра, не пропускаем реакцию и не перезапускаем звук.
            var previous = Frame;
            int next = previous.Elapsed < 0 ? 0 : previous.Index + 1;
            float limit = next < Count ? Timeline.StartOf(next) : Timeline.Duration;
            Position = Mathf.Min(limit, Position + dt);
            var frame = Frame;
            if (!frame.Speaking)
            {
                if (_playing >= 0) _source.Stop();
                _playing = -1;
                return;
            }
            var clip = _lines[frame.Index].voice;
            if (clip == null || _playing == frame.Index) return;
            _playing = frame.Index;
            if (!_source.isActiveAndEnabled || clip.loadState == AudioDataLoadState.Failed) return;
            _source.clip = clip;
            _source.Play();
        }

        private MouthPose Speech(ConversationFrame frame)
        {
            if (!frame.Speaking) return default;
            var line = _lines[frame.Index];
            var track = _tracks[frame.Index];
            if (track != null) return track.At(frame.Elapsed);
            if (line.voice != null)
            {
                if (_playing >= 0 && _source.isPlaying) return _sampler.Sample(_source);
                if (line.voice.loadState == AudioDataLoadState.Loaded &&
                    line.voice.loadType == AudioClipLoadType.DecompressOnLoad)
                    return _sampler.Sample(line.voice, (int)(frame.Elapsed * line.voice.frequency));
            }

            // Немой эскиз без звука и меток. Один условный слог на несколько букв.
            if (string.IsNullOrWhiteSpace(line.text)) return default;
            float t = frame.Elapsed / line.Length;
            float phase = Mathf.PI * Mathf.Max(1, Mathf.RoundToInt(line.text.Length / 3f)) * t;
            float open = Mathf.Sin(phase);
            return new MouthPose(.52f * open * open, .32f * Mathf.Sin(phase * .76f));
        }

        internal void Animate(StudioAvatar first, StudioAvatar second, float dt, float? sampleTime)
        {
            if (Paused || (Frame.Finished && !sampleTime.HasValue)) return;
            if (sampleTime.HasValue) Position = Mathf.Clamp(sampleTime.Value, 0, Timeline.Duration);
            else Advance(dt);
            var frame = Frame;
            var mouth = Speech(frame);
            // Снимаем обе цели до поворота голов, чтобы порядок обновления лиц не влиял на взгляд.
            var direction = second.Rig.CurrentEyes - first.Rig.CurrentEyes;
            First.Animate(first, direction, Role.First, frame, Position, dt, mouth);
            Second.Animate(second, -direction, Role.Second, frame, Position, dt, mouth);
        }
    }
}
