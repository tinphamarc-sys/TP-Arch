using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>Một mặt đứng nội thất của bộ triển khai phòng (TK2): tên A/B/C/D…, cạnh phòng được nhìn, hướng nhìn lúc chọn (để chọn lại khi biên đổi).</summary>
    [DataContract]
    public sealed class RoomDeployElevation
    {
        public RoomDeployElevation()
        {
            SetDefaults();
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = null!;

        /// <summary>Chỉ số cạnh biên phòng (theo <c>RoomGeometry.Analyze</c>, biên ngược kim đồng hồ).</summary>
        [DataMember(Name = "edge", Order = 2)]
        public int EdgeIndex { get; set; }

        /// <summary>Hướng nhìn (radian, toạ độ mô hình) — cạnh không còn → chọn cạnh có hướng gần nhất.</summary>
        [DataMember(Name = "look", Order = 3)]
        public double LookAngle { get; set; }

        [DataMember(Name = "enabled", Order = 4)]
        public bool Enabled { get; set; }

        public RoomDeployElevation Clone() => (RoomDeployElevation)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Name ??= string.Empty;

        private void SetDefaults()
        {
            Name = string.Empty;
            EdgeIndex = -1;
            Enabled = true;
        }
    }

    /// <summary>Cách xếp các hình trong khung triển khai.</summary>
    public static class RoomDeployLayouts
    {
        /// <summary>Mặt đứng xếp quanh mặt bằng theo hướng nhìn (A trên, B phải, C dưới, D trái).</summary>
        public const string Around = "around";

        /// <summary>Mặt bằng rồi các mặt đứng thành một hàng ngang.</summary>
        public const string Row = "row";

        public static string Normalize(string? value) => value == Row ? Row : Around;
    }

    /// <summary>
    /// Bộ triển khai phòng (TK2, ADR-0015, spec docs/specs/project/room-deploy.md): một khung <c>TPA_TK_PHONG_…</c> chứa mặt bằng phòng, các mặt bằng theo
    /// kịch bản (TK4) và các mặt đứng nội thất — mọi hình sinh lại từ mô hình chung (phòng, tường, cửa, cột, dầm, sàn) mỗi lần ⟳.
    /// </summary>
    [DataContract]
    public sealed class RoomDeploy
    {
        public const double DefaultScale = 50;

        public RoomDeploy()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        [DataMember(Name = "roomId", Order = 2)]
        public string RoomId { get; set; } = null!;

        /// <summary>Tên riêng của bộ; rỗng = theo số + tên phòng.</summary>
        [DataMember(Name = "title", Order = 3)]
        public string Title { get; set; } = null!;

        /// <summary>Tỷ lệ (chữ / dim theo tỷ lệ này); hình vẽ đúng kích thước thật.</summary>
        [DataMember(Name = "scale", Order = 4)]
        public double Scale { get; set; }

        [DataMember(Name = "layout", Order = 5)]
        public string Layout { get; set; } = null!;

        /// <summary>Khoảng cách giữa các hình (mm thật); 0 = tự (6 × cao chữ).</summary>
        [DataMember(Name = "gap", Order = 6)]
        public double Gap { get; set; }

        [DataMember(Name = "elevations", Order = 7)]
        public List<RoomDeployElevation> Elevations { get; set; } = null!;

        [DataMember(Name = "showDims", Order = 8)]
        public bool ShowDims { get; set; }

        [DataMember(Name = "showLevels", Order = 9)]
        public bool ShowLevels { get; set; }

        [DataMember(Name = "showTitles", Order = 10)]
        public bool ShowTitles { get; set; }

        [DataMember(Name = "showOpeningCodes", Order = 11)]
        public bool ShowOpeningCodes { get; set; }

        /// <summary>Kịch bản bản vẽ (TK4) — mỗi kịch bản thêm một mặt bằng phòng.</summary>
        [DataMember(Name = "planTemplates", Order = 12)]
        public List<string> PlanTemplateIds { get; set; } = null!;

        /// <summary>Handle khung bản vẽ tạo kèm (0 = không có).</summary>
        [DataMember(Name = "sheetHandle", Order = 13)]
        public long SheetHandle { get; set; }

        /// <summary>Tên mẫu triển khai đã dùng (TK5) — chỉ để hiện lại trên bảng.</summary>
        [DataMember(Name = "preset", Order = 14)]
        public string Preset { get; set; } = null!;

        public RoomDeploy Clone()
        {
            var copy = (RoomDeploy)MemberwiseClone();
            copy.Elevations = Elevations.Select(e => e.Clone()).ToList();
            copy.PlanTemplateIds = PlanTemplateIds.ToList();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            RoomId ??= string.Empty;
            Title ??= string.Empty;
            Layout = RoomDeployLayouts.Normalize(Layout);
            Elevations = (Elevations ?? new List<RoomDeployElevation>()).Where(e => e != null).ToList();
            PlanTemplateIds = (PlanTemplateIds ?? new List<string>()).Where(t => !string.IsNullOrEmpty(t)).ToList();
            Preset ??= string.Empty;
            if (!(Scale > 0))
            {
                Scale = DefaultScale;
            }
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            RoomId = string.Empty;
            Title = string.Empty;
            Scale = DefaultScale;
            Layout = RoomDeployLayouts.Around;
            Gap = 0;
            Elevations = new List<RoomDeployElevation>();
            ShowDims = true;
            ShowLevels = true;
            ShowTitles = true;
            ShowOpeningCodes = true;
            PlanTemplateIds = new List<string>();
            SheetHandle = 0;
            Preset = string.Empty;
        }
    }

    public static class RoomDeployStorage
    {
        public const string DataType = "tpa.roomdeploy";

        /// <summary>Tiền tố block khung triển khai (block có tên — ADR-0011).</summary>
        public const string BlockPrefix = "TPA_TK_PHONG_";

        public static readonly EnvelopeSerializer<RoomDeploy> Serializer = new EnvelopeSerializer<RoomDeploy>(DataType, 1);

        public static bool IsDeploy(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }
}
