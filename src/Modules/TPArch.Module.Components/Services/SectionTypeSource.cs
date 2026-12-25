using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Components.Views;
using TPArch.UI.Shell;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using SectionType = TPArch.Core.Sections.SectionType;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Kiểu dầm, sàn, cột, tường cho hình vẽ trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md): CÙNG danh sách và cùng kiểu đang dùng với mặt bằng — chọn D200x400 ở đâu thì vẽ hình nào cũng là
    /// D200x400. Tường, cửa, bộ số hốc lấy qua <see cref="IWallTypeCatalog"/>, <see cref="IOpeningCatalog"/> của module Tường; "kiểu" trần là bốn hình bấm sẵn.
    /// </summary>
    internal static class SectionTypeSource
    {
        private const int StripCount = 8;

        /// <summary>Trần không có bảng kiểu: hình đang dùng, dày tấm và bộ số của từng hình nhớ trên máy (AGENTS.md mục 22).</summary>
        private const string CeilingKey = "components.section.ceiling.";
        private const string CeilingShapeKey = CeilingKey + "shape";
        private const string CeilingBoardKey = CeilingKey + "board";

        private static IWallTypeCatalog? Walls => ComponentsRuntime.Host?.GetService<IWallTypeCatalog>();

        private static IOpeningCatalog? Openings => ComponentsRuntime.Host?.GetService<IOpeningCatalog>();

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
                case SectionHoleKinds.Opening:
                    return TpaCommandNames.OpeningAdd;
                case SectionHoleKinds.Niche:
                    return TpaCommandNames.NicheAdd;
                case SectionCeilingKinds.Ceiling:
                    return string.Empty; // không mở bảng kiểu giữa chừng nên không có gì để chạy lại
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
                case SectionHoleKinds.Opening:
                    LintelSettings lintels = Lintels();
                    IReadOnlyList<DoorType>? doors = Openings?.Types;
                    return (doors is null || doors.Count == 0 ? DoorTypeRules.Defaults(ComponentsRuntime.CurrentSettings()) : doors).Select(t => SectionType.Of(t, lintels)).ToList();
                case SectionHoleKinds.Niche:
                    return new[] { Niche(Openings?.Niche ?? WallNiche.CreateNew()) };
                case SectionCeilingKinds.Ceiling:
                    double board = ToolState.GetNumber(CeilingBoardKey, SectionCeilings.DefaultThickness);
                    return SectionCeilingKinds.Shapes.Select(s => SectionType.Ceiling(s, board > 0 ? board : SectionCeilings.DefaultThickness, CeilingOf(s))).ToList();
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
                case SectionHoleKinds.Opening:
                    return Openings?.CurrentId ?? string.Empty;
                case SectionHoleKinds.Niche:
                    return Of(kind)[0].Id;
                case SectionCeilingKinds.Ceiling:
                    return ToolState.GetString(CeilingShapeKey, SectionCeilingKinds.Step);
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
                case SectionHoleKinds.Opening when Openings is IOpeningCatalog openings:
                    openings.CurrentId = id;
                    break;
                case SectionCeilingKinds.Ceiling:
                    ToolState.SetString(CeilingShapeKey, id);
                    break;
            }
        }

        /// <summary>Vừa đặt một cửa kiểu này → lên đầu danh sách hay dùng.</summary>
        public static void Used(string kind, string id)
        {
            if (kind == SectionHoleKinds.Opening && id.Length > 0)
            {
                Openings?.Used(id);
            }
        }

        /// <summary>Số đo hốc vừa đổi lúc vẽ → bộ số dùng chung với mặt bằng.</summary>
        public static void KeepNiche(SectionPart part)
        {
            if (Openings is IOpeningCatalog openings && part.Hole is SectionHole hole)
            {
                WallNiche niche = openings.Niche;
                (niche.Width, niche.Height, niche.Depth, niche.Sill) = (part.Width, part.Height, hole.Depth, hole.Sill);
                (niche.LintelTop, niche.LintelBottom) = (hole.LintelTop > 0, hole.LintelBottom > 0);
                openings.Niche = niche;
            }
        }

        /// <summary>Số đo của hình trần đang vẽ vừa đổi → lần sau vẽ hình này ra đúng số đó, ở mặt cắt lẫn mặt đứng.</summary>
        public static void KeepCeiling(SectionPart part)
        {
            if (SectionCeilings.IsTemplate(part.Ceiling) && part.Clone().Ceiling is SectionCeiling ceiling && SectionCeilingKinds.Shapes.Contains(part.TypeId))
            {
                (ceiling.Off, ceiling.Over) = (null, null); // tắt khung xương, ty treo là của lệnh, không của hình
                ToolState.SetObject(CeilingKey + part.TypeId, ceiling);
                ToolState.SetNumber(CeilingBoardKey, part.Width);
            }
        }

        private static SectionCeiling CeilingOf(string shape)
        {
            SectionCeiling usual = SectionCeilings.Template(shape);
            return ToolState.GetObject<SectionCeiling>(CeilingKey + shape) is SectionCeiling kept && SectionCeilings.IsTemplate(kept) && kept.Spans.Count == usual.Spans.Count ? kept : usual;
        }

        /// <summary>Bề dày hoàn thiện của kiểu tường đang dùng — cửa đặt trước khi có tường.</summary>
        public static double WallDepth()
        {
            IReadOnlyList<SectionType> types = Of(SolidKinds.Wall);
            SectionType? type = SectionType.Find(types, CurrentId(SolidKinds.Wall)) ?? types.FirstOrDefault();
            return type is null ? new SectionDrawOptions().WallDepth : type.Width + type.LeftCoat + type.RightCoat;
        }

        /// <summary>Hàng ô hình các kiểu trên bảng nhỏ; kiểu của cấu kiện đang chọn luôn có mặt. Trần: bốn hình, trần đang có thì bấm ô là thêm / bỏ hình đó.</summary>
        /// <param name="free">Trần người dùng đã sửa thành hình khác: bấm ô là dựng lại hình đó.</param>
        public static IReadOnlyList<QuickStripItem> Strip(SectionPart part, bool free = false)
        {
            string kind = part.Kind, selectedId = part.TypeId;
            string[] first = { selectedId, CurrentId(kind) };
            switch (kind)
            {
                case SectionCeilingKinds.Ceiling:
                    return SectionCeilingKinds.Shapes.Select(s => CeilingItem(s, part.Ceiling, free)).ToList();
                case SolidKinds.Beam:
                    return RecentList.PickInOrder(Beams, first, t => t.Id, StripCount)
                        .Select(t => Item(t.Id, t.SizeText, t.Code + " · " + t.SizeText, ColumnShape.Rectangle, t.Width, t.Depth)).ToList();
                case SolidKinds.Slab:
                    return RecentList.PickInOrder(Slabs, first, t => t.Id, StripCount).Select(t => Item(t.Id, t.Code, t.Code + " · dày " + t.Thickness.ToString("0.#"), SectionSwatch.SlabKind, 0, t.Thickness)).ToList();
                case SolidKinds.Column:
                    return RecentList.PickInOrder(Columns, first, t => t.Id, StripCount).Select(t => Item(t.Id, t.Code, t.Code + " · " + t.SizeText, t.Shape, t.Width, t.Depth)).ToList();
                case SectionHoleKinds.Opening:
                    return Openings?.Strip(selectedId) ?? Array.Empty<QuickStripItem>();
                case SectionHoleKinds.Niche:
                    return Array.Empty<QuickStripItem>();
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
                case SectionHoleKinds.Opening:
                    Openings?.OpenTable(selectId, resume);
                    break;
                case SectionHoleKinds.Niche:
                case SectionCeilingKinds.Ceiling:
                    break; // không có bảng kiểu: gõ số ngay trên hình
                default:
                    Walls?.OpenTable(selectId, resume);
                    break;
            }
        }

        /// <summary>Nút Xoay có tác dụng: dầm cắt ngang ↔ nhìn dọc (lúc vẽ), cột chữ nhật đổi cạnh nhìn thấy, trần giật cấp giữa cao ↔ giữa thấp.</summary>
        public static bool CanTurn(SectionPart part, bool drawing)
        {
            if (part.IsBeam)
            {
                return drawing;
            }

            if (part.IsCeiling)
            {
                return SectionCeilings.CanTurn(part.Ceiling);
            }

            return part.IsColumn && SectionType.Find(Of(SolidKinds.Column), part.TypeId) is SectionType type && type.Other > 0 && Math.Abs(type.Other - type.Width) > SectionShapes.Tol;
        }

        private static SectionType Niche(WallNiche niche)
        {
            (double height, double _) = SectionHoles.DefaultLintels(Lintels(), false, niche.Width);
            return SectionType.Niche(niche.Width, niche.Height, niche.Depth, niche.Sill, niche.LintelTop ? height : 0, niche.LintelBottom ? height : 0);
        }

        /// <summary>Cài đặt lanh tô của bản vẽ đang mở (bảng Lanh tô).</summary>
        private static LintelSettings Lintels()
        {
            try
            {
                return AcApp.DocumentManager.MdiActiveDocument is Document doc ? doc.ReadOnly(tr => ComponentScheduleRenderer.ReadLintelSettings(tr, doc.Database)) : new LintelSettings();
            }
            catch (System.Exception ex)
            {
                ComponentsRuntime.Logger?.Error("Không đọc được cài đặt lanh tô — dùng mặc định.", ex);
                return new LintelSettings();
            }
        }

        private static QuickStripItem CeilingItem(string shape, SectionCeiling? ceiling, bool free)
        {
            string name = SectionCeilingKinds.Name(shape);
            bool drawn = !SectionCeilings.IsTemplate(ceiling), has = drawn && !free && SectionCeilings.Has(ceiling, shape);
            string tip = free ? "Dựng lại thành " + SectionPartNames.InText(SectionCeilingKinds.Title(shape)) : !drawn ? SectionCeilingKinds.Title(shape) : shape == SectionCeilingKinds.Flat ? "Bỏ hết, còn trần phẳng" : (has ? "Bỏ " : "Thêm ") + SectionPartNames.InText(name);
            return new QuickStripItem(shape, name, tip, shape, () => new SectionSwatch { Kind = shape }) { IsOn = has };
        }

        private static QuickStripItem Item(string id, string label, string tip, string shape, double a, double b) =>
            new QuickStripItem(id, label, tip, shape + a.ToString("0.#") + "x" + b.ToString("0.#"), () => new SectionSwatch { Kind = shape, SectionA = a, SectionB = b });
    }
}
