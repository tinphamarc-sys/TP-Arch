using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Đối tượng BIM của tường: mã BIM, bản sao. Từ ADR-0021 tường là nét tim + vùng gộp (không còn block <see cref="BlockPrefix"/> + thuộc tính — W5 dọn I4; tiền tố còn
    /// để nhận ra block tường CŨ chưa chuyển). Thuần — test <c>WallObjectsTests</c>.
    /// </summary>
    public static class WallObjects
    {
        /// <summary>Tiền tố tên block tường do tool tạo.</summary>
        public const string BlockPrefix = "TPA_TUONG_";

        /// <summary>Mã BIM của block tường = mã tường (ổn định qua các lần vẽ lại).</summary>
        public static string BimId(Wall wall) => wall?.Id ?? string.Empty;

        /// <summary>
        /// Biến <paramref name="wall"/> (dữ liệu chép từ tường khác: COPY của AutoCAD, bản sao đối tác) thành tường MỚI: mã mới, lỗ mở mã mới,
        /// bỏ liên kết block cửa của tường gốc.
        /// </summary>
        public static void MakeCopy(Wall wall)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            wall.Id = Guid.NewGuid().ToString("D");
            foreach (WallOpening opening in wall.Openings)
            {
                opening.Id = Guid.NewGuid().ToString("D");
            }

            wall.OpeningRefs.Clear();
        }
    }

    /// <summary>Kết quả áp tư thế (dời / xoay / lật) vào dữ liệu tường.</summary>
    public sealed class WallSyncResult
    {
        public bool Changed { get; set; }

        /// <summary>Lỗi → KHÔNG đổi gì.</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>Trường bỏ qua / lưu ý (vẫn áp phần còn lại).</summary>
        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Errors.Count == 0;
    }

    /// <summary>
    /// Dời / xoay / lật tường theo tư thế trong vân tay (block tường cũ I4 / nét tim tường nét rời) — bộ áp file đối tác. Thông số tường KHÔNG đọc từ thuộc tính nữa
    /// (ADR-0021: chỉ sửa bằng tool). Thuần — test <c>WallObjectsTests</c>.
    /// </summary>
    public static class WallSync
    {
        /// <summary>
        /// Dời / xoay / lật cả block tường: phép biến đổi đưa tư thế <paramref name="before"/> sang <paramref name="after"/> (vị trí, góc, dấu tỷ lệ
        /// của block reference) áp vào đường vẽ (cửa, chỗ nối đi theo). Co giãn → lỗi (tường không co giãn được).
        /// </summary>
        public static WallSyncResult ApplyPose(Wall wall, BimFingerprint before, BimFingerprint after)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            var result = new WallSyncResult();
            if (!Unit(before.ScaleX) || !Unit(before.ScaleY) || !Unit(after.ScaleX) || !Unit(after.ScaleY))
            {
                result.Errors.Add("Tường không co giãn được (SCALE) — chỉ dời / xoay / lật; muốn đổi dày thì kéo mặt tường hoặc sửa bằng tool.");
                return result;
            }

            Func<Vector2, Vector2> map = Map(before, after);
            bool mirrored = BimPose.MirrorChanged(before, after);
            Vector2 probe = map(new Vector2(1000, 0)) - map(new Vector2(0, 0));
            bool moved = map(new Vector2(0, 0)).DistanceTo(new Vector2(0, 0)) > Tolerance.Length
                || probe.DistanceTo(new Vector2(1000, 0)) > Tolerance.Length || mirrored;
            if (!moved)
            {
                return result;
            }

            WallTransform.Apply(wall, map, mirrored);
            result.Changed = true;
            return result;
        }

        /// <summary>Phép biến đổi phẳng: tư thế <paramref name="before"/> → <paramref name="after"/> (<see cref="BimPose.Map"/>).</summary>
        public static Func<Vector2, Vector2> Map(BimFingerprint before, BimFingerprint after) => BimPose.Map(before, after);

        private static bool Unit(double scale) => Math.Abs(Math.Abs(scale) - 1) <= 1e-6;
    }
}
