#nullable enable
using System;
using System.Collections.Generic;

namespace CharacterStudio
{
    public enum OutfitAction { Replace, Remove, Keep }

    public readonly struct OutfitChange
    {
        public readonly int Source, Target, Before, After, BeforeRgb, AfterRgb;
        public readonly string Slot;
        public readonly OutfitAction Action;
        public readonly bool RemovesWrist, RemovesInner;
        public readonly bool Blocked;
        internal readonly OutfitSet.Batch? Batch;
        internal readonly int Position;

        internal OutfitChange(OutfitSet.Batch batch, int position, int target, OutfitAction action,
            int before, int after, int beforeRgb, int afterRgb, bool wrist, bool inner, bool blocked)
        {
            Batch = batch;
            Position = position;
            Source = batch.Source;
            Slot = batch.Slot;
            Target = target;
            Action = action;
            Before = before;
            After = after;
            BeforeRgb = beforeRgb;
            AfterRgb = afterRgb;
            RemovesWrist = wrist;
            RemovesInner = inner;
            Blocked = blocked;
        }
    }

    // В базовом разделе остаётся первый наряд. В остальных нет копий причёски и черт лица.
    public sealed class OutfitSet
    {
        public const int Count = 4;
        private const int Top = 0, Wrist = 3, Inner = 4;
        private const string Section = "outfits", Selected = "outfitActive";
        private static readonly string[] Slots = { "top", "bottom", "shoes", "wrist", "inner" };
        private static readonly int[] Limits = { 3,3,2,2,1 };
        private static readonly string[] Labels = { "Верх", "Низ", "Обувь", "Браслет", "Поддёвка" };
        // От 0 до 2^24 включительно каждый целый код представим в float без потерь.
        // 0 означает исходный материал, 1..16777216 задают все цвета от чёрного до белого.
        private const int ColorSteps = 1 << 24;
        private readonly FaceDraft _active;
        private readonly FaceDraft[,] _pieces = new FaceDraft[Count,Slots.Length];
        private readonly FaceDraft?[,] _colors = new FaceDraft?[Count,Slots.Length];
        private readonly FaceProfile _face;
        private int Current => (int)Math.Round(_active.Value * (Count-1));
        private static bool Valid(int set) => (uint)set < Count;
        private static int Column(string slot) => slot switch
        {
            "top" => Top, "bottom" => 1, "shoes" => 2, "wrist" => Wrist, "inner" => Inner, _ => -1
        };
        private static string Key(int set, int column) => set == 0 ? Slots[column] : "outfit"+set+"_"+Slots[column];
        private static ToneChannel Channel(int column) => (ToneChannel)((int)ToneChannel.Top+column);
        private static int Decode(float code) => (int)Math.Round(code*ColorSteps)-1;
        private static int ToTone(int rgb) => rgb < 0 ? 0 : rgb+FaceProfile.FirstRgb;

        internal OutfitSet(FaceProfile face, int group)
        {
            _face=face;
            face.Define(group,Selected,"Комплект",0,steps:Count-1,extension:Section);
            _active=face.Control(Selected);
            for (int set=0; set<Count; ++set)
                for (int col=0; col<Slots.Length; ++col)
                {
                    string key = Key(set,col);
                    if (set!=0 || col==Inner)
                    {
                        face.Define(group,key,Labels[col],0,Limits[col]/8f,8,Section);
                        face.Define(group,key+"Rgb","Цвет",0,steps:ColorSteps,extension:Section);
                        _colors[set,col]=face.Control(key+"Rgb");
                    }
                    _pieces[set,col]=face.Control(key);
                }
        }

        internal FaceDraft? Piece(string slot)
        {
            int col=Column(slot);
            return col<0 ? null : _pieces[Current,col];
        }

        internal int? ActiveTone(ToneChannel channel)
        {
            if (Current==0 || channel<ToneChannel.Top || channel>ToneChannel.Accessory) return null;
            return ToTone(ReadColor(Current,(int)channel-(int)ToneChannel.Top));
        }

        internal bool SetTone(ToneChannel channel, int tone)
        {
            if (Current==0 || channel<ToneChannel.Top || channel>ToneChannel.Accessory) return false;
            WriteColor(Current,(int)channel-(int)ToneChannel.Top,tone==0 ? -1 : tone-FaceProfile.FirstRgb);
            return true;
        }

        internal static void ReadPalette(IReadOnlyDictionary<string,float> values, int[] tones)
        {
            if (!values.TryGetValue(Selected,out float choice)) return;
            int set=(int)Math.Round(choice*(Count-1));
            if (set==0) return;
            for (int col=0; col<Inner; ++col)
                tones[(int)Channel(col)]=ToTone(Decode(values[Key(set,col)+"Rgb"]));
        }

        private int ReadColor(int set, int col) => _colors[set,col] is FaceDraft d
            ? Decode(d.Value) : Math.Max(-1,_face.BaseTone(Channel(col))-FaceProfile.FirstRgb);

        private void WriteColor(int set, int col, int rgb)
        {
            if (_colors[set,col] is FaceDraft d) d.Value=(rgb+1)/(float)ColorSteps;
            else _face.SetBaseTone(Channel(col),ToTone(rgb));
        }

        public static int Active(FaceProfile face) => face.Outfits?.Current ?? 0;
        public static bool Select(FaceProfile face, int set)
        {
            if (!Valid(set) || face.Outfits is not OutfitSet outfits) return false;
            if (outfits.Current==set) return true;
            face.EndEdit();
            outfits._active.Value=set/(Count-1f);
            face.RefreshView();
            return true;
        }

