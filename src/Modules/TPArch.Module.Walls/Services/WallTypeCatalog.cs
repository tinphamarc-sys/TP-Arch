using System;
using System.Collections.Generic;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Views;
using TPArch.UI.Shell;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Kiểu tường cho module Cấu kiện vẽ tường trên mặt cắt / mặt đứng (<see cref="IWallTypeCatalog"/>): đúng danh sách, đúng ô hình và kiểu đang dùng của tab Kiến trúc.</summary>
    internal sealed class WallTypeCatalog : IWallTypeCatalog
    {
        public IReadOnlyList<WallType> Types => WallsRuntime.Types?.Types ?? (IReadOnlyList<WallType>)Array.Empty<WallType>();

        public string CurrentId
        {
            get => WallsRuntime.Types?.Current?.Id ?? string.Empty;
            set
            {
                if (WallsRuntime.Types != null)
                {
                    WallsRuntime.Types.CurrentId = value;
                }
            }
        }

        public IReadOnlyList<QuickStripItem> Strip() => TypeStrips.LoadWalls().Items;

        public void OpenTable(string selectId, string resume)
        {
            if (WallsRuntime.Types != null)
            {
                WallsRuntime.Types.PendingSelect = selectId ?? string.Empty;
            }

            CommandResume.Send(WallCommandNames.Types, resume);
        }
    }
}
