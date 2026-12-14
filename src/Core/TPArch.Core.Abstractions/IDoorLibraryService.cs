using System.Collections.Generic;
using TPArch.Core.Walls;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Một mẫu trong thư viện cửa TP_Doors (spec walls/door-folder-library.md): mẫu rời một mặt (mb / md / mc) hoặc Bộ cửa (bo) — tên, nhóm, cỡ, hình demo.
    /// </summary>
    public sealed class DoorLibraryEntry
    {
        public DoorLibraryEntry(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }

        /// <summary>Phần: mb / md / mc / bo (<c>DoorLibrarySection</c>).</summary>
        public string Section { get; set; } = string.Empty;

        public string Group { get; set; } = string.Empty;

        /// <summary>Đường dẫn file .dwg của mẫu (khóa duy nhất).</summary>
        public string Path { get; set; } = string.Empty;

        /// <summary>Cỡ hiển thị, vd. "900 × 2200".</summary>
        public string Size { get; set; } = string.Empty;

        public DoorSample? Plan { get; set; }

        public DoorSample? Elevation { get; set; }

        public DoorSample? Cut { get; set; }

        public string Note { get; set; } = string.Empty;

        /// <summary>Hình demo của ô: mặt đứng → mặt bằng → mặt cắt (mẫu có gì hiện nấy).</summary>
        public DoorSample? Preview => Elevation ?? Plan ?? Cut;

        /// <summary>Không có hình demo (model cũ vẽ theo tham số / block) — ô hiện icon cửa.</summary>
        public bool NoPreview => Preview is null;

        /// <summary>Chú thích rê chuột: tên · nhóm · cỡ (+ ghi chú).</summary>
        public string Tip => Name + (Group.Length > 0 ? " · " + Group : string.Empty) + (Size.Length > 0 ? " · " + Size : string.Empty)
            + (Note.Length > 0 ? "\n" + Note : string.Empty);

        public override string ToString() => Name;

        /// <summary>Cùng mã + tên = cùng mục (mini panel so danh sách mới với danh sách đang hiện, giống thì giữ — khỏi dựng lại ô chọn mỗi lần bấm cửa).</summary>
        public override bool Equals(object? obj) => obj is DoorLibraryEntry other && other.Id == Id && other.Name == Name && other.Path == Path;

        public override int GetHashCode() => ((Id?.GetHashCode() ?? 0) * 397) ^ (Name?.GetHashCode() ?? 0);
    }

    /// <summary>
    /// Thư viện cửa TP_Doors (spec walls/door-folder-library.md) — module Tường cung cấp; mini panel cửa (cửa tool vẽ + cửa nền đối tác) dùng chung.
    /// Chỉ đọc / ghi thư mục thư viện, không đụng bản vẽ.
    /// </summary>
    public interface IDoorLibraryService
    {
        /// <summary>Các Bộ cửa có ít nhất một mặt mẫu, theo nhóm rồi tên.</summary>
        IReadOnlyList<DoorLibraryEntry> SampleModels();

        /// <summary>Mọi mẫu dùng được của một phần (mb / md / mc / bo), theo nhóm rồi tên.</summary>
        IReadOnlyList<DoorLibraryEntry> Items(string section);

        /// <summary>Các nhóm của một phần (kể cả nhóm trống).</summary>
        IReadOnlyList<string> Groups(string section);

        /// <summary>Chi tiết vẽ (mẫu 3 mặt + vị trí trong tường) của một Bộ cửa (bản chép); không có → null.</summary>
        OpeningStyle? StyleOf(string modelId);

        /// <summary>Nhóm hợp loại cửa cho Bộ cửa mới.</summary>
        string DefaultGroup(bool window);

        /// <summary>Lưu mẫu 3 mặt của một cửa thành Bộ cửa mới trong <paramref name="group"/> (rỗng = theo loại; tên trùng → "Tên (2)"); trả tên đã lưu.</summary>
        string Save(string name, string group, OpeningStyle style, double width, double height, double sill, bool window);
    }
}
