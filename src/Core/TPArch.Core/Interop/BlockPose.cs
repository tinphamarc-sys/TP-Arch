using System;
using TPArch.Core.Geometry;

namespace TPArch.Core.Interop
{
    /// <summary>
    /// Tư thế một bản chèn nhìn trên mặt phẳng: chỗ đặt + ảnh của hai trục đơn vị — đọc được hết MOVE, ROTATE, MIRROR, SCALE (kể cả phóng hai chiều khác nhau). So tư thế trước với sau thì biết người
    /// dùng vừa làm gì, và hai thứ có đi CÙNG nhau không (cos dưới tên phòng — AGENTS mục 29, 37). Khác <see cref="BimPose"/>: có cả tỷ lệ. Thuần — test <c>BlockPoseTests</c>.
    /// </summary>
    public readonly struct BlockPose
    {
        /// <summary>Lệch chỗ (mm) / lệch trục (so với độ dài trục) vẫn coi là một tư thế.</summary>
        private const double PlaceTolerance = 0.01;

        private const double AxisTolerance = 1e-5;

        /// <param name="x">Ảnh của vectơ (1, 0) trong block.</param>
        /// <param name="y">Ảnh của vectơ (0, 1).</param>
        public BlockPose(Vector2 at, Vector2 x, Vector2 y)
        {
            At = at;
            X = x;
            Y = y;
        }

        /// <param name="rotation">Góc xoay của bản chèn (radian); tỷ lệ âm = lật, đúng như AutoCAD ghi.</param>
        public BlockPose(Vector2 at, double rotation = 0, double scaleX = 1, double scaleY = 1)
            : this(at, Angles.Direction(rotation) * scaleX, Angles.Direction(rotation).PerpendicularLeft() * scaleY)
        {
        }

        /// <summary>Chỗ đặt.</summary>
        public Vector2 At { get; }

        public Vector2 X { get; }

        public Vector2 Y { get; }

        /// <summary>Đang lật gương.</summary>
        public bool Mirrored => X.Cross(Y) < 0;

        /// <summary>Tỷ lệ chung (hai chiều khác nhau → trung bình nhân).</summary>
        public double Size => Math.Sqrt(Math.Abs(X.Cross(Y)));

        /// <summary>Góc xoay (radian) + tỷ lệ hai chiều viết lại được đúng tư thế này; lật → <see cref="ScaleY"/> âm.</summary>
        public double Turn => X.Angle;

        public double ScaleX => X.Length;

        public double ScaleY => X.Length > 0 ? X.Cross(Y) / X.Length : Y.Length;

        /// <summary>Hai chiều cùng tỷ lệ.</summary>
        public bool Uniform => Math.Abs(X.Length - Y.Length) <= AxisTolerance * Math.Max(X.Length, Y.Length);

        /// <summary>Cùng chỗ, cùng góc, cùng lật, cỡ <paramref name="size"/> — block người dùng tự thay có đơn vị riêng, cỡ của nó không nói lên gì.</summary>
        public BlockPose Sized(double size) => new BlockPose(At, X.Normalized() * size, Y.Normalized() * size);

        /// <summary>Tư thế ghi trong vân tay.</summary>
        public static BlockPose Of(BimFingerprint stamp)
        {
            if (stamp is null)
            {
                throw new ArgumentNullException(nameof(stamp));
            }

            return new BlockPose(new Vector2(stamp.X, stamp.Y), stamp.Rotation, stamp.ScaleX, stamp.ScaleY);
        }

        /// <summary>Điểm trong block → điểm trên bản vẽ.</summary>
        public Vector2 Apply(Vector2 local) => At + Direction(local);

        /// <summary>Điểm trên bản vẽ → điểm trong block.</summary>
        public Vector2 Local(Vector2 world) => LocalDirection(world - At);

        /// <summary>Phép đưa thứ đứng ở <paramref name="before"/> sang <paramref name="after"/>, cho điểm bất kỳ của bản vẽ.</summary>
        public static Func<Vector2, Vector2> Map(BlockPose before, BlockPose after) => p => after.Apply(before.Local(p));

        /// <summary>Tư thế này sau khi đi CÙNG thứ vừa chuyển từ <paramref name="before"/> sang <paramref name="after"/>.</summary>
        public BlockPose Carried(BlockPose before, BlockPose after) =>
            new BlockPose(after.Apply(before.Local(At)), after.Direction(before.LocalDirection(X)), after.Direction(before.LocalDirection(Y)));

        /// <summary>Cùng chỗ, cùng góc, cùng tỷ lệ, cùng lật / không lật.</summary>
        public bool Near(BlockPose other)
        {
            double slack = AxisTolerance * Math.Max(Math.Max(X.Length, Y.Length), 1e-9);
            return At.DistanceTo(other.At) <= PlaceTolerance && X.DistanceTo(other.X) <= slack && Y.DistanceTo(other.Y) <= slack;
        }

        private Vector2 Direction(Vector2 local) => (X * local.X) + (Y * local.Y);

        private Vector2 LocalDirection(Vector2 world)
        {
            double det = X.Cross(Y);
            return Math.Abs(det) < 1e-12 ? Vector2.Zero : new Vector2(world.Cross(Y) / det, X.Cross(world) / det);
        }
    }
}
