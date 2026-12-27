using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Palette;
using TPArch.Core.Settings;
using TPArch.Module.Interior.Services;
using TPArch.UI.Controls;
using TPArch.UI.Shell;
using TPArch.UI.State;

namespace TPArch.Module.Interior.Views
{
    /// <summary>
    /// Hàng "vẽ ngay" dưới nhóm Phòng, đồ đạc của tab Nội thất (spec docs/specs/ui/picture-tabs.md): món hay dùng; bấm = đặt món đó, đang đặt đồ thì chỉ đổi món. Chưa dùng món nào → mỗi
    /// phòng một hai món thông dụng.
    /// </summary>
    internal static class FurnitureStrip
    {
        private const int Count = 8;

        private static readonly string[] Starters = new[] { "bed2", "wardrobe", "sofa3", "dining6", "kitchen", "desk", "toilet", "basin" }
            .Select(kind => FurnitureSource.Builtin + ":" + kind).ToArray();

        public static QuickStrip Create(ICommandSender commands)
        {
            var strip = new QuickStrip(InteriorCommandNames.FurniturePlace, Load, id =>
            {
                if (!(InteriorRuntime.FurniturePanel?.UseChoice(id) ?? false) && Choices(id).FirstOrDefault(c => c.Id == id) is FurnitureChoice choice)
                {
                    InteriorRuntime.CurrentFurniture = choice.Clone();
                    commands.Send(InteriorCommandNames.FurniturePlace);
                }
            });
            DrawViewState.Changed += (sender, args) => strip.Reload(); // mặt cắt / mặt đứng: ô hình nhìn từ trước
            return strip;
        }

        private static (IReadOnlyList<QuickStripItem>, string) Load()
        {
            FurnitureView view = DrawViews.IsPlan(DrawViewState.Current) ? FurnitureView.Plan : FurnitureView.Front;
            List<string> recent = InteriorRuntime.RecentFurniture.Concat(Starters).Distinct(StringComparer.OrdinalIgnoreCase).Take(Count).ToList();
            List<QuickStripItem> items = RecentList.PickInOrder(Choices(recent.ToArray()), recent, c => c.Id, Count).Select(c => new QuickStripItem(
                c.Id, c.Label, c.Name + (c.Width > 0 ? " · " + c.SizeText : string.Empty), c.Width + "x" + c.Depth + "x" + c.Height + view + (c.Model is null ? string.Empty : "m"), () => new FurnitureSwatch
                {
                    View = view,
                    Kind = c.IsBuiltin ? c.Key : string.Empty,
                    ItemWidth = c.Width,
                    ItemDepth = c.Depth,
                    ItemHeight = c.Height,
                    Model = c.Model,
                })).ToList();
            return (items, InteriorRuntime.CurrentFurniture?.Id ?? string.Empty);
        }

        /// <summary>Danh mục để tìm các món này: chỉ món dựng sẵn thì không đọc thư mục thư viện (Google Drive chậm — AGENTS.md mục 33).</summary>
        private static List<FurnitureChoice> Choices(params string[] ids) =>
            ids.All(id => id.StartsWith(FurnitureSource.Builtin + ":", StringComparison.Ordinal))
                ? FurnitureRules.Catalog.Select(FurnitureChoice.Of).ToList()
                : FurnitureDisk.Choices();
    }
}
