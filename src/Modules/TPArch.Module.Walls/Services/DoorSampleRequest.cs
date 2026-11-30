namespace TPArch.Module.Walls.Services
{
    /// <summary>Một thao tác ô mẫu trên mini panel cửa (spec walls/door-views.md): quét mẫu một mặt, bỏ mẫu một mặt, hoặc đổi vị trí trong tường.</summary>
    public sealed class DoorSampleRequest
    {
        /// <summary>Mặt cửa (<c>DoorViewKind</c>: mb / md / mc); rỗng khi chỉ đổi vị trí trong tường.</summary>
        public string View { get; set; } = string.Empty;

        /// <summary>Bỏ mẫu của mặt <see cref="View"/>.</summary>
        public bool Clear { get; set; }

        /// <summary>Xoay / lật mẫu đang có của mặt <see cref="View"/> (<c>DoorSampleTransform</c>); null = không.</summary>
        public string? Transform { get; set; }

        /// <summary>Mẫu thư viện chọn trên panel (id model) — thay mọi mặt mẫu + vị trí trong tường; null = không.</summary>
        public string? LibraryModelId { get; set; }

        /// <summary>Vị trí trong tường mới (<c>DoorDepthPlacement</c>); null = giữ.</summary>
        public string? Placement { get; set; }
    }
}
