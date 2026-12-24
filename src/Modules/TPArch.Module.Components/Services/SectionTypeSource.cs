using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Components.Views;
using TPArch.UI.Shell;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Kiểu dầm, sàn, cột, tường cho hình vẽ trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md): CÙNG danh sách và cùng kiểu đang dùng với mặt bằng — chọn D200x400 ở đâu thì vẽ hình nào cũng là
    /// D200x400. Tường lấy qua <see cref="IWallTypeCatalog"/> của module Tường.
    /// </summary>
    internal static class SectionTypeSource
    {
        private const int StripCount = 8;

        private static IWallTypeCatalog? Walls => ComponentsRuntime.Host?.GetService<IWallTypeCatalog>();

        private static IReadOnlyList<BeamType> Beams => ComponentsRuntime.BeamTypes?.Types ?? BeamRules.Defaults();

        private static IReadOnlyList<SlabType> Slabs => ComponentsRuntime.SlabTypes?.Types ?? SlabRules.Defaults();

        private static IReadOnlyList<ColumnType> Columns => ComponentsRuntime.ColumnTypes?.Types ?? ColumnRules.Defaults();

        /// <summary>Lệnh vẽ của loại cấu kiện.</summary>
        public static string Command(string kind)
        {
            switch (kind)
            {
                case SolidKinds.Beam:
                    return ComponentCommandNames.BeamDraw;
                case SolidKinds.Slab:
                    return ComponentCommandNames.SlabPick;
                case SolidKinds.Column:
                    return ComponentCommandNames.ColumnPlace;
                default:
                    return TpaCommandNames.WallDraw;
            }
        }

        public static IReadOnlyList<SectionType> Of(string kind)
        {
            switch (kind)
            {
                case SolidKinds.Beam:
                    return Beams.Select(t => SectionType.Of(t)).ToList();
                case SolidKinds.Slab:
                    return Slabs.Select(t => SectionType.Of(t)).ToList();
                case SolidKinds.Column:
                    return Columns.Select(t => SectionType.Of(t)).ToList();
                default:
                    IReadOnlyList<WallType>? walls = Walls?.Types;
                    return (walls is null || walls.Count == 0 ? WallTypeRules.Defaults(ComponentsRuntime.CurrentSettings()) : walls).Select(t => SectionType.Of(t)).ToList();
            }
        }

        public static string CurrentId(string kind)
        {
            switch (kind)
            {
                case SolidKinds.Beam:
                    return ComponentsRuntime.BeamTypes?.Current?.Id ?? string.Empty;
                case SolidKinds.Slab:
                    return ComponentsRuntime.SlabTypes?.Current?.Id ?? string.Empty;
                case SolidKinds.Column:
                    return ComponentsRuntime.ColumnTypes?.Current?.Id ?? string.Empty;
                default:
                    return Walls?.CurrentId ?? string.Empty;
            }
        }

        /// <summary>Đặt kiểu đang dùng (mặt bằng cũng vẽ kiểu này).</summary>
        public static void Use(string kind, string id)
        {
            if (string.IsNullOrEmpty(id) || id == CurrentId(kind))
            {
                return;
            }

            switch (kind)
            {
                case SolidKinds.Beam when ComponentsRuntime.BeamTypes != null:
                    ComponentsRuntime.BeamTypes.CurrentId = id;
                    break;
                case SolidKinds.Slab when ComponentsRuntime.SlabTypes != null:
                    ComponentsRuntime.SlabTypes.CurrentId = id;
                    break;
                case SolidKinds.Column when ComponentsRuntime.ColumnTypes != null:
                    ComponentsRuntime.ColumnTypes.CurrentId = id;
                    break;
                case SolidKinds.Wall when Walls is IWallTypeCatalog walls:
                    walls.CurrentId = id;
                    break;
            }
        }

        /// <summary>Hàng ô hình các kiểu trên bảng nhỏ; kiểu của cấu kiện đang chọn luôn có mặt.</summary>
        public static IReadOnlyList<QuickStripItem> Strip(string kind, string selectedId)
        {
            string[] first = { selectedId ?? string.Empty, CurrentId(kind) };
            switch (kind)
            {
                case SolidKinds.Beam:
                    return RecentList.PickInOrder(Beams, first, t => t.Id, StripCount)
                        .Select(t => Item(t.Id, t.SizeText, t.Code + " · " + t.SizeText, ColumnShape.Rectangle, t.Width, t.Depth)).ToList();
                case SolidKinds.Slab:
                    return RecentList.PickInOrder(Slabs, first, t => t.Id, StripCount).Select(t => Item(t.Id, t.Code, t.Code + " · dày " + t.Thickness.ToString("0.#"), SectionSwatch.SlabKind, 0, t.Thickness)).ToList();
                case SolidKinds.Column:
                    return RecentList.PickInOrder(Columns, first, t => t.Id, StripCount).Select(t => Item(t.Id, t.Code, t.Code + " · " + t.SizeText, t.Shape, t.Width, t.Depth)).ToList();
                default:
                    return Walls?.Strip() ?? Array.Empty<QuickStripItem>();
            }
        }

        /// <summary>Mở bảng kiểu ở kiểu <paramref name="selectId"/>; đóng bảng thì chạy lại lệnh <paramref name="resume"/> (rỗng = không).</summary>
        public static void OpenTable(string kind, string selectId, string resume)
        {
            switch (kind)
            {
                case SolidKinds.Beam:
                    if (ComponentsRuntime.BeamTypes != null)
                    {
                        ComponentsRuntime.BeamTypes.PendingSelect = selectId;
                    }

                    CommandResume.Send(ComponentCommandNames.BeamTypes, resume);
                    break;
                case SolidKinds.Slab:
                    if (ComponentsRuntime.SlabTypes != null)
                    {
                        ComponentsRuntime.SlabTypes.PendingSelect = selectId;
                    }

                    CommandResume.Send(ComponentCommandNames.SlabTypes, resume);
                    break;
                case SolidKinds.Column:
                    if (ComponentsRuntime.ColumnTypes != null)
                    {
                        ComponentsRuntime.ColumnTypes.PendingSelect = selectId;
                    }

                    CommandResume.Send(ComponentCommandNames.ColumnTypes, resume);
                    break;
                default:
                    Walls?.OpenTable(selectId, resume);
                    break;
            }
        }

        /// <summary>Nút Xoay có tác dụng: dầm cắt ngang ↔ nhìn dọc (lúc vẽ), cột chữ nhật đổi cạnh nhìn thấy.</summary>
        public static bool CanTurn(SectionPart part, bool drawing)
        {
            if (part.IsBeam)
            {
                return drawing;
            }

            return part.IsColumn && SectionType.Find(Of(SolidKinds.Column), part.TypeId) is SectionType type && type.Other > 0 && Math.Abs(type.Other - type.Width) > SectionShapes.Tol;
        }

        private static QuickStripItem Item(string id, string label, string tip, string shape, double a, double b) =>
            new QuickStripItem(id, label, tip, shape + a.ToString("0.#") + "x" + b.ToString("0.#"), () => new SectionSwatch { Kind = shape, SectionA = a, SectionB = b });
    }
}
