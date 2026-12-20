#nullable enable
using System;
using UnityEngine;

namespace CharacterStudio
{
    internal sealed partial class FacePanel
    {
        private static readonly string[] SetNames = { "Будни", "Спорт", "Вечер", "Выход" };
        private static readonly string[] Transfers = { "Заменить", "Снять", "Оставить" };
        private bool _transferring, _innerPalette;
        private int _recipients, _transferRevision, _transferSlot;
        private OutfitAction _transferMode;
        private OutfitChange[] _preview = Array.Empty<OutfitChange>();

        private void StopWardrobeInput()
        {
            _transferring = false;
            _innerPalette = false;
            _recipients = 0;
            _preview = Array.Empty<OutfitChange>();
        }

        private void PreviewTransfer(FaceProfile face)
        {
            int source = OutfitSet.Active(face);
            int[] targets = Array.FindAll(new[] {0,1,2,3},n => (_recipients & 1<<n) != 0 && n!=source);
            _preview = OutfitSet.Preview(face,source,targets,PieceIds[_transferSlot],_transferMode);
            _transferRevision = face.Revision;
        }

        private void SetCards(CharacterEditor editor, float x, float y)
        {
            var face = editor.Face;
            int current = OutfitSet.Active(face);
            for (int i=0; i<OutfitSet.Count; i++)
            {
                bool source = i==current;
                bool selected = _transferring && (_recipients & 1<<i)!=0;
                var r = new Rect(x+86*i,y+185,80,107);
                string name = selected ? "+ "+SetNames[i] : SetNames[i];
                Fill(r,source ? Pine : selected ? Gold : Stone,8);
                var card=editor.PresetThumb(i);
                if (card!=null) GUI.DrawTexture(new Rect(r.x+3,r.y+4,74,76),card,ScaleMode.ScaleAndCrop);
                else Text(new Rect(r.x,r.y,80,74),"···",_caption,source ? Paper : Muted);
                Text(new Rect(r.x,r.y+79,80,26),name,_button,source ? Paper : Ink);
                if (source || !GUI.Button(r,GUIContent.none,GUIStyle.none)) continue;
                if (_transferring)
                {
                    _recipients ^= 1<<i;
                    PreviewTransfer(face);
                }
                else OutfitSet.Select(face,i);
            }
        }

        private void OutfitGallery(CharacterEditor editor, float x, float y)
        {
            var face = editor.Face;
            if (_transferring && _transferRevision!=face.Revision) StopWardrobeInput();
            if (_transferring) TransferButtons(editor,x,y);
            else
            {
                PoseButtons(editor,x,y+141);
                SetCards(editor,x,y);
                Text(new Rect(x,y+303,338,24),"ШАБЛОН ДЛЯ ВЫБРАННОГО НАРЯДА",_small,Pine);
                bool enabled = GUI.enabled;
                for (int i=0; i<Occasions.Length; ++i)
                {
                    GUI.enabled = enabled && editor.CanWear(i);
                    if (Button(new Rect(x+115*i,y+334,108,36),Occasions[i],Stone,GUI.enabled ? Ink : Muted))
                        Outfit.Set(face,i);
                }
                GUI.enabled=enabled;
                if (Button(new Rect(x,y+385,338,40),"Перенести вещь в другие наряды",Pine,Paper))
                {
                    _transferSlot = _part;
                    _transferMode = OutfitAction.Replace;
                    _recipients = 0;
                    _transferring = true;
                    PreviewTransfer(face);
                }
            }
        }

        private static string Garment(CharacterEditor editor, string slot, int n) =>
            slot=="wrist" ? n==0 ? "нет" : Bands[n] : n==0 ? slot=="inner" ? "без топа" : "База" : editor.Item(slot,n)?.label ?? "Недоступно";

        private void TransferButtons(CharacterEditor editor, float x, float y)
        {
            var face = editor.Face;
            bool available = GUI.enabled;
            for (int i=0; i<PieceNames.Length; ++i)
            {
                bool on = i==_transferSlot;
                if (!Button(PieceRect(x, y+141, i),PieceNames[i],on ? Pine : Stone,on ? Paper : Ink)) continue;
                _transferSlot=i;
                PreviewTransfer(face);
            }
            SetCards(editor,x,y);
            for (int i=0; i<Transfers.Length; ++i)
            {
                if (Button(new Rect(x+115*i,y+302,108,33),Transfers[i],_transferMode==(OutfitAction)i ? Gold : Stone,Ink))
                {
                    _transferMode=(OutfitAction)i;
                    PreviewTransfer(face);
                }
            }
            int source=OutfitSet.Active(face);
            string id=PieceIds[_transferSlot];
            int rgb=OutfitSet.Rgb(face,source,id);
            string item=Garment(editor,id,OutfitSet.Item(face,source,id));
            string title=_transferMode==OutfitAction.Remove ? "Вернуть базовую вещь и цвет" :
                _transferMode==OutfitAction.Keep ? "Выбранные наряды останутся прежними" :
                SetNames[source]+"    ·    "+item+"    ·    "+(rgb<0 ? "исходный цвет" : "#"+rgb.ToString("X6"));
            Text(new Rect(x,y+340,338,25),title,_small,Pine);
            if (id=="inner" && editor.Item("inner",1)==null)
                Text(new Rect(x,y+379,338,49),"Для этой основы нет второго топа",_hint,Muted);
            else if (_preview.Length==0)
                Text(new Rect(x,y+379,338,49),"Отметьте карточки получателей",_hint,Muted);
            bool changed=false, blocked=false;
            for (int i=0; i<_preview.Length && (id!="inner" || editor.Item("inner",1)!=null); ++i)
            {
                var c=_preview[i];
                bool same=c.Before==c.After && c.BeforeRgb==c.AfterRgb;
                string note=c.Blocked ? id=="wrist" ? "рукав закрывает браслет" : "нужно открытое худи" :
                    same ? "без изменений" :
                    Garment(editor,id,c.Before)+" → "+Garment(editor,id,c.After)+
                    (c.RemovesWrist ? " · снять браслет" : c.RemovesInner ? " · снять топ" : "");
                Text(new Rect(x,y+369+34*i,338,31),SetNames[c.Target]+"   "+note,_label,c.Blocked ? Muted : Ink);
                changed |= !same;
                blocked |= c.Blocked;
            }
            if (Button(new Rect(x,y+488,136,39),"Назад   Esc",Stone,Ink)) StopWardrobeInput();
            GUI.enabled=available && !editor.Fitting && changed && !blocked && _transferring;
            if (Button(new Rect(x+145,y+488,193,39),"Подтвердить",GUI.enabled ? Pine : Stone,GUI.enabled ? Paper : Muted))
            {
                if (OutfitSet.Apply(face,_preview)) StopWardrobeInput();
                else PreviewTransfer(face);
            }
            GUI.enabled=available;
        }

        private bool EditingInner(CharacterEditor editor) =>
            _innerPalette && editor.ClothesOpen && editor.StyleTab==1 && Outfit.Index(editor.Face,"inner")!=0;

        private static int InnerColor(FaceProfile face)
        {
            int rgb=OutfitSet.Rgb(face,OutfitSet.Active(face),"inner");
            return rgb<0 ? 0xECE2D8 : rgb;
        }
    }
}
