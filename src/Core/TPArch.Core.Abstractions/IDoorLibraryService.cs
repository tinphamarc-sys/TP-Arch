using System.Collections.Generic;
using TPArch.Core.Walls;

namespace TPArch.Core.Abstractions
{
    /// <summary>Một mẫu cửa trong thư viện cá nhân (có mẫu 3 mặt).</summary>
    public sealed class DoorLibraryEntry
    {
        public DoorLibraryEntry(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }

        public override string ToString() => Name;

        /// <summary>Cùng mã + tên = cùng mục (mini panel so danh sách mới với danh sách đang hiện, giống thì giữ — khỏi dựng lại ô chọn mỗi lần bấm cửa).</summary>
        public override bool Equals(object? obj) => obj is DoorLibraryEntry other && other.Id == Id && other.Name == Name;

        public override int GetHashCode() => ((Id?.GetHashCode() ?? 0) * 397) ^ (Name?.GetHashCode() ?? 0);
    }

    /// <summary>
    /// Thư viện cửa cá nhân (<c>%AppData%\TPArch\DoorLibrary</c>, spec walls/door-library.md + door-views.md "Lưu vào thư viện") — module Tường cung cấp, mini panel cửa nền đối tác
    /// (module Công trình) dùng chung. Chỉ đọc / ghi file thư viện, không đụng bản vẽ.
    /// </summary>
    public interface IDoorLibraryService
    {
        /// <summary>Các mẫu đã lưu có ít nhất một mặt mẫu (mặt bằng / mặt đứng / mặt cắt), theo tên.</summary>
        IReadOnlyList<DoorLibraryEntry> SampleModels();

        /// <summary>Chi tiết vẽ (mẫu 3 mặt + vị trí trong tường) của một mẫu đã lưu (bản chép); không có → null.</summary>
        OpeningStyle? StyleOf(string modelId);

        /// <summary>Lưu mẫu 3 mặt của một cửa thành mẫu thư viện mới (tên trùng → "Tên (2)"); trả tên đã lưu.</summary>
        string Save(string name, OpeningStyle style, double width, double height, double sill, bool window);
    }
}
