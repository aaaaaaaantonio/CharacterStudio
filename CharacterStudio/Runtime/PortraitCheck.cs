#nullable enable
using UnityEngine;

namespace CharacterStudio
{
    public partial class CharacterEditor
    {
        public PortraitLightMode LightMode { get; set; }
        public bool HidePanel { get; set; }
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
            if (mode==PortraitLightMode.Side) { _light.intensity=2.35f; _fill.intensity=.07f; }
            _rim.intensity = warm ? 1.36f : .94f;
            _rim.color = day ? new Color(.86f, .92f, 1f) : new Color(1, .88f, .72f);
        }

        private static float Pulse(float time, float center, float radius) =>
            Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 - Mathf.Abs(time - center) / radius));

        private static FaceMotion CheckMotion(float t)
        {
            float glance = Pulse(t,1.1f,.9f);
            float turn = Pulse(t,1.3f,.85f);
            return new FaceMotion(Pulse(t,1.87f,.115f),glance*13,glance*2,turn*.35f,0,turn*6,turn*.9f);
        }

        private void CheckPose()
        {
            float t = Mathf.Clamp(PoseTime,0,PreviewDuration);
            CurrentMotion = CheckMotion(t);
            CurrentMouth = _syllables.At(t);
            CurrentEmotion = default;
            Avatar.Rig.Apply(CurrentMotion,Pulse(t,3,1),CurrentEmotion,CurrentMouth);
        }

        public void EditReviewFace(int group)
        {
            if (!CheckOpen || (uint)group>7) return;
            LeaveReview();
            SetPage(StudioPage.Face,true);
            Group=group;
            Zoom=PortraitFraming.DetailZoom;
            Yaw=group==7 ? 74 : 0;
            HidePanel=false;
            HairHidden=false;
            Sculpting=true;
        }

        public void EditReviewStyle(bool hair)
        {
            if (!CheckOpen) return;
            LeaveReview();
            ClothesOpen=true;
            StyleCloseup=hair;
            HidePanel=false;
            Yaw=0;
            HairToolsOpen=hair;
        }

        public void OpenReviewLibrary()
        {
            if (!CheckOpen || Comparing || !ReviewReady) return;
            LeaveReview();
            LibraryOpen=true;
            Group=0;
            Zoom=1;
            Yaw=0;
            HidePanel=false;
        }
    }

    internal sealed partial class FacePanel
    {
        private static readonly string[] Lamps = { "Студия", "День", "Вечер", "Сбоку" };
        private static readonly string[] ReviewLabels =
            { "Покой", "Взгляд", "Моргание", "Улыбка", "Речь", "Возврат", "Стоя", "Шаг", "Присед", "Сидя", "Руки" };

        private void CheckPortrait(CharacterEditor v, float start, float height)
        {
            float x=start+26, y=Mathf.Max(0,(height-728)*.5f);
            Fill(new Rect(start,0,Width,height),Paper);
            Text(new Rect(x,y+12,216,39),"Проверка",_title,Ink);
            if (Button(new Rect(x+234,y+14,104,36),"Назад   P",Stone,Ink))
            {
                v.OpenCheck();
                return;
            }
            for (int i=0; i<Lamps.Length; i++)
            {
                bool on=(int)v.LightMode==i;
                if (Button(new Rect(x+86*i,y+65,80,34),Lamps[i],on ? Pine : Stone,on ? Paper : Ink))
                    v.LightMode=(PortraitLightMode)i;
            }
            Text(new Rect(x,y+111,338,23),"ЛИЦО     ·     РЕЧЬ БЕЗ ЗВУКА",_small,Pine);
            Text(new Rect(x,y+221,338,23),"ПОЛНЫЙ РОСТ",_small,Pine);
            for (int i=0; i<ReviewSequence.Count; i++)
            {
                bool selected=v.ReviewIndex==i;
                var r=i<6 ? new Rect(x+115*(i%3),y+138+40*(i/3),108,34) : new Rect(x+69*(i-6),y+248,62,34);
                if (Button(r,ReviewLabels[i],selected ? Gold : Stone,Ink)) v.JumpReview(i);
            }
            Text(new Rect(x,y+293,200,26),ReviewLabels[v.ReviewIndex],_label,Ink);
            Text(new Rect(x+191,y+293,147,26),$"{v.PoseTime:F2} / {ReviewSequence.Duration:F2} с",_button,Pine);
            if (Drag(new Rect(x,y+316,338,31),out var p))
                v.PoseTime=Mathf.InverseLerp(x+9,x+329,p.x)*ReviewSequence.Duration;
            Fill(new Rect(x+9,y+329,320,4),Line,2);
            float width=320*v.PoseTime/ReviewSequence.Duration;
            Fill(new Rect(x+9,y+329,width,4),Pine,2);
            Fill(new Rect(x+width,y+322,18,18),Pine,9);
            if (Button(new Rect(x,y+351,52,36),"←",Stone,Ink)) v.StepReview(-1);
            if (Button(new Rect(x+59,y+351,126,36),v.PreviewPlaying ? "Пауза" : "Проиграть",Pine,Paper)) v.PlayReview();
            if (Button(new Rect(x+192,y+351,52,36),"→",Stone,Ink)) v.StepReview(1);
            if (Button(new Rect(x+251,y+351,87,36),"Повтор",v.Repeating ? Gold : Stone,Ink)) v.RepeatReview();
            Text(new Rect(x,y+401,338,22),"СРАВНИТЬ В ЭТОТ МОМЕНТ",_small,Pine);
            bool enabled=GUI.enabled;
            for (int i=0; i<2; i++)
            {
                var item=v.SavedVariant(i);
                bool on=v.Comparing && v.ReviewSource==i && v.ReviewReady;
                GUI.enabled=enabled && (item!=null || !v.Comparing && v.ReviewReady);
                string name=i==0 ? "A" : "B";
                if (Button(new Rect(x+115*i,y+430,108,38),item==null ? "Запомнить "+name : "Вариант "+name,
                    on ? Gold : Stone,Ink))
                {
                    if (item==null) v.Remember(i);
                    else v.ReviewVariant(i);
                }
            }
            GUI.enabled=enabled;
            if (Button(new Rect(x+230,y+430,108,38),"Черновик",!v.Comparing ? Gold : Stone,Ink)) v.ReviewVariant(-1);
            string notice=v.ReviewNotice.Length>0 ? v.ReviewNotice :
                !v.ReviewReady ? "Подготовка модели…" :
                v.Comparing ? "Вернитесь в черновик для сохранения" :
                v.SavedVariant(1)==null ? "Запомните B после правки черновика" : "Сравнение сохраняет ваши правки";
            Text(new Rect(x,y+472,338,34),notice,_hint,Muted);
            Text(new Rect(x,y+513,338,22),"ИЗМЕНИТЬ В ЧЕРНОВИКЕ",_small,Pine);
            int group=v.ReviewIndex==1 || v.ReviewIndex==2 ? 3 : v.ReviewIndex==3 || v.ReviewIndex==4 ? 5 : 4;
            if (Button(new Rect(x,y+541,108,35),Groups[group],Stone,Ink)) { v.EditReviewFace(group); return; }
            if (Button(new Rect(x+115,y+541,108,35),"Волосы",Stone,Ink)) { v.EditReviewStyle(true); return; }
            if (Button(new Rect(x+230,y+541,108,35),"Наряд",Stone,Ink)) { v.EditReviewStyle(false); return; }
            Fill(new Rect(x,y+592,338,1),Line);
            GUI.enabled=enabled && !v.Comparing && v.ReviewReady;
            if (Button(new Rect(x,y+608,164,41),"В библиотеку   L",Stone,Ink)) v.OpenReviewLibrary();
            if (Button(new Rect(x+174,y+608,164,41),"Применить",Pine,Paper)) Finish(v,true);
            GUI.enabled=enabled;
            Text(new Rect(x,y+651,164,23),"Записать в файл",_hint,Muted);
            Text(new Rect(x+174,y+651,164,23),"На этот сеанс",_hint,Muted);
            if (Button(new Rect(x,y+680,338,34),"Скрыть панель    H",Ink,Paper)) v.HidePanel=true;
        }
    }
}
