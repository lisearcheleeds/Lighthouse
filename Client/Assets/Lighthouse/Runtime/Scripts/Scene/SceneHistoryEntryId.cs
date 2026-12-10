using System;

namespace Lighthouse.Scene
{
    /// <summary>
    /// Identifies one entry (one visit) in the scene transition history owned by ISceneManager.
    /// Two visits to the same MainSceneId get different ids. ISceneManager issues each value once and never reuses it.
    /// </summary>
    public sealed class SceneHistoryEntryId : IEquatable<SceneHistoryEntryId>
    {
        public long Value { get; }

        public SceneHistoryEntryId(long value)
        {
            Value = value;
        }

        public bool Equals(SceneHistoryEntryId other) => other is not null && Value == other.Value;
        public override bool Equals(object obj) => obj is SceneHistoryEntryId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public static bool operator ==(SceneHistoryEntryId a, SceneHistoryEntryId b)
            => ReferenceEquals(a, b) || (a is not null && b is not null && a.Value == b.Value);
        public static bool operator !=(SceneHistoryEntryId a, SceneHistoryEntryId b) => !(a == b);
        public override string ToString() => $"SceneHistoryEntry({Value})";
    }
}
