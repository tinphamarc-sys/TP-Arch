# ADR-0029: Bộ triển khai phòng — tìm bộ qua block neo, đọc mô hình MỘT lần cho mọi bộ

Trạng thái: Chấp nhận (2026-12-16, người dùng duyệt kế hoạch tối ưu A–E: "làm 1 lượt xong hết a-e luôn"). Áp dụng AGENTS.md mục 33 (tốc độ là bắt buộc).

## Bối cảnh

Nhật ký 14 ngày trên máy người dùng (16/12): "Sau lệnh: xét bộ triển khai" chạy 2586 lần, p90 1 giây, chậm nhất 2,8 giây; lệnh đồng bộ 13 bộ tới 8,4 giây (riêng bước xét
1,9 giây, kể cả khi không bộ nào cần vẽ lại vẫn 1,5 giây); bấm ký hiệu trên hình triển khai 0,2–0,4 giây; Cập nhật trần 2 giây (tìm phòng 1,3 giây). Gốc: (1) mỗi lần cần danh
sách bộ là quét cả Model (`ViewReader.All`); (2) mỗi bộ tự đọc lại cả mô hình — phòng, tường, lưới, cấu kiện, đồ, xref — 13 bộ ≈ 50 lượt quét bản vẽ.

## Quyết định

1. **Tìm bộ qua định nghĩa block neo**: `ViewReader.RoomDeploys` / `RoomDeploySet` đi qua `GetBlockReferenceIds` của block neo (tên `TPA_TK_…` theo mã dự án bất kỳ — `ToolBlocks.Is`,
   hoặc chú thích neo `ViewReader.RoomDeployAnchorComment` — đối tác đổi tên block vẫn nhận), chỉ bản chèn thẳng trong Model; neo chép trùng mã như `All` (giữ handle nhỏ nhất). Mọi chỗ
   chỉ cần bộ triển khai dùng hàm này; `All` giữ cho chỗ cần các loại khác. `TPA_PERF` so hai cách, lệch → log cảnh báo.
2. **Ảnh chụp mô hình theo đời một bộ vẽ** (`ViewRenderer.CacheModel` — `Services/ModelCache.cs`): trong vòng xét / vẽ nhiều bộ (bộ theo dõi sau lệnh, lệnh đồng bộ, ⟳, Áp
   trần, `TPA_PERF`) phòng / tường / lưới / đồ / khối cấu kiện / khối theo lưới / xref đọc một lần. Phòng trả bản chép; tường trả danh sách mới (người gọi chép JSON trước khi
   đổi toạ độ). Tool tự ghi phòng giữa chừng (`FinishRunReader.SaveRoom`) → `ForgetModel`. Ngoài vòng đó mọi hàm đọc như cũ — không có bộ nhớ sống qua lệnh, không cần đồng bộ
   với sửa tay của người dùng.
3. **Lệnh đồng bộ xét trước bằng giao dịch chỉ đọc** (`doc.ReadOnly`), không bộ nào cần vẽ lại → không mở giao dịch ghi. Có nét chép chờ nhận → xét trong giao dịch ghi như cũ.
4. **`TPA_PERF`** (chỉ gõ): đo tìm bộ (quét Model ↔ block neo) và xét mọi bộ (đọc từng bộ ↔ một lần) kèm thời gian từng bước (`PerfStats`), in dòng lệnh + log.

## Hệ quả

- Đo trên bản sao file Kim Ton (12 bộ, 8254 đối tượng, cùng máy): xét 12 bộ 1060 ms → 223 ms; đồng bộ không có gì đổi 1198 → 591 ms; đồng bộ vẽ lại 6 bộ 3967 → 2759 ms.
- Hàm đọc mới của mô hình trong renderer phải đi qua `_model` (hoặc chấp nhận đọc lại) — thêm trường vào `ModelSnapshot`, KHÔNG giữ `Entity`, chỉ dữ liệu.
- Bản chèn neo nằm trong block khác / Paper space không là bộ (như `All`).
