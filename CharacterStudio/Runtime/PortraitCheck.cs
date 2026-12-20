#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public enum PortraitLightMode { Neutral, Daylight, Warm }

    public partial class CharacterEditor
    {
        public PortraitLightMode LightMode { get; set; }
        public bool CheckOpen { get => Page == StudioPage.Check; set => SetPage(StudioPage.Check, value); }
        public bool HidePanel { get; set; }
        public bool PreviewPlaying { get; set; }
        public float PoseTime { get; set; }
        public const float PreviewDuration = 6;
        private readonly LipSync _syllables = new(new[]
        {
            new SpeechCue(0, Viseme.Rest), new SpeechCue(4.04f, Viseme.Closed),
            new SpeechCue(4.21f, Viseme.Open), new SpeechCue(4.54f, Viseme.Narrow),
            new SpeechCue(4.83f, Viseme.Round), new SpeechCue(5.07f, Viseme.Wide),
            new SpeechCue(5.28f, Viseme.Closed), new SpeechCue(5.51f, Viseme.Soft),
            new SpeechCue(5.75f, Viseme.Rest)
        });

        private void StudioLighting(PortraitLightMode mode)
        {
            bool day = mode == PortraitLightMode.Daylight;
            bool warm = mode == PortraitLightMode.Warm;
            _light.color = day ? new Color(.86f, .94f, 1) : warm ?
                new Color(1, .77f, .55f) : new Color(1, .946f, .883f);
            _light.intensity = day ? 2.15f : warm ? 1.68f : 2.03f;
            _fill.intensity = day ? .48f : warm ? .12f : .215f;
            _rim.intensity = warm ? 1.36f : .94f;
            _rim.color = day ? new Color(.86f, .92f, 1f) : new Color(1, .88f, .72f);
        }

        private void CheckPose(float dt)
        {
            if (PreviewPlaying && !Comparing)
            {
                PoseTime = Mathf.Min(PreviewDuration, PoseTime + dt);
                if (PoseTime >= PreviewDuration) PreviewPlaying = false;
            }
            float t = Mathf.Clamp(PoseTime, 0, PreviewDuration);
            static float Pulse(float time, float center, float radius) =>
                Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 - Mathf.Abs(time - center) / radius));
            float glance = Pulse(t, 1.1f, .9f);
            float turn = Pulse(t, 1.3f, .85f);
            CurrentMotion = new FaceMotion(Pulse(t, 1.87f, .115f), glance * 13, glance * 2, turn * .35f,
                0, turn * 6, turn * .9f);
            CurrentMouth = _syllables.At(t);
            CurrentEmotion = default;
            Avatar.Rig.Apply(CurrentMotion, Pulse(t, 3, 1), CurrentEmotion, CurrentMouth);
        }

        public void OpenCheck()
        {
            if (!Editing || Conversation != null || Comparing) return;
            StopSpeech();
            LibraryOpen = OptionsOpen = DialoguePanel = false;
            CheckOpen = !CheckOpen;
            PoseTime = 0;
            PreviewPlaying = false;
        }
    }

    internal sealed partial class FacePanel
    {
        private static readonly string[] Lamps = { "Студия", "День", "Вечер" };
        private static readonly string[] Poses = { "Покой", "Взгляд", "Улыбка", "Речь" };
        private static readonly float[] Moments = { 0, 1.18f, 3, 4.83f };
        private void CheckPortrait(CharacterEditor viewer, float start, float height)
        {
            float x = start + 26, y = Mathf.Max(0, (height - 728) * .5f);
            Fill(new Rect(start, 0, Width, height), Paper);
            Text(new Rect(x, y + 15, 218, 34), "Проверка", _title, Ink);
            if (Button(new Rect(x + 238, y + 16, 100, 34), "К лицу", Pine, Paper))
            {
                viewer.Comparing = false;
                viewer.OpenCheck();
                return;
            }
            Text(new Rect(x, y + 77, 338, 23), "ОСВЕЩЕНИЕ", _small, Pine);
            for (int i = 0; i < Lamps.Length; i++)
            {
                bool on = (int)viewer.LightMode == i;
                if (Button(new Rect(x + i * 115, y + 110, 108, 40), Lamps[i], on ? Pine : Stone, on ? Paper : Ink))
                    viewer.LightMode = (PortraitLightMode)i;
            }
            Text(new Rect(x, y + 181, 338, 23), "КОНТРОЛЬНЫЕ КАДРЫ", _small, Pine);
            for (int i = 0; i < Moments.Length; i++)
            {
                bool on = Mathf.Abs(viewer.PoseTime - Moments[i]) < .02f;
                if (Button(new Rect(x + i % 2 * 174, y + 215 + i / 2 * 46, 164, 40),
                    Poses[i], on ? Gold : Stone, Ink))
                {
                    viewer.PreviewPlaying = false;
                    viewer.PoseTime = Moments[i];
                }
            }
            Text(new Rect(x, y + 328, 200, 30), "Движение лица", _label, Ink);
            Text(new Rect(x + 215, y + 328, 123, 30), $"{viewer.PoseTime:F2} / 6 с", _button, Pine);
            if (Drag(new Rect(x, y + 360, 338, 32), out var p))
            {
                viewer.PoseTime = Mathf.InverseLerp(x + 9, x + 329, p.x) * CharacterEditor.PreviewDuration;
                viewer.PreviewPlaying = false;
            }
            Fill(new Rect(x + 9, y + 374, 320, 4), Line, 2);
            float width = 320 * viewer.PoseTime / CharacterEditor.PreviewDuration;
            Fill(new Rect(x + 9, y + 374, width, 4), Pine, 2);
            Fill(new Rect(x + width, y + 367, 18, 18), Pine, 9);
            if (Button(new Rect(x, y + 404, 338, 43), viewer.PreviewPlaying ? "Пауза" : "Проиграть", Pine, Paper))
            {
                if (viewer.PoseTime >= CharacterEditor.PreviewDuration) viewer.PoseTime = 0;
                viewer.Comparing = false;
                viewer.PreviewPlaying = !viewer.PreviewPlaying;
            }
            Text(new Rect(x, y + 464, 338, 22), "СРАВНЕНИЕ В ОДНОМ КАДРЕ", _small, Pine);
            for (int i = 0; i < 2; i++)
            {
                var item = viewer.SavedVariant(i);
                bool on = viewer.Comparing && viewer.VariantName == item?.title && viewer.Variant != null;
                if (Button(new Rect(x + 174 * i, y + 497, 164, 39),
                    item?.title ?? (i == 0 ? "Запомнить A" : "Запомнить B"), on ? Gold : Stone, Ink))
                {
                    viewer.PreviewPlaying = false;
                    if (item == null) viewer.Remember(i);
                    else viewer.Preview(item);
                }
            }
            if (Button(new Rect(x, y + 548, 338, 39), viewer.Comparing ? "К правкам" : "Исходная внешность", Ink, Paper))
            {
                viewer.PreviewPlaying = false;
                viewer.Comparing = !viewer.Comparing;
            }
            Text(new Rect(x, y + 600, 338, 39), "Речь проверяется без звука", _hint, Muted);
            if (Button(new Rect(x, y + 660, 338, 44), "Скрыть панель    H", Stone, Ink)) viewer.HidePanel = true;
        }
    }
}
