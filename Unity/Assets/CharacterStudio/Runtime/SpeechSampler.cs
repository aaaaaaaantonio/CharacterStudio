#nullable enable
using System;
using UnityEngine;

namespace CharacterStudio
{
    // Окно привязано к номеру звукового отсчёта. Частота кадров не задаёт положение реплики.
    public sealed class SpeechSampler
    {
        private float[] _pcm = Array.Empty<float>();
        private readonly float[] _output = new float[2048];

        public MouthPose Sample(AudioClip clip, int sample)
        {
            if (clip == null || clip.loadState != AudioDataLoadState.Loaded || sample < 0 ||
                sample >= clip.samples || clip.loadType != AudioClipLoadType.DecompressOnLoad) return default;
            int window = Math.Min(clip.samples, Math.Max(1, clip.frequency / 25));
            int length = window * clip.channels;
            if (_pcm.Length != length) _pcm = new float[length];
            int start = Math.Clamp(sample - window / 2, 0, clip.samples - window);
            return clip.GetData(_pcm, start) ? LipSync.Analyze(_pcm, clip.channels, clip.frequency) : default;
        }

        public MouthPose Sample(AudioSource source)
        {
            if (source == null || !source.isPlaying) return default;
            var clip = source.clip;
            if (clip != null && clip.loadType == AudioClipLoadType.DecompressOnLoad)
                return Sample(clip, source.timeSamples);
            source.GetOutputData(_output, 0);
            return LipSync.Analyze(_output, 1, AudioSettings.outputSampleRate);
        }
    }
}
