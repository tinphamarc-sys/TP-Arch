using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Grids
{
    public sealed class GridEditResult
    {
        internal GridEditResult(GridSystem system)
        {
            System = system;
        }

        public GridSystem System { get; }

        /// <summary>Thông báo cho người dùng (nhóm / trục bị đóng băng tại chỗ…).</summary>
        public List<string> Messages { get; } = new List<string>();
    }

    /// <summary>Sửa lưới giữ đúng quan hệ gắn (spec grid-v2 mục Dữ liệu "Thứ tự tính"). Không sửa đối tượng gốc — trả về bản sao.</summary>
    public static class GridEditor
    {
        /// <summary>
        /// Xóa một trục. Nhóm / trục lẻ đang gắn vào trục này → chuyển sang gắn ĐIỂM tại vị trí hiện tại (đứng yên) + thông báo.
        /// Trục trong nhóm: gộp hai khoảng hai bên (các trục còn lại không dịch); nhóm hết trục → xóa nhóm.
        /// </summary>
        public static GridEditResult RemoveAxis(GridSystem source, string axisId, GridLayoutOptions? options = null)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            GridSystem system = source.Clone();
            var result = new GridEditResult(system);
            GridAxisDef? target = system.FindAxis(axisId);
            if (target is null)
            {
                return result;
            }

            GridLayoutResult layout = GridLayout.Compute(source, options);
            string targetName = target.Name;

            // 1. Đóng băng mọi thứ phụ thuộc trục bị xóa.
            foreach (GridGroup group in system.Groups.Where(g => g.Anchor != null && g.Anchor.AxisDependencies().Contains(axisId)).ToList())
            {
                Vector2? point = AnchorPointNow(system, group, layout);
                if (point.HasValue)
                {
                    SetAnchorKeepingBlock(system, group, GridAnchor.AtPoint(point.Value.X, point.Value.Y));
                    result.Messages.Add($"{Describe(system, group)} gắn vào trục \"{targetName}\" — giữ nguyên chỗ, không còn đi theo.");
                }
            }

            foreach (GridAxisDef axis in system.Axes.Where(a => a.Group is null && a.Id != axisId).ToList())
            {
                LaidOutAxis? now = layout.Axis(axis.Id);
                if (now is null)
                {
                    continue;
                }

                if (axis.Ref == axisId)
                {
                    Freeze(axis, now);
                    result.Messages.Add($"Trục \"{axis.Name}\" gắn vào trục \"{targetName}\" — giữ nguyên chỗ, không còn đi theo.");
                }
                else if (axis.Pivot != null && axis.Pivot.AxisDependencies().Contains(axisId))
                {
                    axis.Pivot = GridAnchor.AtPoint(now.CarrierPoint.X, now.CarrierPoint.Y);
                    result.Messages.Add($"Trục \"{axis.Name}\" xoay quanh nút có trục \"{targetName}\" — giữ nguyên chỗ, không còn đi theo.");
                }
            }

            // 2. Bỏ trục khỏi nhóm.
            if (target.Group != null)
            {
                GridGroup? group = system.FindGroup(target.Group);
                List<GridAxisDef> members = system.AxesOf(target.Group).ToList();
                int index = members.FindIndex(a => a.Id == axisId);
                if (group != null && index >= 0)
                {
                    if (members.Count == 1)
                    {
                        system.Groups.Remove(group);
                        foreach (GridGroup other in system.Groups)
                        {
                            other.Crosses.Remove(group.Id);
                            if (other.Center == group.Id)
                            {
                                Vector2? center = AnchorPointNow(source, source.FindGroup(group.Id)!, layout);
                                other.Center = null;
                                if (center.HasValue)
                                {
                                    other.Anchor = GridAnchor.AtPoint(center.Value.X, center.Value.Y);
                                }
                            }
                        }
                    }
                    else
                    {
                        RemoveFromGroup(group, index, members.Count, system, layout, members);
                    }
                }
            }

            system.Axes.RemoveAll(a => a.Id == axisId);
            return result;
        }

        private static void RemoveFromGroup(GridGroup group, int index, int count, GridSystem system, GridLayoutResult layout, List<GridAxisDef> members)
        {
            List<double> gaps = group.Kind switch
            {
                GridGroupKind.Parallel => group.Spacings,
                GridGroupKind.Radial => group.Steps,
                _ => new List<double>(),
            };

            if (group.Kind == GridGroupKind.Concentric)
            {
                if (index < group.Radii.Count)
                {
                    group.Radii.RemoveAt(index);
                }

                return;
            }

            if (index == 0)
            {
                // Trục đầu bị xóa: điểm gắn chuyển sang trục kế tiếp, tại chỗ.
                LaidOutAxis? next = layout.Axis(members[1].Id);
                if (group.Kind == GridGroupKind.Parallel && next != null)
                {
                    SetAnchorKeepingBlock(system, group, GridAnchor.AtPoint(next.CarrierPoint.X, next.CarrierPoint.Y));
                }
                else if (group.Kind == GridGroupKind.Radial && gaps.Count > 0)
                {
                    group.StartAngle += gaps[0];
                }

                if (gaps.Count > 0)
                {
                    gaps.RemoveAt(0);
                }
            }
            else if (index == count - 1)
            {
                gaps.RemoveAt(gaps.Count - 1);
            }
            else
            {
                gaps[index - 1] += gaps[index];
                gaps.RemoveAt(index);
            }
        }

        /// <summary>
        /// Đổi điểm gắn nhưng giữ nhóm "cùng khối" (cùng điểm gắn cũ) vẫn kéo dài tới nhau: thêm vào <see cref="GridGroup.Crosses"/>
        /// — nếu không, trục mất phạm vi kéo dài tự động.
        /// </summary>
        internal static void SetAnchorKeepingBlock(GridSystem system, GridGroup group, GridAnchor anchor)
        {
            List<GridGroup> block = system.Groups.Where(h => h.Id != group.Id && group.Anchor != null && group.Anchor.SameAs(h.Anchor)).ToList();
            group.Anchor = anchor;
            foreach (GridGroup h in block.Where(h => !anchor.SameAs(h.Anchor) && !group.Crosses.Contains(h.Id) && !h.Crosses.Contains(group.Id)))
            {
                group.Crosses.Add(h.Id);
            }
        }

        private static Vector2? AnchorPointNow(GridSystem system, GridGroup group, GridLayoutResult layout)
        {
            GridAxisDef? first = system.AxesOf(group.Id).FirstOrDefault();
            LaidOutAxis? now = first is null ? null : layout.Axis(first.Id);
            if (now is null)
            {
                return null;
            }

            // Song song: điểm gốc trục đầu nằm trên trục đầu; quạt / cung: tâm.
            return now.Curve.IsArc ? now.Curve.Center : now.CarrierPoint;
        }

        private static void Freeze(GridAxisDef axis, LaidOutAxis now)
        {
            Curve2 c = now.Curve;
            axis.Ref = null;
            axis.Offset = 0;
            if (c.IsArc)
            {
                axis.Arc = new List<double> { c.Center.X, c.Center.Y, c.Radius, c.StartAngle, c.EndAngle };
            }
            else
            {
                axis.Line = new List<double> { c.Start.X, c.Start.Y, c.End.X, c.End.Y };
            }

            axis.StartMode = axis.EndMode = null; // trục tuyệt đối: giữ đúng hai đầu hiện tại
            axis.Start = axis.End = 0;
        }

        private static string Describe(GridSystem system, GridGroup group)
        {
            List<string> names = system.AxesOf(group.Id).Select(a => a.Name).Where(n => n.Length > 0).ToList();
            string range = names.Count == 0 ? string.Empty : names.Count == 1 ? " " + names[0] : $" {names[0]}–{names[names.Count - 1]}";
            return group.Label() + range;
        }
    }
}
