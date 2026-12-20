#nullable enable
using System;
using UnityEngine;

namespace CharacterStudio
{
    [CreateAssetMenu(menuName = "CharacterStudio/Conversation", fileName = "Conversation")]
    public sealed class ConversationPreset : ScriptableObject
    {
        public string firstName = "Участник 1", secondName = "Участник 2";
        public SpokenLine[] lines = Array.Empty<SpokenLine>();

        // У разных просмотров могут быть свои записи и метки для одной и той же сцены.
        internal SpokenLine[] CopyLines()
        {
            if (lines == null || Array.Exists(lines, line => line == null)) return Array.Empty<SpokenLine>();
            return Array.ConvertAll(lines, line => line.Copy());
        }
    }
}
