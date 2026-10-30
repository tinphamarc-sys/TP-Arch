using System.Collections.Generic;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Shortcuts;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Chú thích rê chuột của nút lệnh tường: "Tên lệnh · gõ tắt" theo bảng ⌨ Phím tắt đang dùng (AGENTS.md mục 21). View bind <c>Tips[TPA_…]</c>; đổi gõ tắt → module
    /// gán bộ mới.
    /// </summary>
    internal static class WallCommandTips
    {
        private static readonly (string Command, string Name)[] Names =
        {
            (WallCommandNames.Fillet, "Bo tường"),
            (WallCommandNames.Chamfer, "Vát tường"),
            (WallCommandNames.TrimCad, "Cắt tường"),
            (WallCommandNames.Extend, "Kéo dài tường"),
            (WallCommandNames.Offset, "Offset tường"),
            (WallCommandNames.Copy, "Chép tường"),
            (WallCommandNames.Array, "Mảng tường"),
            (WallCommandNames.Split, "Tách tường"),
            (WallCommandNames.Merge, "Gộp tường"),
            (WallCommandNames.Explode, "Tách rời tường"),
            (WallCommandNames.Trim, "Trim giao"),
            (WallCommandNames.Delete, "Xóa tường"),
        };

        public static IReadOnlyDictionary<string, string> Build()
        {
            ShortcutSet set = ToolShortcuts.Current;
            var tips = new Dictionary<string, string>();
            foreach ((string command, string name) in Names)
            {
                tips[command] = ShortcutRules.Tooltip(set, command, name);
            }

            return tips;
        }
    }
}
