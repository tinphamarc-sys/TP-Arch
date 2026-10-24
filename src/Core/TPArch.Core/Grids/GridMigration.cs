using System;
using System.Linq;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Chuyển lưới v1 (<see cref="AxisGrid"/>: trục dọc + trục ngang, một góc chung) sang v2 (<see cref="GridSystem"/>):
    /// đúng HAI nhóm song song gắn tại gốc v1 (spec grid-v2 mục Migration 1). Mã sinh TẤT ĐỊNH theo vị trí ("v1-v0", "v1-h2"…)
    /// → đọc lại bản vẽ chưa lưu v2 nhiều lần vẫn ra cùng mã (cấu kiện gắn trục không mất liên kết).
    /// </summary>
    public static class GridMigration
    {
        public const string VerticalGroupId = "v1-vertical";
        public const string HorizontalGroupId = "v1-horizontal";

        public static GridSystem FromAxisGrid(AxisGrid grid)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            var system = new GridSystem
            {
                Overhang = grid.Overhang,
                BubbleBothEnds = grid.BubbleBothEnds,
            };

            // v1: trục dọc hướng lên (+Y cục bộ), xếp sang PHẢI (+X); trục ngang hướng sang phải (+X), xếp sang TRÁI (+Y).
            // Bóng tên một đầu của v1 = đầu dưới / đầu trái = đầu "start" theo chiều trục ở đây.
            AddGroup(system, grid, VerticalGroupId, "v1-v", grid.Angle + (Math.PI / 2), GridGroup.RightSide, grid.Vertical.Select(a => (a.Name, a.Spacing)).ToList(),
                grid.OverhangBottom, grid.OverhangTop);
            AddGroup(system, grid, HorizontalGroupId, "v1-h", grid.Angle, GridGroup.LeftSide, grid.Horizontal.Select(a => (a.Name, a.Spacing)).ToList(),
                grid.OverhangLeft, grid.OverhangRight);
            return system;
        }

        private static void AddGroup(
            GridSystem system,
            AxisGrid grid,
            string groupId,
            string axisPrefix,
            double angle,
            string side,
            System.Collections.Generic.List<(string Name, double Spacing)> axes,
            double? startOverhang,
            double? endOverhang)
        {
            if (axes.Count == 0)
            {
                return;
            }

            system.Groups.Add(new GridGroup
            {
                Id = groupId,
                KindText = GridGroup.ParallelKind,
                Anchor = GridAnchor.AtPoint(grid.OriginX, grid.OriginY),
                Angle = angle,
                Side = side,
                Spacings = axes.Skip(1).Select(a => a.Spacing).ToList(),
            });

            for (int i = 0; i < axes.Count; i++)
            {
                system.Axes.Add(new GridAxisDef
                {
                    Id = axisPrefix + i,
                    Name = axes[i].Name ?? string.Empty,
                    Group = groupId,
                    StartOverhang = startOverhang, // trục dọc: đầu dưới; trục ngang: đầu trái
                    EndOverhang = endOverhang,
                });
            }
        }
    }
}
