using System.Collections.Generic;
using System.Runtime.Serialization;

namespace TPArch.Core.Walls
{
    /// <summary>Trát 4 mặt. Spec: docs/specs/walls/wall-finish.md</summary>
    [DataContract]
    public sealed class WallFinishes
    {
        public WallFinishes()
        {
            SetDefaults();
        }

        /// <summary>Mặt đứng bên trái (theo chiều vẽ).</summary>
        [DataMember(Name = "left", Order = 1)]
        public WallFinish Left { get; set; } = null!;

        [DataMember(Name = "right", Order = 2)]
        public WallFinish Right { get; set; } = null!;

        /// <summary>Đỉnh tường.</summary>
        [DataMember(Name = "top", Order = 3)]
        public WallFinish Top { get; set; } = null!;

        /// <summary>Đáy tường.</summary>
        [DataMember(Name = "bottom", Order = 4)]
        public WallFinish Bottom { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Left ??= WallFinish.None();
            Right ??= WallFinish.None();
            Top ??= WallFinish.None();
            Bottom ??= WallFinish.None();
        }

        private void SetDefaults()
        {
            Left = WallFinish.None();
            Right = WallFinish.None();
            Top = WallFinish.None();
            Bottom = WallFinish.None();
        }
    }

    [DataContract]
    public sealed class WallFinish
    {
        public WallFinish()
        {
            SetDefaults();
        }

        public WallFinish(string type, double thickness, bool fullHeight, double height)
        {
            Type = type;
            Thickness = thickness;
            FullHeight = fullHeight;
            Height = height;
        }

        /// <summary><see cref="FinishType"/>.</summary>
        [DataMember(Name = "type", Order = 1)]
        public string Type { get; set; } = null!;

        [DataMember(Name = "thickness", Order = 2)]
        public double Thickness { get; set; }

        /// <summary>"Hết" — trát hết chiều cao tường.</summary>
        [DataMember(Name = "fullHeight", Order = 3)]
        public bool FullHeight { get; set; }

        /// <summary>Chiều cao trát khi không chọn "Hết" (mm).</summary>
        [DataMember(Name = "height", Order = 4)]
        public double Height { get; set; }

        public bool IsApplied => Type != FinishType.None && !string.IsNullOrEmpty(Type);

        public static WallFinish None() => new WallFinish(FinishType.None, 15, true, 0);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Type ??= FinishType.None;

        private void SetDefaults()
        {
            Type = FinishType.None;
            Thickness = 15;
            FullHeight = true;
            Height = 0;
        }
    }

    public static class FinishType
    {
        public const string None = "none";
        public const string Inner = "inner";
        public const string Outer = "outer";

        public static readonly IReadOnlyList<string> All = new[] { Inner, Outer, None };
    }
}
