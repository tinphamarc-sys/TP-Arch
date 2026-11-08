using System.Collections.Generic;
using TPArch.Core.Components;

namespace TPArch.Core.Tests.Components
{
    /// <summary>
    /// Bộ kiểu cố định cho test hình học / thống kê (tiết diện bộ mặc định cũ trước 07/11) — test không phụ thuộc bộ mặc định của tool (đổi theo quy chuẩn người
    /// dùng). Test về chính bộ mặc định gọi <see cref="ColumnRules.Defaults"/> / <see cref="BeamRules.Defaults"/>.
    /// </summary>
    internal static class ComponentFixtures
    {
        public static List<ColumnType> Columns() => new List<ColumnType>
        {
            Column(ColumnShape.Rectangle, 220, 220, "C220"),
            Column(ColumnShape.Rectangle, 220, 300, "C220x300"),
            Column(ColumnShape.Rectangle, 300, 300, "C300"),
            Column(ColumnShape.Round, 300, 300, "D300"),
        };

        public static List<BeamType> Beams() => new List<BeamType>
        {
            Beam(220, 300),
            Beam(220, 400),
            Beam(220, 500),
            Beam(300, 600),
        };

        private static ColumnType Column(string shape, double width, double depth, string code) => new ColumnType
        {
            Id = ColumnRules.DefaultIdPrefix + code.ToLowerInvariant(),
            Code = code,
            Description = "Cột " + code,
            Shape = shape,
            Width = width,
            Depth = depth,
        };

        private static BeamType Beam(double width, double depth) => new BeamType
        {
            Id = BeamRules.DefaultIdPrefix + width + "x" + depth,
            Code = BeamRules.BaseCode(width, depth),
            Description = "Dầm",
            Width = width,
            Depth = depth,
            Concrete = "B20",
        };
    }
}
