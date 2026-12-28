using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Abstractions;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.ViewModels;
using TPArch.UI.Controls;
using TPArch.UI.QuickPanel;
using TPArch.UI.Shell;

namespace TPArch.Module.Walls.Views
{
    /// <summary>
    /// Ô hình các kiểu tường T110, T220… và mã cửa D1, S1… hay dùng cho bảng nhỏ vẽ trên mặt cắt / mặt đứng (<see cref="QuickStrip"/>, spec docs/specs/ui/draw-any-view.md).
    /// </summary>
    internal static class TypeStrips
    {
        private const int Count = 8;

        internal static IReadOnlyList<QuickStripItem> Walls()
        {
            IReadOnlyList<WallType> types = WallsRuntime.Types?.Types ?? Array.Empty<WallType>();
            List<MaterialDefinition> materials = WallsRuntime.Settings.GetCurrent().Materials;
            return RecentList.PickInOrder(types, WallsRuntime.WallRecent(), t => t.Id, Count).Select(t =>
            {
                var item = new WallTypeItem(t, materials);
                return new QuickStripItem(item.Id, item.Code, item.Code + " · " + item.Detail, item.Signature, () => new WallTypeSwatch
                {
                    CoreThickness = item.CoreThickness,
                    LeftCoat = item.LeftCoat,
                    RightCoat = item.RightCoat,
                    LeftOuter = item.LeftOuter,
                    RightOuter = item.RightOuter,
                    Hatch = item.Hatch,
                    Pattern = item.Pattern,
                });
            }).ToList();
        }

        /// <param name="first">Kiểu phải có mặt (cửa đang chọn trên bản vẽ); rỗng = chỉ theo hay dùng.</param>
        internal static IReadOnlyList<QuickStripItem> Doors(string first)
        {
            IReadOnlyList<DoorType> types = WallsRuntime.DoorTypes?.Types ?? Array.Empty<DoorType>();
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            return RecentList.PickInOrder(types, first.Length > 0 ? new[] { first }.Concat(WallsRuntime.DoorRecent()).ToList() : WallsRuntime.DoorRecent(), t => t.Id, Count).Select(t =>
            {
                var item = new DoorTypeItem(t, settings);
                return new QuickStripItem(item.Id, item.Code, item.Code + " · " + item.Detail, item.Symbol, () => new DoorTypeSwatch { Template = item.Template, Symbol = item.Symbol });
            }).ToList();
        }
    }
}
