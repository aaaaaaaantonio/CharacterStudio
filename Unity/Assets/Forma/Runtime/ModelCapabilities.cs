#nullable enable
using System;
using System.Collections.Generic;

namespace Forma
{
    public enum RigStatus { Missing, Available, Ambiguous, Inactive }

    // Инвентаризация одного собранного экземпляра. Новая сборка получает новый отчёт.
    public sealed class ModelCapabilities
    {
        private readonly Dictionary<string, RigStatus> _bones = new(StringComparer.Ordinal);
        private readonly Dictionary<string, RigStatus> _morphs = new(StringComparer.Ordinal);
        public bool HasAnchors => Bone("Head") == RigStatus.Available && Bone("Hips") == RigStatus.Available;
        public RigStatus Bone(string name) => _bones.TryGetValue(name, out var value) ? value : RigStatus.Missing;
        public RigStatus Morph(string name) => _morphs.TryGetValue(name, out var value) ? value : RigStatus.Missing;

        public void ObserveBone(string name)
        {
            if (!_bones.TryAdd(name, RigStatus.Available)) _bones[name] = RigStatus.Ambiguous;
        }

        // Один и тот же морф может затрагивать несколько частей модели.
        public void ObserveMorph(string name, bool movesVertices)
        {
            if (movesVertices || !_morphs.ContainsKey(name))
                _morphs[name] = movesVertices ? RigStatus.Available : RigStatus.Inactive;
        }
    }
}
