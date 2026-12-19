#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using UMA;
using UMA.CharacterSystem;
using UnityEngine;

namespace CharacterStudio
{
    [DefaultExecutionOrder(900)]
    public class CharacterEditor : MonoBehaviour
    {
        public GameObject prefab = null!;
        public UMAPreset[] options = null!;
        public Camera portraitCamera = null!;
        private StudioAvatar[] _people = null!;
        private FaceProfile[] _faces = null!;
        private Light _light = null!;
        private FacePanel? _panel;
        private int _accepted;
        private bool _ready, _applyPending;
        private double _previewTime, _idleTime;
        private Vector3 _position;
        private Quaternion _rotation;
        private bool _orthographic;
        private float _size;
        public int Index { get; private set; }
        public StudioAvatar Avatar => _people[Index];
        public FaceProfile Face => _faces[Index];
        public bool Editing { get; private set; }
        public bool Comparing { get; set; }
        public bool Live { get; set; } = true;
        public bool Smiling { get; set; }
        public float Expression { get; private set; }
        public float Yaw { get; set; }
        public int Group { get; set; }

        protected virtual Vector3 Stage => transform.position;
        protected virtual bool ShowLauncher => true;
        protected virtual bool IdlePaused => false;
        protected virtual float FrameSeconds => Mathf.Min(.1f, Time.unscaledDeltaTime);
        protected virtual FaceMotion Motion(double time) => FaceMotion.Sample(time);
        protected virtual void PrepareModel(StudioAvatar avatar, DynamicCharacterAvatar model) =>
            avatar.ShapeApplied += avatar.RelaxArms;
        protected virtual void Ready() => Open();
        protected virtual void EditingChanged(bool editing) { }
        protected virtual void PlaceAvatar() => Avatar.Root.SetPositionAndRotation(Stage, Quaternion.Euler(0, 145, 0));

        protected virtual IEnumerator Start()
        {
            if (portraitCamera == null) portraitCamera = Camera.main;
            if (portraitCamera == null || prefab == null || options == null || options.Length < 1 || options.Length > 4)
                throw new InvalidOperationException("Assign a camera, a UMA avatar prefab and 1–4 Human 3.0 presets.");
            _people = new StudioAvatar[options.Length];
            _faces = new FaceProfile[options.Length];
            _light = new GameObject("Portrait bounce").AddComponent<Light>();
            _light.transform.SetParent(transform, true);
            _light.type = LightType.Point;
            _light.color = new Color(1f, .946f, .883f);
            _light.range = 2.9f;
            _light.intensity = 1.65f;
            _light.enabled = false;
            var models = new Dictionary<string, StudioAvatar>();
            for (int i = 0; i < options.Length; i++)
            {
                var initial = options[i];
                if (initial == null) throw new InvalidOperationException("Missing preset " + i);
                string race = initial.Definition.RaceName;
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
            _ready = true;
            Select(0);
            Ready();
        }

        public void Open()
        {
            if (!_ready || Editing) return;
            _position = portraitCamera.transform.position;
            _rotation = portraitCamera.transform.rotation;
            _orthographic = portraitCamera.orthographic;
            _size = portraitCamera.orthographicSize;
            portraitCamera.orthographic = true;
            Editing = true;
            Group = 0;
            Yaw = 0;
            _previewTime = 0;
            _light.enabled = true;
            EditingChanged(true);
        }

        // Возвращает true, когда клавиша прерывает текущий жест мыши.
        public bool HandleKey(EventType type, KeyCode key)
        {
            // При удержании Esc повторы KeyDown должны остаться в редакторе, иначе отменится и команда комнаты.
            if (type == EventType.KeyUp && key == KeyCode.Escape)
            {
                Close(false);
                return true;
            }
            if (type != EventType.KeyDown) return false;
            switch (key)
            {
                case KeyCode.Q: Yaw = Mathf.Max(-105, Yaw - 12); break;
                case KeyCode.E: Yaw = Mathf.Min(105, Yaw + 12); break;
                case KeyCode.Space: Smiling = !Smiling; break;
                case KeyCode.M: Live = !Live; break;
                case KeyCode.Alpha1: case KeyCode.Alpha2: case KeyCode.Alpha3: case KeyCode.Alpha4:
                    Select((int)key - (int)KeyCode.Alpha1);
                    return true;
            }
            return false;
        }

        public void Select(int index)
        {
            if (!_ready || (uint)index >= _people.Length) return;
            if (Avatar != _people[index]) Avatar.Show(false);
            Index = index;
            _applyPending = true;
            Comparing = false;
            Avatar.Show(true);
        }

        public void Close(bool apply)
        {
            if (!Editing) return;
            if (apply)
            {
                _accepted = Index;
                Face.Commit();
            }
            foreach (var face in _faces) face.Cancel();
            Select(_accepted);
            Smiling = false;
            Expression = 0;
            Editing = false;
            _light.enabled = false;
            portraitCamera.transform.SetPositionAndRotation(_position, _rotation);
            portraitCamera.orthographicSize = _size;
            portraitCamera.orthographic = _orthographic;
            EditingChanged(false);
        }

        protected virtual void LateUpdate()
        {
            if (!_ready) return;
            float dt = FrameSeconds;
            if (Editing && Live && !Comparing) _previewTime += dt;
            if (!Editing && !IdlePaused) _idleTime += dt;
            Expression = Mathf.MoveTowards(Expression, Smiling ? 1 : 0, dt / .34f);
            if (Editing || _applyPending)
            {
                Avatar.Apply(options[Index], Face, Comparing);
                _applyPending = false;
            }
            PlaceAvatar();
            var frame = Editing ? (Live ? Motion(_previewTime) : default) : Motion(_idleTime);
            Avatar.Rig.Apply(frame, Expression);
            if (Editing)
            {
                var pose = Avatar.Root.rotation;
                _light.transform.position = Avatar.Head.position + pose * new Vector3(.46f, .42f, 1.1f);
                var camera = portraitCamera;
                var rotation = Quaternion.Euler(1.5f, Yaw - 35, 0);
                float behindPanel = FacePanel.Width * FacePanel.Scale / Mathf.Max(1, Screen.width);
                float size = .215f * Mathf.Max(1, .9f / (camera.aspect * (1 - behindPanel)));
                var target = Avatar.Head.position + Vector3.up * .037f + pose * Vector3.forward * .036f;
                target += rotation * Vector3.right * (behindPanel * camera.aspect * size);
                camera.transform.SetPositionAndRotation(target - rotation * Vector3.forward * 14, rotation);
                camera.orthographicSize = size;
            }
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
