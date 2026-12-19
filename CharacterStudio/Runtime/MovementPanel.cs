#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        public bool MovementOpen { get => Page == StudioPage.Movement; set => SetPage(StudioPage.Movement, value); }
        public bool PairActive => Editing && MovementOpen && _pair && options.Length > 1;
        public bool WalkPreview
        {
            get => _walking && Pose == StudioPose.Walk;
            set
            {
                _walking = value;
                if (value) { Pose = StudioPose.Walk; WalkPaused = false; }
            }
        }
        private bool _walking;
        private readonly Dialogue _listenerPreview = new();
        private bool _pair;
        private AudioClip? _sample;
        private readonly LipSync _soundShapes = new(new[]
        {
            new SpeechCue(0, Viseme.Rest), new SpeechCue(.12f, Viseme.Closed),
            new SpeechCue(.26f, Viseme.Open), new SpeechCue(.57f, Viseme.Closed),
            new SpeechCue(.76f, Viseme.Wide), new SpeechCue(1.05f, Viseme.Closed),
            new SpeechCue(1.27f, Viseme.Round), new SpeechCue(1.68f, Viseme.Rest)
        });

        public void PreviewPair(bool show)
        {
            if (!show) { EndPair(); return; }
            if (!Editing || options.Length < 2 || Conversation != null || Comparing || Fitting) return;
            MovementOpen = true;
            WalkPreview = false;
            ShowPartner();
            _listenerPreview.Reset();
            _pair = true;
        }

        private void EndPair()
        {
            if (!_pair) return;
            Partner.Rig.Restore();
            Partner.Show(false);
            _dialogue.Reset();
            _pair = false;
        }

        private void ArrangePair(float dt)
        {
            PlaceParticipant(Avatar, Stage - Vector3.right * .342f, Quaternion.Euler(0, 117, 0));
            PlaceParticipant(Partner, Stage + Vector3.right * .342f, Quaternion.Euler(0, -117, 0));
            if (Comparing) return;
            var target = Partner.Root.InverseTransformDirection(Avatar.Rig.CurrentEyes - Partner.Rig.CurrentEyes);
            var idle = FaceMotion.Sample(_previewTime + 1.7);
            var gaze = _listenerPreview.Look(idle, target.x, target.y, target.z, dt);
            var emotion = _listenerPreview.Express(Speaking || Smiling ? Emotion.Joy : Emotion.Neutral, .45f, dt);
            Partner.Rig.Apply(gaze, 0, emotion, default);
        }

        private void FramePair(float offset)
        {
            var a = Avatar.Rig.CurrentEyes;
            var b = Partner.Rig.CurrentEyes;
            var center = (a + b) * .5f;
            float size = Mathf.Max(.34f + Mathf.Abs(a.y - b.y)*.5f,
                .593f / (portraitCamera.aspect * (1 - offset)));
            Vector3 target = center - Vector3.up * .092f + Vector3.right * (offset * portraitCamera.aspect * size);
            portraitCamera.transform.SetPositionAndRotation(target - Vector3.forward * 10, Quaternion.identity);
            portraitCamera.orthographicSize = size;
            _light.transform.position = center + new Vector3(.3f,.4f,-1.23f);
            _fill.transform.position = center + new Vector3(-.72f,.1f,-.5f);
            _rim.transform.position = center + new Vector3(.7f,.5f,.5f);
        }

        // Короткое упражнение на три гласных. Гармоники усиливаются в областях двух формант.
        private static AudioClip Vowels()
        {
            const int rate = 22050;
            var pcm = new float[(int)(rate * 1.82f)];
            double phase = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = (float)i / rate;
                int syllable = Mathf.Clamp((int)((t-.13f)/.5f),0,2);
                float elapsed = t - .13f - .5f * syllable;
                float envelope = Mathf.Clamp01(elapsed/.09f) * Mathf.Clamp01((.46f - elapsed)/.145f);
                float f = 168 + 21*Mathf.Sin(3.1f*t) + 6*Mathf.Sin(11*t);
                phase += 2 * System.Math.PI * f / rate;
                float first = syllable == 0 ? 730 : syllable == 1 ? 315 : 405;
                float second = syllable == 0 ? 1210 : syllable == 1 ? 2190 : 810;
                float tone = 0;
                for (int j = 1; j <= 17; j++)
                {
                    float d1 = (j * f - first) / 135;
                    float d2 = (j * f - second) / 215;
                    float amp = .3f / j + .33f * Mathf.Exp(-d1*d1) + .13f * Mathf.Exp(-d2*d2);
                    if (elapsed < .095f) amp = j == 1 ? .45f : .03f / j;
                    tone += amp * (float)System.Math.Sin(phase * j);
                }
                pcm[i] = envelope * tone * .21f;
            }
            var clip = AudioClip.Create("Studio vowels", pcm.Length, 1, rate, false);
            clip.SetData(pcm,0);
            return clip;
        }
    }

    internal sealed partial class FacePanel
    {
        private void Movement(CharacterEditor v, float x, float y)
        {
            if (Button(new Rect(x,y+98,108,38),"Покой", !v.WalkPreview && !v.PairActive ? Gold : Stone,Ink))
            {
                v.PreviewPair(false);
                v.WalkPreview = false;
                v.Live = true;
                v.Zoom = 1;
            }
            if (Button(new Rect(x+115,y+98,108,38),"Походка", v.WalkPreview ? Gold : Stone,Ink))
            {
                v.PreviewPair(false);
                v.WalkPreview = true;
                v.WalkPaused = false;
                v.Pose = StudioPose.Walk;
                v.Zoom = 1;
            }
            if (v.options.Length > 1 && Button(new Rect(x+230,y+98,108,38),"Вдвоём",v.PairActive ? Gold : Stone,Ink))
                v.PreviewPair(!v.PairActive);
            float row = y + 151;
            foreach (var t in v.Face.All)
            {
                if (t.Group != StudioSettings.Movement) continue;
                Slider(v.Face,t,x,row,v.Comparing);
                row += 60;
            }
            string text = v.Speaking ? "Остановить    R" :
                v.previewSpeech == null ? "Голосовая проба    R" : "Произнести    R";
            if (Button(new Rect(x,y+460,338,42),text,Pine,Paper)) v.ToggleSpeech();
            Text(new Rect(x,y+507,338,28), v.previewSpeech == null ?
                "Синтез гласных    ·    А   И   У" : "Запись и движение губ", _hint,Muted);
        }
    }
}
