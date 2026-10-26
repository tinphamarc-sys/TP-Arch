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

        /// <summary>
        /// Ngược lại (cho bảng lưới cũ — giao diện chưa đổi ở G1b): lưới v2 đúng dạng v1 → <see cref="AxisGrid"/> gốc + góc theo nhóm; không đúng dạng
        /// (nhóm xiên / quạt / cung, trục lẻ, nhóm không vuông góc / khác điểm gắn, đoạn thò khác nhau trong một nhóm) → null. Dạng v1 = tối đa hai
        /// nhóm song song gắn cùng một điểm: nhóm "dọc" (xếp sang phải) vuông góc nhóm "ngang" (xếp sang trái).
        /// </summary>
        public static AxisGrid? ToAxisGrid(GridSystem system)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (system.Groups.Count == 0 || system.Groups.Count > 2
                || system.Groups.Any(g => g.Kind != GridGroupKind.Parallel || g.Anchor?.Point is null || g.Anchor.Point.Count != 2)
                || system.Axes.Any(a => string.IsNullOrEmpty(a.Group) || system.FindGroup(a.Group) is null || a.Ref != null || a.Pivot != null
                    || a.Line != null || a.Arc != null || a.StartManual || a.EndManual || a.Bubble != null))
            {
                return null;
            }

            GridGroup? vertical = system.Groups.FirstOrDefault(g => g.StacksRight);
            GridGroup? horizontal = system.Groups.FirstOrDefault(g => !g.StacksRight);
            if (system.Groups.Count == 2 && (vertical is null || horizontal is null))
            {
                return null;
            }

            double angle = horizontal != null ? horizontal.Angle : vertical!.Angle - (Math.PI / 2);
            if (vertical != null && Math.Abs(Normalize(vertical.Angle - angle - (Math.PI / 2))) > 1e-9)
            {
                return null; // không vuông góc
            }

            GridGroup first = vertical ?? horizontal!;
            double ox = first.Anchor!.Point![0];
            double oy = first.Anchor.Point[1];
            if (vertical != null && horizontal != null
                && (Math.Abs(vertical.Anchor!.Point![0] - horizontal.Anchor!.Point![0]) > 1e-9 || Math.Abs(vertical.Anchor.Point[1] - horizontal.Anchor.Point[1]) > 1e-9))
            {
                return null;
            }

            var grid = new AxisGrid
            {
                OriginX = ox,
                OriginY = oy,
                Angle = angle,
                Overhang = system.Overhang,
                BubbleBothEnds = system.BubbleBothEnds,
                Vertical = new System.Collections.Generic.List<GridAxis>(),
                Horizontal = new System.Collections.Generic.List<GridAxis>(),
            };

            if (!(Fill(system, vertical, grid.Vertical, out double? bottom, out double? top) && Fill(system, horizontal, grid.Horizontal, out double? left, out double? right)))
            {
                return null;
            }

            grid.OverhangBottom = bottom;
            grid.OverhangTop = top;
            grid.OverhangLeft = left;
            grid.OverhangRight = right;
            return grid;
        }

        private static bool Fill(GridSystem system, GridGroup? group, System.Collections.Generic.List<GridAxis> target, out double? start, out double? end)
        {
            start = null;
            end = null;
            if (group is null)
            {
                return true;
            }

            var axes = system.AxesOf(group.Id).ToList();
            if (axes.Count != group.Spacings.Count + 1
                || axes.Select(a => a.StartOverhang).Distinct().Count() > 1 || axes.Select(a => a.EndOverhang).Distinct().Count() > 1)
            {
                return false;
            }

            for (int i = 0; i < axes.Count; i++)
            {
                target.Add(new GridAxis(axes[i].Name, i == 0 ? 0 : group.Spacings[i - 1]));
            }

            start = axes[0].StartOverhang;
            end = axes[0].EndOverhang;
            return true;
        }

        private static double Normalize(double angle)
        {
            double twoPi = 2 * Math.PI;
            angle %= twoPi;
            if (angle > Math.PI)
            {
                angle -= twoPi;
            }
            else if (angle < -Math.PI)
            {
                angle += twoPi;
            }

            return angle;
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
