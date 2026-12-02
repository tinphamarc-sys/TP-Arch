using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Một mặt bằng xref đã / đang chuẩn hóa (spec <c>docs/specs/project/xref-normalize.md</c>), nhớ ở FILE TỔNG: tầng (câu 7), layer mẫu từng loại (câu 4, 11 — chuẩn hóa lại một
    /// chạm), lần chuẩn hóa cuối. Khóa = tên block xref (không đổi khi đối tác gửi bản mới cùng tên — câu 1).
    /// </summary>
    [DataContract]
    public sealed class XrefNormalizeEntry
    {
        public XrefNormalizeEntry()
        {
            SetDefaults();
        }

        /// <summary>Tên block xref trong file tổng.</summary>
        [DataMember(Name = "block", Order = 1)]
        public string Block { get; set; } = null!;

        /// <summary>Đường dẫn xref như lưu trong file tổng (có thể tương đối).</summary>
        [DataMember(Name = "path", Order = 2)]
        public string Path { get; set; } = null!;

        [DataMember(Name = "levelId", Order = 3)]
        public string LevelId { get; set; } = null!;

        /// <summary>Layer nét mặt tường (pick nhiều layer — câu 4).</summary>
        [DataMember(Name = "wallLayers", Order = 4)]
        public List<string> WallLayers { get; set; } = null!;

        /// <summary>Layer hatch tường (lọc khoảng rỗng, ra vùng tự do — X2).</summary>
        [DataMember(Name = "wallHatchLayers", Order = 5)]
        public List<string> WallHatchLayers { get; set; } = null!;

        /// <summary>Đã sao lưu bản gốc (câu 10 — chỉ lần đầu).</summary>
        [DataMember(Name = "backedUp", Order = 6, EmitDefaultValue = false)]
        public bool BackedUp { get; set; }

        [DataMember(Name = "last", Order = 7, EmitDefaultValue = false)]
        public string Last { get; set; } = null!;

        /// <summary>Sửa cửa làm trên file tổng, chờ ghi vào file xref (nút Cập nhật xref — <see cref="XrefDoorEdits"/>).</summary>
        [DataMember(Name = "doorEdits", Order = 8, EmitDefaultValue = false)]
        public List<XrefDoorEdit> DoorEdits { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Block ??= string.Empty;
            Path ??= string.Empty;
            LevelId ??= string.Empty;
            WallLayers ??= new List<string>();
            WallHatchLayers ??= new List<string>();
            Last ??= string.Empty;
            DoorEdits ??= new List<XrefDoorEdit>();
            DoorEdits.RemoveAll(e => e is null);
        }

        private void SetDefaults()
        {
            Block = string.Empty;
            Path = string.Empty;
            LevelId = string.Empty;
            WallLayers = new List<string>();
            WallHatchLayers = new List<string>();
            Last = string.Empty;
            DoorEdits = new List<XrefDoorEdit>();
        }
    }

    /// <summary>Mọi xref đã chuẩn hóa của file tổng (NOD <see cref="XrefNormalize.Key"/>).</summary>
    [DataContract]
    public sealed class XrefNormalizeSettings
    {
        public XrefNormalizeSettings()
        {
            Entries = new List<XrefNormalizeEntry>();
            Doors = new List<XrefDoorMap>();
        }

        [DataMember(Name = "entries", Order = 1)]
        public List<XrefNormalizeEntry> Entries { get; set; }

        /// <summary>Mẫu block cửa → loại / cao / bậu + kiểu theo bề rộng (X3, câu 6) — CHUNG mọi xref của file tổng (mã cửa chung dự án). Chép sang tab xref, Xong chép về.</summary>
        [DataMember(Name = "doors", Order = 2, EmitDefaultValue = false)]
        public List<XrefDoorMap> Doors { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Entries ??= new List<XrefNormalizeEntry>();
            Doors ??= new List<XrefDoorMap>();
            Doors.RemoveAll(d => d is null);
        }
    }

    /// <summary>Luật chuẩn hóa xref (thuần): nơi sao lưu, dữ liệu bản vẽ chép sang / chép về, tìm / ghi mục theo tên block.</summary>
    public static class XrefNormalize
    {
        public const string Key = "TPA_XREF_NORMALIZE";

        public const string DataType = "tpa.xrefnormalize";

        public static readonly EnvelopeSerializer<XrefNormalizeSettings> Serializer = new EnvelopeSerializer<XrefNormalizeSettings>(DataType, 1);

        /// <summary>
        /// Dữ liệu cấp bản vẽ chép từ file tổng sang file xref khi mở tab (câu 3): ⚙ Tiêu chuẩn, khung công trình (tầng, cao độ, lưới chung, mã dự án), các bộ kiểu cấu kiện —
        /// để lệnh tool trong tab xref vẽ đúng chuẩn của dự án.
        /// </summary>
        public static readonly IReadOnlyList<string> CopiedKeys = new[]
        {
            "TPA_SETTINGS", "TPA_PROJECT", "TPA_WALLTYPES", "TPA_DOORTYPES", "TPA_COLUMNTYPES", "TPA_BEAMTYPES", "TPA_SLABTYPES",
        };

        /// <summary>Chép NGƯỢC về file tổng khi bấm Xong: bộ kiểu (kiểu T&lt;dày&gt;, kiểu cửa tạo trong tab — mã cửa chung dự án, câu 6). Tab bắt đầu bằng bản chép của file tổng nên là tập lớn hơn.</summary>
        public static readonly IReadOnlyList<string> ReturnedKeys = new[] { "TPA_WALLTYPES", "TPA_DOORTYPES", "TPA_COLUMNTYPES" };

        /// <summary>Thư mục sao lưu bản gốc trong thư mục cá nhân (câu 10): <c>&lt;Documents&gt;\TPArch\Ban goc xref</c>.</summary>
        public static string BackupFolder(string documents) => System.IO.Path.Combine(documents ?? string.Empty, "TPArch", "Ban goc xref");

        /// <summary>Tên bản sao lưu: <c>&lt;tên file&gt;_yyyy-MM-dd_HHmm.dwg</c>.</summary>
        public static string BackupName(string xrefPath, DateTime at) =>
            System.IO.Path.GetFileNameWithoutExtension(Native(xrefPath ?? "xref")) + "_" + at.ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture) + ".dwg";

        /// <summary>
        /// Dấu ngăn thư mục của đường dẫn lưu trong DWG (kiểu Windows <c>\</c>) → dấu của hệ đang chạy: AutoCAD là Windows (không đổi gì), test Core trên GitHub chạy Linux.
        /// </summary>
        private static string Native(string path) =>
            path.Replace('\\', System.IO.Path.DirectorySeparatorChar).Replace('/', System.IO.Path.DirectorySeparatorChar);

        /// <summary>
        /// Đường dẫn thật của xref: tuyệt đối giữ nguyên; tương đối (".\a.dwg", "..\x\a.dwg", "a.dwg") tính từ thư mục file tổng. Rỗng → rỗng.
        /// </summary>
        public static string Resolve(string? stored, string? hostPath)
        {
            string path = (stored ?? string.Empty).Trim();
            if (path.Length == 0)
            {
                return string.Empty;
            }

            bool drive = path.Length > 1 && path[1] == ':'; // "D:\…" — Linux không coi là đường dẫn tuyệt đối
            if (drive || (System.IO.Path.IsPathRooted(path) && !path.StartsWith(".", StringComparison.Ordinal)))
            {
                return path;
            }

            string folder = System.IO.Path.GetDirectoryName(hostPath ?? string.Empty) ?? string.Empty;
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, Native(path)));
        }

        public static XrefNormalizeEntry? Find(XrefNormalizeSettings? settings, string? block) =>
            settings?.Entries.FirstOrDefault(e => string.Equals(e.Block, block, StringComparison.OrdinalIgnoreCase));

        /// <summary>Mục của <paramref name="block"/> (tạo nếu chưa có).</summary>
        public static XrefNormalizeEntry Ensure(XrefNormalizeSettings settings, string block, string path)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            XrefNormalizeEntry? entry = Find(settings, block);
            if (entry is null)
            {
                entry = new XrefNormalizeEntry { Block = block ?? string.Empty };
                settings.Entries.Add(entry);
            }

            entry.Path = path ?? string.Empty;
            return entry;
        }

        /// <summary>Thêm layer chưa có (không phân biệt hoa thường), giữ thứ tự pick.</summary>
        public static bool AddLayer(List<string> layers, string? layer)
        {
            if (layers is null || string.IsNullOrWhiteSpace(layer) || layers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            layers.Add(layer!);
            return true;
        }
    }
}
