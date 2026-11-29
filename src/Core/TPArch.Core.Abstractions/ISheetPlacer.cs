using System.Collections.Generic;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Tạo khung bản vẽ trên Model từ module khác (R5a: kịch bản bản vẽ "đặt sẵn vào khung"). Module Bộ bản vẽ cung cấp; module dùng
    /// lấy lúc chạy lệnh qua <see cref="ITpaHost.GetService{T}"/> (Bộ bản vẽ nạp sau Công trình). Gọi trong lệnh, NGOÀI transaction
    /// đang mở: khung được tạo + cả bộ đánh số lại trong transaction riêng của bản vẽ đang mở.
    /// </summary>
    public interface ISheetPlacer
    {
        /// <summary>Tạo khung tại góc trái dưới (<paramref name="originX"/>, <paramref name="originY"/>) — trả handle khung (0 = lỗi).</summary>
        long CreateSheet(string name, string group, string paper, bool landscape, double scale, double originX, double originY);

        /// <summary>
        /// Đổi khổ / hướng / tỷ lệ / góc trái dưới của khung có sẵn (B6b — khung theo hình bên trong); giống hệt → không làm gì. Trả true nếu có đổi. Gọi trong lệnh, NGOÀI
        /// transaction.
        /// </summary>
        bool UpdateSheet(long handle, string paper, bool landscape, double scale, double originX, double originY);
    }

    /// <summary>Thông tin hình bên trong một khung bản vẽ (mini panel khung tên — B6).</summary>
    public sealed class SheetContentInfo
    {
        /// <summary>"Mặt bằng phòng P1"… — dòng ngữ cảnh của mini panel.</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>Hình đang tự chọn khổ / tỷ lệ (không có giá trị riêng).</summary>
        public bool Auto { get; set; }

        /// <summary>Có ô "Tự" (hình có cách tự chọn).</summary>
        public bool CanAuto { get; set; }

        /// <summary>Tỷ lệ của hình (vd. tỷ lệ tầng của mặt bằng) — bảng nhỏ hiện số này thay tỷ lệ ghi trên khung; 0 = theo khung.</summary>
        public double Scale { get; set; }

        /// <summary>Dòng nhắc vàng dưới các ô (vd. "Hình không vừa A3 ở 1:50 — cần A2 hoặc 1:75"); rỗng = không nhắc.</summary>
        public string Hint { get; set; } = string.Empty;

        /// <summary>Hình có "tỷ lệ hình" riêng khác tỷ lệ khung (R3b — phóng như trích đoạn): hiện ô Tỷ lệ hình.</summary>
        public bool CanViewScale { get; set; }

        /// <summary>Tỷ lệ hình đang đặt (mẫu số; 0 = theo khung).</summary>
        public double ViewScale { get; set; }

        /// <summary>
        /// Mã hình chính của khung (cùng dạng <see cref="ISheetContent.BorderView"/>) — khung không còn viền để bấm (ẩn nét đứt, xóa viền) thì panel khung hiện luôn phần riêng hình
        /// của mã này; rỗng = không có.
        /// </summary>
        public string View { get; set; } = string.Empty;

        /// <summary>Nút ẩn / hiện riêng của hình (R3 — vd. tag phòng, cos trên mặt bằng phòng); rỗng = không có.</summary>
        public List<SheetContentToggle> Toggles { get; } = new List<SheetContentToggle>();
    }

    /// <summary>Một nút mắt trên mini panel khung (phần của hình ẩn / hiện).</summary>
    public sealed class SheetContentToggle
    {
        public SheetContentToggle(string id, string label, bool on)
        {
            Id = id;
            Label = label;
            On = on;
        }

        public string Id { get; }

        /// <summary>Nhãn ngắn ("Tag phòng", "Cos").</summary>
        public string Label { get; }

        /// <summary>Đang hiện.</summary>
        public bool On { get; }
    }

    /// <summary>Kết quả <see cref="ISheetContent.Apply"/> khi khung là của module.</summary>
    public sealed class SheetContentResult
    {
        /// <summary>Câu báo ngắn (hình → khổ / tỷ lệ thật) hoặc lý do chưa làm được.</summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>Chưa làm được / có cảnh báo → thông báo vàng thay vì xong.</summary>
        public bool Warning { get; set; }
    }

    /// <summary>
    /// Module sở hữu hình trong khung bản vẽ (bộ triển khai phòng…) — module Bộ bản vẽ hỏi khi người dùng đổi khổ / tỷ lệ ở mini panel khung tên (B6b): hình vẽ lại theo tỷ lệ
    /// mới, khung đổi theo. Gọi trong lệnh, NGOÀI transaction.
    /// </summary>
    public interface ISheetContent
    {
        /// <summary>Khung <paramref name="sheetHandle"/> chứa hình của module → thông tin; không phải → null.</summary>
        SheetContentInfo? Describe(long sheetHandle);

        /// <summary>
        /// Đổi khổ / hướng / tỷ lệ hình trong khung (<paramref name="auto"/> = về tự chọn), vẽ lại hình, cập nhật khung (qua <see cref="ISheetPlacer.UpdateSheet"/>).
        /// null = không phải khung của module (bên gọi tự đổi khung).
        /// </summary>
        SheetContentResult? Apply(long sheetHandle, string paper, bool landscape, double scale, bool auto);

        /// <summary>
        /// Đối tượng <paramref name="entityHandle"/> là viền của một hình của module (viền trích đoạn mặt bằng triển khai — 24/11) → bấm chọn nó cũng mở mini panel khổ / tỷ lệ
        /// của khung bản vẽ chứa hình. Gọi NGOÀI lệnh khi vùng chọn đổi — chỉ đọc, nhẹ.
        /// </summary>
        bool IsViewBorder(long entityHandle);

        /// <summary>
        /// Mã hình của viền <paramref name="entityHandle"/> (chuỗi do module sở hữu đặt — gồm cả bộ + hình, vd. "&lt;mã bộ&gt;|A"; bên gọi chỉ so / chuyển lại); không phải viền → rỗng. Bấm viền mở panel VIỀN của đúng hình đó (26/11 — kể cả khi cả bộ chung một
        /// khung). Chỉ đọc, nhẹ.
        /// </summary>
        string BorderView(long entityHandle);

        /// <summary>Panel VIỀN của hình <paramref name="view"/> trong khung: tỷ lệ hình + nút mắt riêng hình. null = không phải của module / hình không có gì riêng.</summary>
        SheetContentInfo? DescribeView(long sheetHandle, string view);

        /// <summary>Ẩn / hiện phần <paramref name="id"/> của hình <paramref name="view"/> (nút mắt — <see cref="SheetContentInfo.Toggles"/>), vẽ lại hình. null = không phải khung của
        /// module. Gọi trong lệnh, NGOÀI transaction.</summary>
        SheetContentResult? Toggle(long sheetHandle, string view, string id, bool on);

        /// <summary>Đặt tỷ lệ hình <paramref name="view"/> (R3b — phóng như trích đoạn; 0 = theo khung), vẽ lại hình. null = không phải khung của module. Gọi trong lệnh, NGOÀI
        /// transaction.</summary>
        SheetContentResult? SetViewScale(long sheetHandle, string view, double scale);

        /// <summary>
        /// Các khung CÙNG HÀNG với khung <paramref name="sheetHandle"/> (kể cả nó) — vd. mọi khung của một bộ triển khai phòng. Đổi khổ / tỷ lệ một khung → module Bộ bản vẽ xếp
        /// lại hàng này thẳng đáy, cách đều (người dùng chốt 27/11). Rỗng = không có hàng. Chỉ đọc (gọi được trong lệnh, ngoài transaction).
        /// </summary>
        IReadOnlyList<long> Row(long sheetHandle);

        /// <summary>Hình trong khung <paramref name="sheetHandle"/> do module này dời được (sắp xếp khung — 27/11): true = bên gọi để module dời qua <see cref="MoveContent"/>.</summary>
        bool CanMoveContent(long sheetHandle);

        /// <summary>
        /// Dời hình của các khung (khung, độ dời X, Y — đơn vị bản vẽ) cùng khung: module dời đúng nét của hình, ghi chỗ mới vào dữ liệu (ghim hình) và đặt lại khung theo. Trả
        /// handle các đối tượng đã dời (bên gọi không dời lại). Gọi trong lệnh, NGOÀI transaction, SAU khi đã dời khung.
        /// </summary>
        IReadOnlyCollection<long> MoveContent(IReadOnlyList<(long Sheet, double Dx, double Dy)> moves);
    }
}
