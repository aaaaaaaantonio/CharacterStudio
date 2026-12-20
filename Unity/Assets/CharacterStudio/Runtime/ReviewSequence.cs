#nullable enable
using System;

namespace CharacterStudio
{
    public enum PortraitLightMode { Neutral, Daylight, Warm, Side }
    public enum ReviewPose { Rest, Glance, Blink, Smile, Speech, Return, Standing, Walk, Squat, Seat, Reach }

    public readonly struct ReviewMoment
    {
        public ReviewPose Pose { get; }
        public float Seconds { get; }
        public float Yaw { get; }
        public float Zoom { get; }
        public PortraitLightMode Light { get; }
        public bool Figure => Pose >= ReviewPose.Standing;

        internal ReviewMoment(ReviewPose pose, float seconds, float yaw = 0, float zoom = 1,
            PortraitLightMode light = PortraitLightMode.Neutral)
        {
            Pose = pose;
            Seconds = seconds;
            Yaw = yaw;
            Zoom = zoom;
            Light = light;
        }
    }

    // Время передаёт вызывающая сторона. Последовательность не применяет и не сохраняет образы.
    public sealed class ReviewSequence
    {
        private static readonly ReviewMoment[] Frames = {
            new(ReviewPose.Rest,0), new(ReviewPose.Glance,1.18f), new(ReviewPose.Blink,1.87f),
            new(ReviewPose.Smile,3), new(ReviewPose.Speech,4.83f), new(ReviewPose.Return,6),
            new(ReviewPose.Standing,6.6f,-14), new(ReviewPose.Walk,7.85f,-33),
            new(ReviewPose.Squat,9.1f,-55), new(ReviewPose.Seat,10.35f,-47), new(ReviewPose.Reach,11.6f,-15)
        };
        public const float Duration = 12.85f;
        public static int Count => Frames.Length;
        public static ReviewMoment At(int index) => (uint)index < Count
            ? Frames[index] : throw new ArgumentOutOfRangeException(nameof(index));
        public static int IndexAt(float seconds)
        {
            if (!float.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            for (int i=Count-1; i>0; i--) if (seconds >= Start(i)) return i;
            return 0;
        }

        // Для мимики контрольная точка лежит внутри воспроизводимого отрезка.
        // У поз тела смена камеры совпадает с началом соответствующего отрезка.
        private static float Start(int i) => i==0 || Frames[i].Figure ? Frames[i].Seconds :
            (Frames[i-1].Seconds+Frames[i].Seconds)*.5f;
        private static float End(int i) => i+1==Count ? Duration : Start(i+1);

        public int Index => IndexAt(Seconds);
        public ReviewMoment Current => At(Index);
        public float Seconds { get; private set; }
        public bool Playing { get; set; }
        public bool Looping { get; private set; }
        public int Source { get; private set; } = -1;
        public bool Pending { get; private set; }
        public long Revision { get; private set; }

        public void Seek(float seconds)
        {
            if (!float.IsFinite(seconds)) return;
            Seconds = Math.Clamp(seconds,0,Duration);
            Playing = Looping = false;
        }
        public void Jump(int index) => Seek(At(index).Seconds);
        public void Step(int direction) => Jump(Math.Clamp(Index + Math.Sign(direction), 0, Count-1));
        public void Repeat()
        {
            Seconds = Start(Index);
            Playing = Looping = true;
        }

        public void Advance(float dt)
        {
            if (!Playing || Pending || !float.IsFinite(dt) || dt<=0) return;
            if (Looping)
            {
                int i = Index;
                float start = Start(i), length = End(i)-start;
                Seconds = start + (Seconds-start+dt) % length;
                if (Seconds >= End(i)) Seconds = start;
            }
            else
            {
                Seconds = Math.Min(Seconds + dt,Duration);
                if (Seconds >= Duration) Playing = false;
            }
        }

        public bool Request(int source, StudioLook? look, string model)
        {
            if (source < -1 || source > 1 || (source==-1 ? look!=null :
                look==null || !look.ValidHeader || look.model!=model)) return false;
            Revision++;
            Source = source;
            Pending = true;
            return true;
        }

        public bool Resolve(long revision, bool ready)
        {
            if (!Pending || revision!=Revision || !ready) return false;
            Pending = false;
            return true;
        }
    }
}
