using System;

namespace LighthouseExtends.ScreenWindow
{
    // Window identity. Group is "which screen", Target is "which target".
    // With an empty Target, Group alone decides, so a screen has only one window.
    public readonly struct ScreenWindowKey : IEquatable<ScreenWindowKey>
    {
        public ScreenWindowKey(string group, string target = "")
        {
            if (string.IsNullOrEmpty(group))
            {
                throw new ArgumentException("Group must not be empty.", nameof(group));
            }

            Group = group;
            Target = target;
        }

        public string Group { get; }

        public string Target { get; }

        // Default: build from the type name to avoid typo collisions.
        public static ScreenWindowKey FromType<TWindow>()
            where TWindow : IScreenWindow
        {
            return new ScreenWindowKey(typeof(TWindow).Name);
        }

        // Key used for IScreenWindowStateStore.
        public string ToPersistenceKey()
        {
            if (string.IsNullOrEmpty(Target))
            {
                return Group;
            }

            return $"{Group}#{Target}";
        }

        public bool Equals(ScreenWindowKey other)
        {
            return Group == other.Group && Target == other.Target;
        }

        public override bool Equals(object obj)
        {
            return obj is ScreenWindowKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Group, Target);
        }

        public override string ToString()
        {
            return ToPersistenceKey();
        }
    }
}
