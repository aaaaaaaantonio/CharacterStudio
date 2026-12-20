#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace Forma
{
    [DefaultExecutionOrder(900)]
    public partial class CharacterEditor : MonoBehaviour
    {
        public GameObject prefab = null!;
        public UMAPreset[] options = null!;
        public Camera portraitCamera = null!;
        [Header("Dialogue")]
        public Transform? interlocutor;
        public AudioClip? previewSpeech;
        public SpeechCue[] speechCues = Array.Empty<SpeechCue>();
        public AudioSource? speaker;
        [Header("Conversation")]
        public ConversationPreset? conversationPreset;
        public string firstName = "Участник 1", secondName = "Участник 2";
        public SpokenLine[] lines = Array.Empty<SpokenLine>();
        public ConversationPlayer? Conversation { get; private set; }
        public bool CanConverse => _ready && options.Length > 1 && Forma.Conversation.CanPlay(lines);
        private bool _fromRoom;
        private int FirstIndex => Index == options.Length - 1 ? 0 : Index;
        private int SecondIndex => options.Length - 1;
        public StudioAvatar FirstActor => _people[FirstIndex];
        public StudioAvatar SecondActor => _people[SecondIndex];
        protected StudioAvatar Partner => Avatar == FirstActor ? SecondActor : FirstActor;
        protected virtual Vector3 ConversationStage => Stage;
        protected virtual float? ConversationSampleTime => null;
        protected virtual void PlaceParticipant(StudioAvatar actor, Vector3 position, Quaternion rotation) =>
            actor.Root.SetPositionAndRotation(position, rotation);

        private readonly Dialogue _dialogue = new();
        private readonly SpeechSampler _sampler = new();
        private AudioSource _preview = null!;
        private LipSync? _track;
        private AudioClip? _timedClip;
        private bool _speechPaused, _comparing;
        public bool DialoguePanel { get => Page == StudioPage.Dialogue; set => SetPage(StudioPage.Dialogue, value); }
        public Emotion Mood { get; set; }
        public float Intensity { get; set; } = .85f;
        public bool FocusPreview { get; set; }
        public Vector2 FocusPoint { get; set; }
        public FaceMotion CurrentMotion { get; private set; }
        public MouthPose CurrentMouth { get; private set; }
        public ExpressionPose CurrentEmotion { get; private set; }
        public bool Speaking => Conversation == null && _preview != null && (_preview.isPlaying || _speechPaused);
        public float SpeechPosition => Speaking ? _preview.timeSamples / (float)_preview.clip.frequency : 0;
        private StudioAvatar[] _people = null!;
        private FaceProfile[] _faces = null!;
        private Light _light = null!, _rim = null!, _fill = null!;
        private FacePanel? _panel;
        private int _accepted;
        private bool _ready, _applyPending;
        private double _previewTime, _idleTime;
        private Vector3 _position;
        private Quaternion _rotation;
        private bool _orthographic;
        private float _size, _conversationFov;
        public int Index { get; private set; }
        public StudioAvatar Avatar => _people[Index];
        public FaceProfile Face => _faces[Index];
        public bool Editing { get; private set; }
        public bool Comparing
        {
            get => _comparing;
            set
            {
                if (_comparing == value) return;
                _comparing = value;
                if (!value)
                {
                    Variant = null;
                    if (CheckOpen && (_review.Source>=0 || _review.Pending)) WaitForReview(-1,null);
                }
                if (value && Speaking)
                {
                    _preview.Pause();
                    _speechPaused = true;
                }
                else if (!value && _speechPaused)
                {
                    _preview.UnPause();
                    _speechPaused = false;
                }
            }
        }
        public bool Live { get; set; } = true;
        public bool Smiling { get; set; }
        public float Expression { get; private set; }
        public float Yaw { get; set; }
        public int Group { get; set; }
        private bool _sculpting;
        public bool Sculpting
        {
            get => _sculpting;
            set
            {
                _sculpting = value;
                if (!value) HairHidden = false;
            }
        }
        internal bool HairHidden { get; set; }
        internal int? LockedGroup { get; set; }
        private float _zoom = 1;
        public float Zoom
        {
            get => _zoom;
            set { if (float.IsFinite(value)) _zoom = Mathf.Clamp(value, 1, PortraitFraming.MaxZoom); }
        }

        public int FeatureAt(Vector2 screen) => Editing && Conversation == null && !Comparing && !FullFigure && !HairView && !OptionsOpen
            ? PortraitFraming.Hit(Avatar, portraitCamera, screen) : -1;

        public bool PickFeature(Vector2 screen, bool focus)
        {
            int group = FeatureAt(screen);
            if (group < 0) return false;
            Face.EndEdit();
            Group = group;
            SetPage(StudioPage.Face, true);
            if (focus) Zoom = Mathf.Max(Zoom, PortraitFraming.DetailZoom);
            return true;
        }

        private Light PortraitLight(string label, Color color, float intensity)
        {
            var source = new GameObject(label).AddComponent<Light>();
            source.transform.SetParent(transform, true);
            source.type = LightType.Point;
            source.color = color;
            source.range = 2.9f;
            source.intensity = intensity;
            source.enabled = false;
            return source;
        }

        protected virtual Vector3 Stage => transform.position;
        protected virtual bool ShowLauncher => true;
        protected virtual bool IdlePaused => false;
        protected virtual float FrameSeconds => Mathf.Min(.1f, Time.unscaledDeltaTime);
        protected virtual FaceMotion Motion(double time) => FaceMotion.Sample(time);
        protected virtual void PrepareModel(StudioAvatar avatar, DynamicCharacterAvatar model) =>
            avatar.ShapeApplied += avatar.RelaxArms;
        protected virtual void Ready() => Open();
        protected virtual void EditingChanged(bool editing) { }
        protected virtual void Closed(bool applied) { }
        protected virtual void PlaceAvatar() => Avatar.Root.SetPositionAndRotation(Stage, Quaternion.Euler(0, 145, 0));

        protected virtual IEnumerator Start()
        {
            if (portraitCamera == null) portraitCamera = Camera.main;
            if (portraitCamera == null || prefab == null || options == null || options.Length < 1 || options.Length > 4)
                throw new InvalidOperationException("Assign a camera, a UMA avatar prefab and 1–4 Human 3.0 presets.");
            _preview = gameObject.AddComponent<AudioSource>();
            _preview.playOnAwake = false;
            _preview.spatialBlend = 0;
            SetSpeech(previewSpeech, speechCues);
            if (conversationPreset != null) SetConversation(conversationPreset);
            _people = new StudioAvatar[options.Length];
            _faces = new FaceProfile[options.Length];
            _light = PortraitLight("Portrait bounce", new Color(1f, .946f, .883f), 1.65f);
            _fill = PortraitLight("Portrait fill", new Color(.84f, .92f, 1f), .33f);
            _rim = PortraitLight("Portrait rim", new Color(1f, .88f, .72f), .69f);
            // Последний образ играет вторую роль даже при совпадающем типе тела.
            var models = new Dictionary<(string race, bool partner), StudioAvatar>();
            for (int i = 0; i < options.Length; i++)
            {
                var initial = options[i];
                if (initial == null) throw new InvalidOperationException("Missing preset " + i);
                var race = (initial.Definition.RaceName, i == SecondIndex);
                if (!models.TryGetValue(race, out var avatar))
                {
                    var go = Instantiate(prefab, Stage, Quaternion.identity, transform);
                    var dca = go.GetComponent<DynamicCharacterAvatar>();
                    dca.inheritGeneratorQuality = false;
                    dca.markNotReadable = false;
                    dca.InitializeAvatar();
                    dca.InitializeFromPreset(initial);
                    yield return null;
                    int count = 0;
                    while (go.GetComponentInChildren<SkinnedMeshRenderer>()?.sharedMesh == null)
                    {
                        if (count++ > 1800) throw new InvalidOperationException("No generated avatar");
                        yield return null;
                    }
                    yield return null;
                    yield return null;
                    var animator = go.GetComponent<Animator>();
                    if (animator != null) animator.enabled = false;
                    foreach (var chain in go.GetComponentsInChildren<UMAChainJiggle>(true)) chain.enabled = false;
                    avatar = new StudioAvatar(dca, initial);
                    PrepareModel(avatar, dca);
                    avatar.Show(false);
                    models.Add(race, avatar);
                }
                _people[i] = avatar;
                _faces[i] = avatar.Profile(initial);
            }
            _bases = (StudioAvatar[])_people.Clone();
            InitializeLooks();
            CreatePortraits();
            _ready = true;
            Select(0);
            Ready();
        }

        public void SetSpeech(AudioClip? clip, SpeechCue[]? cues = null)
        {
            var timeline = cues != null && cues.Length > 0 ? new LipSync(cues) : null;
            if (Conversation == null) StopSpeech();
            if (clip != null && clip.loadType == AudioClipLoadType.DecompressOnLoad &&
                clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            previewSpeech = clip;
            speechCues = cues ?? Array.Empty<SpeechCue>();
            _timedClip = clip;
            _track = timeline;
        }

        private void StopSpeech()
        {
            if (_preview != null) _preview.Stop();
            _speechPaused = false;
        }

        public void ToggleSpeech()
        {
            if (!Editing || Comparing || CheckOpen || Conversation != null) return;
            if (Speaking) StopSpeech();
            else
            {
                NeutralPreview = false;
                _preview.clip = previewSpeech != null ? previewSpeech : _sample ??= Vowels();
                _preview.pitch = Avatar.Pitch;
                _preview.Play();
            }
        }

        public MouthPose SampleSpeech(float seconds)
        {
            if (previewSpeech == null || !float.IsFinite(seconds) || seconds < 0 || seconds >= previewSpeech.length)
                return default;
            if (_track != null && _timedClip == previewSpeech) return _track.At(seconds);
            return _sampler.Sample(previewSpeech, (int)(seconds * previewSpeech.frequency));
        }

        protected virtual MouthPose ReadSpeech()
        {
            var source = Speaking ? _preview : speaker;
            if (source == null || !source.isPlaying) return default;
            if (_sample != null && source.clip == _sample)
                return _soundShapes.At(source.timeSamples / (float)source.clip.frequency);
            if (_track != null && _timedClip != null && source.clip == _timedClip)
                return _track.At(source.timeSamples / (float)_timedClip.frequency);
            return _sampler.Sample(source);
        }

        public void Open()
        {
            if (!_ready || Editing) return;
            if (options.Length > 1) Partner.Show(false);
            _position = portraitCamera.transform.position;
            _rotation = portraitCamera.transform.rotation;
            _orthographic = portraitCamera.orthographic;
            _size = portraitCamera.orthographicSize;
            portraitCamera.orthographic = true;
            Editing = true;
            Group = 0;
            Zoom = 1;
            Yaw = 0;
            _previewTime = 0;
            _dialogue.Reset();
            _light.enabled = true;
            EditingChanged(true);
        }

        protected void ShowPartner()
        {
            int index = Index == SecondIndex ? FirstIndex : SecondIndex;
            var draft = Model(index, Outfit.Key(_faces[index], false));
            if (draft != null && draft != Partner)
            {
                Partner.Show(false);
                _people[index] = draft;
            }
            Partner.Body.Restore();
            Partner.Show(true);
            Partner.Apply(options[index], _faces[index], false);
        }

        public void SetConversation(ConversationPreset? preset)
        {
            EndConversation();
            conversationPreset = preset;
            firstName = preset != null ? preset.firstName : "Участник 1";
            secondName = preset != null ? preset.secondName : "Участник 2";
            lines = preset != null ? preset.CopyLines() : Array.Empty<SpokenLine>();
        }

        public void StartConversation()
        {
            if (!CanConverse || Conversation != null || Comparing || Fitting) return;
            if (CheckOpen) LeaveReview();
            EndPair();
            _preview.pitch = 1;
            Face.EndEdit();
            _fill.enabled = _rim.enabled = false;
            StudioLighting(PortraitLightMode.Neutral);
            var player = new ConversationPlayer(lines, _preview);
            HairHidden = false;
            GazeFixed = false;
            RestTools = false;
            _fromRoom = !Editing;
            Open();
            StopSpeech();
            ShowPartner();
            _conversationFov = portraitCamera.fieldOfView;
            portraitCamera.orthographic = false;
            portraitCamera.fieldOfView = 44;
            Conversation = player;
        }

        public void EndConversation()
        {
            if (Conversation == null) return;
            StopConversation();
            if (_fromRoom) Close(false);
        }

        private void StopConversation()
        {
            StopSpeech();
            Partner.Rig.Restore();
            Partner.Show(false);
            if (portraitCamera != null)
            {
                portraitCamera.fieldOfView = _conversationFov;
                portraitCamera.orthographic = true;
            }
            Conversation = null;
        }

        private void FrameConversation(ConversationPlayer player, float dt)
        {
            var stage = ConversationStage;
            PlaceParticipant(FirstActor, stage - Vector3.right * .355f, Quaternion.Euler(0, 115, 0));
            PlaceParticipant(SecondActor, stage + Vector3.right * .355f, Quaternion.Euler(0, -115, 0));
            player.Animate(FirstActor, SecondActor, dt, ConversationSampleTime);
            float step = player.Paused || player.Frame.Finished ? 0 : dt;
            FirstActor.Palette.AnimateHair(FirstActor.Head, step, HairPhysics, Airflow(FirstActor.Root));
            SecondActor.Palette.AnimateHair(SecondActor.Head, step, HairPhysics, Airflow(FirstActor.Root));
            var center = (FirstActor.Rig.EyeCenter + SecondActor.Rig.EyeCenter) * .5f;
            _light.transform.position = center + new Vector3(0, .3f, -1.02f);
            float distance = Mathf.Max(.885f, 1.43f / portraitCamera.aspect);
            var rotation = Quaternion.Euler(4, 0, 0);
            var target = center - Vector3.up * .062f;
            portraitCamera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * distance, rotation);
        }

        // Возвращает true, когда клавиша прерывает текущий жест мыши.
        public bool HandleKey(EventType type, KeyCode key, bool control = false, bool shift = false)
        {
            if (Conversation != null)
            {
                if (type == EventType.KeyUp)
                {
                    if (key == KeyCode.Escape) EndConversation();
                    else if (key == KeyCode.Space) Conversation.TogglePause();
                    else if (key == KeyCode.R) Conversation.Replay();
                }
                return true;
            }
            if (CheckOpen && type==EventType.KeyDown && !control)
            {
                if (key==KeyCode.Space) { PlayReview(); return true; }
                if (key==KeyCode.LeftArrow || key==KeyCode.RightArrow)
                {
                    StepReview(key==KeyCode.LeftArrow ? -1 : 1);
                    return true;
                }
                if (key==KeyCode.P) { LeaveReview(); return true; }
            }
            if (HidePanel)
            {
                if (type == EventType.KeyUp && (key == KeyCode.H || key == KeyCode.Escape)) HidePanel = false;
                return true;
            }
            // При удержании Esc повторы KeyDown должны остаться в редакторе, иначе отменится и команда комнаты.
            if (type == EventType.KeyUp && key == KeyCode.Escape)
            {
                if (CheckOpen) LeaveReview();
                else Close(false);
                return true;
            }
            if (type == EventType.KeyUp && key == KeyCode.H) { HidePanel = true; Face.EndEdit(); return true; }
            if (type != EventType.KeyDown) return false;
            if (CheckOpen)
            {
                if (key==KeyCode.L) { OpenReviewLibrary(); return true; }
                if (control || key==KeyCode.M || key==KeyCode.R || key==KeyCode.T) return true;
                if (key==KeyCode.F || key==KeyCode.D || key==KeyCode.L || key==KeyCode.V ||
                    key==KeyCode.N || key==KeyCode.K || key==KeyCode.B || key==KeyCode.G || key==KeyCode.J)
                    LeaveReview();
            }
            if (Comparing && (key == KeyCode.D || key == KeyCode.F || key == KeyCode.L || key == KeyCode.V))
                return false;
            if (key == KeyCode.F || key == KeyCode.D || key == KeyCode.L || key == KeyCode.V) CheckOpen = false;
            if (control)
            {
                if (Comparing || (key != KeyCode.Z && key != KeyCode.Y)) return false;
                if (key == KeyCode.Y || shift) Face.Redo();
                else Face.Undo();
                return true;
            }
            switch (key)
            {
                case KeyCode.T when CanConverse && !Comparing: StartConversation(); return true;
                case KeyCode.Q: Yaw = Orbit(Yaw - 12); break;
                case KeyCode.E: Yaw = Orbit(Yaw + 12); break;
                case KeyCode.Space: Smiling = !Smiling; break;
                case KeyCode.M: Live = !Live; break;
                case KeyCode.P: OpenCheck(); Face.EndEdit(); return true;
                case KeyCode.H: break;
                case KeyCode.V: if (!Comparing) { LibraryOpen = false; OptionsOpen = !OptionsOpen; } Face.EndEdit(); return true;
                case KeyCode.L: OptionsOpen = false; if (!Comparing) LibraryOpen = !LibraryOpen; Face.EndEdit(); return true;
                case KeyCode.N: if (!Comparing) FamilyOpen = !FamilyOpen; Face.EndEdit(); return true;
                case KeyCode.K: if (!Comparing) MovementOpen = !MovementOpen; Face.EndEdit(); return true;
                case KeyCode.B: if (!Comparing) BodyOpen = !BodyOpen; Face.EndEdit(); return true;
                case KeyCode.G: if (!Comparing) ClothesOpen = !ClothesOpen; Face.EndEdit(); return true;
                case KeyCode.J: if (!Comparing) DetailsOpen = !DetailsOpen; Face.EndEdit(); return true;
                case KeyCode.F: SetPage(StudioPage.Face, true); Sculpting = !Sculpting; DialoguePanel = false; Face.EndEdit(); return true;
                case KeyCode.Alpha0: Zoom = 1; break;
                case KeyCode.D: OptionsOpen = LibraryOpen = false; Face.EndEdit(); DialoguePanel = !DialoguePanel; return true;
                case KeyCode.R when !CheckOpen: ToggleSpeech(); break;
                case KeyCode.Alpha1: case KeyCode.Alpha2: case KeyCode.Alpha3: case KeyCode.Alpha4:
                    Select((int)key - (int)KeyCode.Alpha1);
                    return true;
            }
            return false;
        }

        public void Select(int index)
        {
            if (!_ready || Conversation != null || (uint)index >= _people.Length) return;
            EndPair();
            _panel?.StopInput(this);
            Face.EndEdit();
            // Несколько портретов могут пользоваться одной сеткой и пружинами.
            if (Index != index)
            {
                HairHidden = false;
                GazeFixed = false;
                NeutralPreview = false;
                _turnTime = -1;
                _resetHair = true;
            }
            if (Avatar != _people[index]) Avatar.Show(false);
            if (Comparing && index != Index)
                _people[Index] = Model(Index, Outfit.Key(Face, false)) ?? _bases[Index];
            Index = index;
            _applyPending = true;
            Comparing = false;
            if (CheckOpen) { WaitForReview(-1,null); ReviewNotice=""; }
            Avatar.Show(true);
        }

        public void Close(bool apply)
        {
            if (!Editing) return;
            if (apply && !ValidDraft())
            {
                WardrobeNotice = "Проверьте облик и совместимость вещей во всех комплектах";
                return;
            }
            if (Conversation != null) StopConversation();
            if (CheckOpen && !apply) LeaveReview();
            _panel?.StopInput(this);
            if (apply && (Comparing || Fitting)) return;
            if (CheckOpen) LeaveReview();
            if (apply)
            {
                _accepted = Index;
                Face.Commit();
            }
            StopSpeech();
            EndPair();
            Page = StudioPage.Face;
            RestTools = false;
            Sculpting = false;
            WalkPreview = false;
            Pose = StudioPose.Standing;
            WalkPaused = false;
            if (_seat != null) _seat.SetActive(false);
            HidePanel = PreviewPlaying = false;
            Mood = Emotion.Neutral;
            FocusPreview = false;
            GazeFixed = false;
            DialoguePanel = false;
            _dialogue.Reset();
            foreach (var face in _faces) face.Cancel();
            RestoreClothes();
            Select(_accepted);
            Smiling = false;
            Expression = 0;
            Editing = false;
            _light.enabled = _fill.enabled = _rim.enabled = false;
            if (portraitCamera != null)
            {
                portraitCamera.transform.SetPositionAndRotation(_position, _rotation);
                portraitCamera.orthographicSize = _size;
                portraitCamera.orthographic = _orthographic;
            }
            EditingChanged(false);
            Closed(apply);
        }

        protected virtual void LateUpdate()
        {
            if (!_ready) return;
            float dt = FrameSeconds;
            if (Conversation != null)
            {
                Avatar.Body.Restore();
                if (_seat != null) _seat.SetActive(false);
                Avatar.Apply(options[Index], Face, false);
                FrameConversation(Conversation, dt);
                return;
            }
            if (Editing) UpdateClothes();
            UpdateCards();
            if (Editing && CheckOpen && !AdvanceReview(dt)) return;
            Avatar.Body.Restore();
            if (Editing && Live && !Comparing && !CheckOpen) _previewTime += dt * Avatar.IdleRate;
            if (!Editing && !IdlePaused) _idleTime += dt * Avatar.IdleRate;
            if (!Comparing && !CheckOpen) Expression = Mathf.MoveTowards(Expression, Smiling ? 1 : 0, dt / .34f);
            if (Editing || _applyPending)
            {
                Avatar.Apply(options[Index], Variant ?? Face, Comparing && Variant == null,
                    Editing && (OptionsOpen && Section == PresetSection.Ears || Sculpting && HairHidden && Group != PortraitFraming.Colors));
                _applyPending = false;
            }
            PlaceAvatar();
            if (CheckOpen && !ReviewFigure)
                Avatar.Root.position += Stage + Vector3.up*1.6f - Avatar.Head.position;
            BodyPreview(dt);
            if (PairActive) ArrangePair(dt);
            if (Speaking) _preview.pitch = Avatar.Pitch;
            if (!Comparing && !CheckOpen)
            {
                var idle = Editing ? (Live ? Motion(_previewTime) : default) : Motion(_idleTime);
                Vector3 target = Vector3.zero;
                if (PairActive)
                    target = Avatar.Root.InverseTransformDirection(Partner.Rig.CurrentEyes - Avatar.Rig.CurrentEyes);
                else if (Editing && FocusPreview)
                    target = new Vector3(-FocusPoint.x * .54f, FocusPoint.y * .32f, 1);
                else if (interlocutor != null && interlocutor.gameObject.activeInHierarchy)
                    target = Avatar.Root.InverseTransformDirection(interlocutor.position - Avatar.Rig.EyeCenter);
                float elapsed = !Editing && IdlePaused ? 0 : dt * Avatar.Tempo;
                CurrentMotion = _dialogue.Look(idle, target.x, target.y, target.z, elapsed);
                CurrentMotion = GazeFixed ? CurrentMotion.FixGaze() : TurnForHair(CurrentMotion, dt);
                CurrentEmotion = _dialogue.Express(Mood, Intensity * Avatar.Expressiveness, elapsed);
                CurrentMouth = ReadSpeech();
            }
            if (Comparing) _turnTime = -1;
            if (Editing && CheckOpen) CheckPose();
            else if (Editing && RestTools && NeutralPreview)
                Avatar.Rig.WithoutRest(default, 0, default, default);
            else if (Editing && (Sculpting || DetailsOpen && DetailGroup is StudioSettings.Contour or StudioSettings.Asymmetry or StudioSettings.Iris))
                Avatar.Rig.WithoutRest(CurrentMotion, Expression * Avatar.Expressiveness, CurrentEmotion, CurrentMouth);
            else Avatar.Rig.Apply(CurrentMotion, Expression * Avatar.Expressiveness, CurrentEmotion, CurrentMouth);
            bool simulate = HairPhysics && !_resetHair && !Comparing;
            bool paused = Editing ? FullFigure && WalkPaused || CheckOpen && !PreviewPlaying : IdlePaused;
            float hairStep = paused ? 0 : dt;
            if (Editing && CheckOpen) ReviewHair();
            else Avatar.Palette.AnimateHair(Avatar.Head, hairStep, simulate, Airflow(Avatar.Root));
            _resetHair = false;
            if (PairActive) Partner.Palette.AnimateHair(Partner.Head, hairStep, simulate, Airflow(Avatar.Root));
            if (Editing)
            {
                var pose = Avatar.Root.rotation;
                StudioLighting(LightMode);
                _fill.enabled = _rim.enabled = true;
                var head = ReviewFigure ? Stage + Vector3.up*(ViewPose==StudioPose.Seat || ViewPose==StudioPose.Squat ? 1.2f : 1.6f) : Avatar.Head.position;
                _light.transform.position = head + pose * (LightMode==PortraitLightMode.Side ?
                    new Vector3(-1.12f,.29f,.22f) : new Vector3(.71f, .55f, 1.07f));
                _fill.transform.position = head + pose * new Vector3(-.57f, .17f, .81f);
                _rim.transform.position = head + pose * new Vector3(-.6f, .52f, -.47f);
                var camera = portraitCamera;
                if (!HairView && Mathf.Abs(Yaw) > 105) Yaw = 0;
                var rotation = Quaternion.Euler(1.5f, Yaw - 35, 0);
                float behindPanel = HidePanel ? 0 : FacePanel.Width * FacePanel.Scale / Mathf.Max(1, Screen.width);
                if (PairActive) { FramePair(behindPanel); return; }
                float size = .215f * Mathf.Max(1, .9f / (camera.aspect * (1 - behindPanel))) / Zoom;
                var target = PortraitFraming.Center(Avatar, LockedGroup ?? Group, Zoom, rotation);
                if (OptionsOpen && Section == PresetSection.Cut) { size *= 1.17f; target -= Vector3.up*.034f; }
                if (HairView)
                {
                    size *= 1.55f;
                    target = head + Vector3.down * .088f;
                }
                if (FullFigure) FrameBody(ref target, ref size);
                target += rotation * Vector3.right * (behindPanel * camera.aspect * size);
                camera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * 14, rotation);
                camera.orthographicSize = size;
            }
        }

        protected virtual void OnApplicationFocus(bool focused)
        {
            if (!focused && Editing) _panel?.LostFocus(this);
        }

        protected virtual void OnDisable()
        {
            if (Editing && portraitCamera != null) Close(false);
        }

        protected virtual void OnGUI()
        {
            if (!_ready)
            {
                GUI.Box(new Rect(16, 16, 233, 38), "Загрузка моделей…");
                return;
            }
            if (!Editing)
            {
                if (ShowLauncher && GUI.Button(new Rect(16, 16, 165, 42), "Внешность")) Open();
                return;
            }
            _panel ??= new FacePanel();
            _panel.Draw(this);
        }
    }
}
