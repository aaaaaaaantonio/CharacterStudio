#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        private readonly struct PriorView
        {
            public readonly StudioPage Page;
            public readonly float Yaw, Zoom;
            public readonly int Group;
            public readonly PortraitLightMode Light;
            public readonly bool Hidden, Sculpt, Scalp, Voice;
            public PriorView(CharacterEditor v)
            {
                Page=v.Page;
                Group=v.Group;
                Yaw=v.Yaw;
                Zoom=v.Zoom;
                Light=v.LightMode;
                Hidden=v.HidePanel;
                Sculpt=v.Sculpting;
                Scalp=v.HairHidden;
                Voice=v.Speaking;
            }
        }

        private PriorView _prior;
        private ReviewSequence _review = new();
        private int _requestedModel, _requestedOutfit;
        private long _requestedRevision;
        private StudioAvatar? _reviewActor;
        private FaceProfile? _reviewProfile;
        private int _reviewTick = -1, _reviewSection = -1;
        private Vector3 _reviewWind;
        public string ReviewNotice { get; private set; } = "";
        public int ReviewIndex => _review.Index;
        public int ReviewSource => _review.Source;
        public bool ReviewReady => CheckOpen && !_review.Pending && !Fitting;
        public bool Repeating => _review.Looping;
        internal bool ReviewFigure => CheckOpen && _review.Current.Figure;
        internal StudioPose ReviewBody => _review.Current.Pose switch
        {
            ReviewPose.Walk => StudioPose.Walk, ReviewPose.Squat => StudioPose.Squat,
            ReviewPose.Seat => StudioPose.Seat, ReviewPose.Reach => StudioPose.Reach,
            _ => StudioPose.Standing
        };

        public bool CheckOpen
        {
            get => Page == StudioPage.Check;
            set { if (value) BeginReview(); else LeaveReview(); }
        }

        public bool PreviewPlaying
        {
            get => _review.Playing;
            set => _review.Playing = value;
        }

        public float PoseTime
        {
            get => _review.Seconds;
            set
            {
                int old=ReviewIndex;
                _review.Seek(value);
                FrameChange(old);
            }
        }

        public void OpenCheck() => CheckOpen = !CheckOpen;

        private void BeginReview()
        {
            if (CheckOpen || !Editing || Comparing || Capturing || Conversation!=null) return;
            Face.EndEdit();
            _prior=new PriorView(this);
            if (_pair) Partner.Show(false);
            if (_prior.Voice) _preview.Pause();
            // Приостановленные инструменты остаются в своём состоянии до возврата.
            Page=StudioPage.Check;
            _sculpting=false;
            HairHidden=false;
            HidePanel=false;
            _review=new ReviewSequence();
            _reviewActor=null;
            ReviewNotice="";
            JumpReview(0);
        }

        private void LeaveReview()
        {
            if (!CheckOpen) return;
            Comparing=false;
            _review.Playing=false;
            _reviewActor=null;
            _reviewProfile=null;
            Page=_prior.Page;
            LightMode=_prior.Light;
            Group=_prior.Group;
            Yaw=_prior.Yaw;
            Zoom=_prior.Zoom;
            HidePanel=_prior.Hidden;
            _sculpting=_prior.Sculpt;
            HairHidden=_prior.Scalp;
            if (_prior.Voice) _preview.UnPause();
            if (_pair) ShowPartner();
            _resetHair=true;
        }

        private void FrameChange(int old, bool force=false)
        {
            if (!CheckOpen) return;
            var frame=_review.Current;
            if (!force && (old==ReviewIndex || !frame.Figure && !ReviewSequence.At(old).Figure)) return;
            Yaw=frame.Yaw;
            Zoom=frame.Zoom;
            Group=0;
        }

        public void JumpReview(int index)
        {
            if (!CheckOpen) return;
            _review.Jump(index);
            FrameChange(index,true);
        }

        public void StepReview(int direction)
        {
            if (!CheckOpen) return;
            _review.Step(direction);
            FrameChange(ReviewIndex,true);
        }

        public void RepeatReview()
        {
            if (!CheckOpen) return;
            if (Repeating) _review.Seek(PoseTime);
            else _review.Repeat();
        }

        public void PlayReview()
        {
            if (!CheckOpen) return;
            if (!PreviewPlaying && PoseTime>=ReviewSequence.Duration) JumpReview(0);
            PreviewPlaying=!PreviewPlaying;
        }

        public void ReviewOriginal()
        {
            if (!CheckOpen) return;
            bool next=!Comparing || Variant!=null;
            Comparing=false;
            Comparing=next;
            WaitForReview(-1,null);
            ReviewNotice="";
        }

        private void WaitForReview(int source, StudioLook? look)
        {
            if (!_review.Request(source,look,ModelId)) return;
            _reviewActor=null;
            _requestedRevision=_review.Revision;
            _requestedModel=Index;
            _requestedOutfit=Desired;
        }

        public bool ReviewVariant(int source)
        {
            if (!CheckOpen || source < -1 || source > 1) return false;
            if (source<0)
            {
                Comparing=false;
                WaitForReview(-1,null);
            }
            else
            {
                var item=SavedVariant(source);
                if (item==null)
                {
                    ReviewNotice="Сначала запомните "+(source==0 ? "A" : "B")+" из черновика";
                    return false;
                }
                if (!Preview(item))
                {
                    ReviewNotice=item.model!=ModelId ? "Выберите облик той же основы" :
                        "Нет вещи. Откройте наряд и замените её";
                    return false;
                }
                WaitForReview(source,item);
            }
            ReviewNotice="";
            return true;
        }

        private bool AdvanceReview(float dt)
        {
            if (Fitting)
            {
                if (_failure==(Index,Desired)) ReviewNotice="Вещь недоступна. Вернитесь к наряду";
                return false;
            }
            if (_review.Pending)
                return _review.Resolve(_requestedRevision,_requestedModel==Index && _requestedOutfit==Desired);
            int old=ReviewIndex;
            _review.Advance(dt);
            FrameChange(old);
            return true;
        }

        // Для повторов используем одинаковую частоту движения, независимо от скорости отрисовки.
        // При прыжке назад или смене аватара восстанавливаем физику с начала нужной части.
        private void ReviewHair()
        {
            var profile=Variant ?? Face;
            var palette=Avatar.Palette;
            if (!HairPhysics)
            {
                _reviewActor=null;
                palette.AnimateHair(Avatar.Head,0,false,Vector3.zero);
                return;
            }
            const float step=1f/60;
            int section=ReviewFigure ? ReviewIndex : 0;
            float offset=ReviewSequence.At(section).Seconds;
            int tick=Mathf.RoundToInt((PoseTime-offset)/step);
            Vector3 wind=Airflow(Avatar.Root);
            if (_reviewActor!=Avatar || _reviewProfile!=profile || _reviewSection!=section ||
                _reviewWind!=wind || _reviewTick>tick)
            {
                _reviewActor=Avatar;
                _reviewProfile=profile;
                _reviewSection=section;
                _reviewWind=wind;
                _reviewTick=-1;
            }
            bool walk=ReviewFigure && ViewPose==StudioPose.Walk;
            while (_reviewTick<tick)
            {
                _reviewTick++;
                float seconds=offset+_reviewTick*step;
                if (walk)
                {
                    Avatar.Body.Restore();
                    Avatar.Root.position=Stage;
                    Avatar.Body.Apply(profile,Comparing && Variant==null,ViewPose,0,ReviewCycle(seconds));
                }
                else if (!ReviewFigure) Avatar.Rig.SampleHead(CheckMotion(seconds));
                palette.ReviewHairStep(Avatar.Head,step,wind,_reviewTick==0);
            }
            if (walk)
            {
                Avatar.Body.Restore();
                Avatar.Root.position=Stage;
                Avatar.Body.Apply(profile,Comparing && Variant==null,ViewPose,0,ReviewCycle(PoseTime));
            }
            if (!ReviewFigure) Avatar.Rig.SampleHead(CurrentMotion);
            palette.ShowReviewHair();
        }

        private static float ReviewCycle(float seconds) =>
            1.26f+(seconds-ReviewSequence.At((int)ReviewPose.Walk).Seconds)*Mathf.PI*1.6f;
    }
}
