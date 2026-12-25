using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Abstractions;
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
    /// Hàng "vẽ ngay" dưới nút Tường và nút Cửa của tab Kiến trúc (spec docs/specs/ui/picture-tabs.md): kiểu tường T110, T220… và mã cửa D1, S1… hay dùng. Bấm ô = chọn kiểu đó rồi chạy
    /// Vẽ tường / Đặt cửa; đang trong lệnh đó thì chỉ đổi kiểu.
    /// </summary>
    internal static class TypeStrips
    {
        private const int Count = 8;

        public static QuickStrip Walls(ICommandSender commands)
        {
            var strip = new QuickStrip(WallCommandNames.Draw, LoadWalls, id =>
            {
                bool drawing = (WallsRuntime.Panel?.UseType(id) ?? false) || (WallsRuntime.Host?.GetService<ISectionDrawer>()?.UseType(SolidKinds.Wall, id) ?? false);
                if (!drawing && WallsRuntime.Types != null)
                {
                    WallsRuntime.Types.CurrentId = id;
                    commands.Send(WallCommandNames.Draw);
                }
            });
            if (WallsRuntime.Types != null)
            {
                WallsRuntime.Types.Changed += (sender, args) => strip.Reload();
                WallsRuntime.Types.CurrentChanged += (sender, args) => strip.Reload();
            }

            return strip;
        }

        public static QuickStrip Doors(ICommandSender commands)
        {
            var strip = new QuickStrip(WallCommandNames.OpeningAdd, () => LoadDoors(string.Empty), id =>
            {
                bool placing = (WallsRuntime.DoorPanel?.UseType(id) ?? false) || (WallsRuntime.Host?.GetService<ISectionDrawer>()?.UseType(SectionHoleKinds.Opening, id) ?? false);
                if (!placing && WallsRuntime.DoorTypes != null)
                {
                    WallsRuntime.DoorTypes.CurrentId = id;
                    commands.Send(WallCommandNames.OpeningAdd);
                }
            });
            if (WallsRuntime.DoorTypes != null)
            {
                WallsRuntime.DoorTypes.Changed += (sender, args) => strip.Reload();
                WallsRuntime.DoorTypes.CurrentChanged += (sender, args) => strip.Reload();
            }

            return strip;
        }

        internal static (IReadOnlyList<QuickStripItem> Items, string CurrentId) LoadWalls()
        {
            IReadOnlyList<WallType> types = WallsRuntime.Types?.Types ?? Array.Empty<WallType>();
            List<MaterialDefinition> materials = WallsRuntime.Settings.GetCurrent().Materials;
            List<QuickStripItem> items = RecentList.PickInOrder(types, WallsRuntime.WallRecent(), t => t.Id, Count).Select(t =>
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
            return (items, WallsRuntime.Types?.Current?.Id ?? string.Empty);
        }

        /// <param name="first">Kiểu phải có mặt (cửa đang chọn trên bản vẽ); rỗng = chỉ theo hay dùng.</param>
        internal static (IReadOnlyList<QuickStripItem> Items, string CurrentId) LoadDoors(string first)
        {
            IReadOnlyList<DoorType> types = WallsRuntime.DoorTypes?.Types ?? Array.Empty<DoorType>();
            ProjectSettings settings = WallsRuntime.Settings.GetCurrent();
            List<QuickStripItem> items = RecentList.PickInOrder(types, first.Length > 0 ? new[] { first }.Concat(WallsRuntime.DoorRecent()).ToList() : WallsRuntime.DoorRecent(), t => t.Id, Count).Select(t =>
            {
                var item = new DoorTypeItem(t, settings);
                return new QuickStripItem(item.Id, item.Code, item.Code + " · " + item.Detail, item.Symbol, () => new DoorTypeSwatch { Template = item.Template, Symbol = item.Symbol });
            }).ToList();
            return (items, WallsRuntime.DoorTypes?.Current?.Id ?? string.Empty);
        }
    }
}
