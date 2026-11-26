using TPArch.Core.Interior;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Một thay đổi từ mini panel phòng (R4a) — áp cho MỌI phòng đang chọn bằng TPA_ROOM_QUICKEDIT (một bước UNDO).</summary>
    public sealed class RoomQuickPatch
    {
        public string? Name { get; set; }

        public string? Number { get; set; }

        public string? FloorFinish { get; set; }

        public string? WallFinish { get; set; }

        public string? CeilingFinish { get; set; }

        public double? FloorOffset { get; set; }

        public double? CeilingHeight { get; set; }

        public bool Delete { get; set; }

        /// <summary>Ẩn dòng tên / diện tích trên tag (nút mắt — mọi hình của phòng, spec room-deploy câu 23).</summary>
        public bool? HideName { get; set; }

        public bool? HideArea { get; set; }

        /// <summary>Ẩn ký hiệu cos mặt bằng dưới tag (mọi hình).</summary>
        public bool? HideLevel { get; set; }

        internal void ApplyTo(Room room, bool single)
        {
            if (Name != null && Name.Trim().Length > 0)
            {
                room.Name = Name.Trim();
            }

            if (Number != null && single)
            {
                room.Number = Number.Trim(); // nhiều phòng cùng lúc: không đổi số (tránh trùng)
            }

            room.FloorFinish = FloorFinish?.Trim() ?? room.FloorFinish;
            room.WallFinish = WallFinish?.Trim() ?? room.WallFinish;
            room.CeilingFinish = CeilingFinish?.Trim() ?? room.CeilingFinish;
            if (FloorOffset.HasValue)
            {
                room.FloorOffset = FloorOffset.Value;
            }

            if (CeilingHeight.HasValue && CeilingHeight.Value > 0)
            {
                room.CeilingHeight = CeilingHeight.Value;
            }

            if (HideName.HasValue)
            {
                room.TagHideName = HideName.Value;
            }

            if (HideArea.HasValue)
            {
                room.TagHideArea = HideArea.Value;
            }

            if (HideLevel.HasValue)
            {
                room.TagHideLevel = HideLevel.Value;
            }
        }
    }
}
