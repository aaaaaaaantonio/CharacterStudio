#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        public bool MovementOpen { get => Page == StudioPage.Movement; set => SetPage(StudioPage.Movement, value); }
        private bool _restTools;
        public bool RestTools
        {
            get => MovementOpen && _restTools;
            set
            {
                NeutralPreview = false;
                _restTools = value && MovementOpen;
                if (!_restTools) return;
                EndPair();
                WalkPreview = false;
                Pose = StudioPose.Standing;
                Group = 5;
                Zoom = 1.24f;
                Face.EndEdit();
            }
        }
        public bool NeutralPreview { get; set; }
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
            RestTools = false;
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
        // Направление задаёт соотношение трёх черт. Силу вычисляем из самого черновика.
        private static readonly Vector3[] RestPresets =
        {
            new(.16f,-.21f,1), new(-.14f,-1,.16f), new(-1,-.38f,-.23f)
        };
        private static readonly string[] RestNames = { "Улыбка", "Спокойное", "Внимание" };
        private Vector3 _restDirection;

        private void RestControls(CharacterEditor viewer, float x, float y)
        {
            var face = viewer.Face;
            if (Button(new Rect(x,y+98,110,36),"К движению",Stone,Ink))
            {
                viewer.RestTools = false;
                return;
            }
            if (Button(new Rect(x+116,y+98,222,36),viewer.NeutralPreview ? "Вернуть выражение" : "Показать без мимики",
                viewer.NeutralPreview ? Gold : Stone,Ink)) viewer.NeutralPreview = !viewer.NeutralPreview;
            var offsets = new Vector3(face.Read("restBrow"), face.Read("restEyes"), face.Read("restCorners"))*2 - Vector3.one;
            float amount = Mathf.Max(Mathf.Abs(offsets.x), Mathf.Max(Mathf.Abs(offsets.y), Mathf.Abs(offsets.z)));
            Vector3 direction = amount > .0001f ? offsets/amount : RestPresets[0];
            for (int i=0; i<RestNames.Length; i++)
            {
                bool on = amount > 0 && (direction - RestPresets[i]).sqrMagnitude < .00001f;
                if (!Button(new Rect(x+i*115,y+143,108,36),RestNames[i],on ? Pine : Stone,on ? Paper : Ink)) continue;
                var values = (Vector3.one + RestPresets[i]*.62f)*.5f;
                viewer.NeutralPreview = false;
                StudioSettings.SetRest(face,values.x,values.y,values.z);
            }
            Text(new Rect(x,y+190,270,24),"Сила выражения",_label,Ink);
            Text(new Rect(x+274,y+190,64,24),Mathf.RoundToInt(amount*100)+"%",_button,Pine);
            var track = new Rect(x,y+215,338,28);
            var type = Event.current.type;
            if (Drag(track,out var point))
            {
                if (type == EventType.MouseDown)
                {
                    _restDirection = direction;
                    viewer.NeutralPreview = false;
                    face.BeginEdit();
                }
                amount = Mathf.InverseLerp(x+9,x+329,point.x);
                var value = (Vector3.one + _restDirection*amount)*.5f;
                face.Control("restBrow").Value = value.x;
                face.Control("restEyes").Value = value.y;
                face.Control("restCorners").Value = value.z;
                if (type == EventType.MouseUp) face.EndEdit();
            }
            Fill(new Rect(x+9,y+227,320,4),Line,2);
            Fill(new Rect(x+9,y+227,320*amount,4),Pine,2);
            Fill(new Rect(x+320*amount,y+220,18,18),Pine,9);
            Fill(new Rect(x+5+320*amount,y+225,8,8),Paper,4);
            float row = y+252;
            foreach (var t in face.All)
            {
                if (t.Group != StudioSettings.Rest) continue;
                Slider(face,t,x,row,viewer.Comparing);
                row += 64;
            }
            if (Button(new Rect(x,y+460,338,42),viewer.Speaking ? "Остановить    R" : "Голосовая проба    R",Pine,Paper))
                viewer.ToggleSpeech();
            Text(new Rect(x,y+507,338,28), viewer.NeutralPreview ?
                "Показана форма без выражения" : "Пауза в речи возвращает лицо к покою",_hint,Muted);
        }

        private void Movement(CharacterEditor v, float x, float y)
        {
            if (v.RestTools) { RestControls(v,x,y); return; }
            if (Button(new Rect(x,y+98,108,38),"Покой", !v.WalkPreview && !v.PairActive ? Gold : Stone,Ink))
            {
                v.PreviewPair(false);
                v.WalkPreview = false;
                v.Live = true;
                v.RestTools = true;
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
            if (Button(new Rect(x,y+510,338,32),"Выражение в покое",Stone,Ink)) v.RestTools = true;
        }
    }
}
