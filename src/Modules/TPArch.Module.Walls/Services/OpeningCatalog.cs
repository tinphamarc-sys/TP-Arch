using System;
using System.Collections.Generic;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Views;
using TPArch.UI.Shell;

namespace TPArch.Module.Walls.Services
{
    /// <summary>Kiểu cửa, bộ số hốc cho module Cấu kiện vẽ trên mặt cắt / mặt đứng (<see cref="IOpeningCatalog"/>): đúng danh sách, đúng ô hình và kiểu đang dùng của tab Kiến trúc.</summary>
    internal sealed class OpeningCatalog : IOpeningCatalog
    {
        public IReadOnlyList<DoorType> Types => WallsRuntime.DoorTypes?.Types ?? (IReadOnlyList<DoorType>)Array.Empty<DoorType>();

        public string CurrentId
        {
            get => WallsRuntime.DoorTypes?.Current?.Id ?? string.Empty;
            set
            {
                if (WallsRuntime.DoorTypes != null)
                {
                    WallsRuntime.DoorTypes.CurrentId = value;
                }
            }
        }

        public WallNiche Niche
        {
            get => NicheTemplate.Load();
            set => NicheTemplate.Save(value);
        }

        public IReadOnlyList<QuickStripItem> Strip(string selectedId) => TypeStrips.LoadDoors(selectedId).Items;

        public void Used(string typeId) => WallsRuntime.TouchDoorType(typeId);

        public void OpenTable(string selectId, string resume)
        {
            if (WallsRuntime.DoorTypes != null)
            {
                WallsRuntime.DoorTypes.PendingSelect = selectId ?? string.Empty;
            }

            CommandResume.Send(WallCommandNames.DoorTypes, resume);
        }
    }
}