        public static int Item(FaceProfile face, int set, string slot)
        {
            int col=Column(slot);
            return Valid(set) && col>=0 && face.Outfits is OutfitSet outfits
                ? (int)Math.Round(outfits._pieces[set,col].Value*8) : -1;
        }

        public static int Rgb(FaceProfile face, int set, string slot)
        {
            int col=Column(slot);
            return Valid(set) && col>=0 && face.Outfits is OutfitSet outfits ? outfits.ReadColor(set,col) : -1;
        }

        private static bool Fits(int top, int col, int item) =>
            item==0 || (col!=Wrist || top<2) && (col!=Inner || top==2);

        public static bool SetInnerRgb(FaceProfile face, int rgb)
        {
            if (rgb < -1 || rgb > 0xFFFFFF || face.Outfits is not OutfitSet outfits ||
                Item(face,outfits.Current,"inner")!=1) return false;
            face.BeginEdit();
            outfits.WriteColor(outfits.Current,Inner,rgb);
            face.EndEdit();
            return true;
        }

        internal static void WriteInner(FaceProfile face,int rgb)
        {
            if (face.Outfits is OutfitSet outfits) outfits.WriteColor(outfits.Current,Inner,rgb);
        }

        internal static bool Allowed(IReadOnlyDictionary<string,float> values)
        {
            for (int set=0; set<Count; ++set)
            {
                int top=(int)Math.Round(8*values[Key(set,Top)]);
                if (!Fits(top,Wrist,(int)Math.Round(8*values[Key(set,Wrist)])) ||
                    !Fits(top,Inner,(int)Math.Round(8*values[Key(set,Inner)]))) return false;
            }
            return true;
        }

        internal static bool CanWear(FaceProfile face, string slot, int n) =>
            (slot=="hairStyle" || slot=="beard" || Column(slot)>=0) &&
            Fits(Item(face,Active(face),"top"),Column(slot),n);

        internal static void ClearIncompatible(FaceProfile face, int top)
        {
            if (!Fits(top,Wrist,1)) face.Control("wrist").Value=0;
            if (!Fits(top,Inner,1)) face.Control("inner").Value=0;
        }

        internal sealed class Batch
        {
            internal readonly FaceProfile Owner;
            internal readonly int Revision, Source, Length;
            internal readonly string Slot;
            internal Batch(FaceProfile face, int source, string slot, int length)
            {
                Owner=face;
                Revision=face.Revision;
                Source=source;
                Slot=slot;
                Length=length;
            }
        }

        public static OutfitChange[] Preview(FaceProfile face, int source, int[] targets, string slot) =>
            Preview(face,source,targets,slot,OutfitAction.Replace);

        public static OutfitChange[] Preview(FaceProfile face, int source, int[] targets, string slot, OutfitAction action)
        {
            var empty=Array.Empty<OutfitChange>();
            int col=Column(slot);
            if (!Valid(source) || face.Outfits==null || col<0 || targets==null || targets.Length<1 ||
                targets.Length>=Count || action<OutfitAction.Replace || action>OutfitAction.Keep) return empty;
            var batch=new Batch(face,source,slot,targets.Length);
            var changes=new OutfitChange[targets.Length];
            int mask=1<<source;
            for (int i=0; i<targets.Length; ++i)
            {
                int target=targets[i];
                if (!Valid(target) || (mask & 1<<target)!=0) return empty;
                mask|=1<<target;
                changes[i]=Describe(batch,i,target,action);
            }
            return changes;
        }

        private static OutfitChange Describe(Batch batch, int position, int target, OutfitAction action)
        {
            var face=batch.Owner;
            string slot=batch.Slot;
            int col=Column(slot);
            int before=Item(face,target,slot), prior=Rgb(face,target,slot);
            int after=action==OutfitAction.Remove ? 0 : action==OutfitAction.Keep ? before : Item(face,batch.Source,slot);
            int rgb=action==OutfitAction.Remove ? -1 : action==OutfitAction.Keep ? prior : Rgb(face,batch.Source,slot);
            bool wrist=col==Top && !Fits(after,Wrist,Item(face,target,"wrist"));
            bool inner=col==Top && !Fits(after,Inner,Item(face,target,"inner"));
            return new OutfitChange(batch,position,target,action,before,after,prior,rgb,wrist,inner,
                !Fits(Item(face,target,"top"),col,after));
        }

        public static bool Apply(FaceProfile face, OutfitChange[] changes)
        {
            if (face.Outfits is not OutfitSet outfits || changes==null || changes.Length==0 ||
                changes[0].Batch is not Batch batch || batch.Owner!=face || batch.Revision!=face.Revision ||
                batch.Length!=changes.Length) return false;
            bool any=false;
            for (int i=0; i<changes.Length; ++i)
            {
                var c=changes[i];
                if (c.Batch!=batch || c.Position!=i || c.Blocked || !c.Equals(Describe(batch,i,c.Target,c.Action))) return false;
                any|=c.Before!=c.After || c.BeforeRgb!=c.AfterRgb || c.RemovesWrist || c.RemovesInner;
            }
            if (!any) return false;
            face.EndEdit();
            face.BeginEdit();
            int col=Column(batch.Slot);
            foreach (var c in changes)
            {
                outfits._pieces[c.Target,col].Value=c.After/8f;
                outfits.WriteColor(c.Target,col,c.AfterRgb);
                if (c.RemovesWrist) outfits._pieces[c.Target,Wrist].Value=0;
                if (c.RemovesInner) outfits._pieces[c.Target,Inner].Value=0;
            }
            face.EndEdit();
            return true;
        }
    }
}
