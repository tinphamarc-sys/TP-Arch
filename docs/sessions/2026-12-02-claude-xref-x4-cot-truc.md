# 02/12 — Claude — chuẩn hóa xref X4: cột + trục

Người dùng: "làm tiếp kế hoạch" → chặng X4 của spec xref-normalize (đã duyệt 30/11, câu 4 + 8). Làm tiếp trên nhánh `claude/xref-luoi-1mm` (PR #64 chưa merge — cột / trục dùng lưới
1 mm của lượt 3).

Khảo sát file mẫu: cột = 10 polyline kín (layer "Start Net Cot") + 10 hatch trong MỘT block `CL-C.T4`; trục = 7 polyline layer "…A.GRID" (trục A XIÊN 107690 → 108112, trục 4 lệch
…,142) + 9 bóng `DPG_KI HIEU TRUC` (thuộc tính tên).

Làm: Core `Components/XrefColumns` (chữ nhật / tròn → cột, tiết diện số nguyên, mặt đúng lưới, kiểu theo tiết diện xoay 90° vẫn nhận, hatch trong cột), `Grids/XrefGrid`
(Snap lưới 1 mm, ReachLoneAxes, ApplyNames theo bóng, SharedAfter); `GridLayout`: nhóm trục kéo tới trục lẻ có mã trong `Crosses` (chỉ lưới xref đặt — lưới cũ không đổi;
thử thêm trục lẻ cho MỌI nhóm làm hỏng 2 test lưới cũ → bỏ). Lệnh `TPA_XREF_COLUMNS` (Cấu kiện, bấm nét trong block bằng GetNestedEntity), `TPA_XREF_GRID` (Công trình),
Xong → lưới chung file tổng; nút Cột · Trục. Test: 1738 Core (+8: XrefColumnsTests 6, XrefGridTests 2 dữ liệu thật).

AI thử AutoCAD 2021 (bản chép, Tường → Cột → Trục): 10 cột, 2 kiểu mới, block cột cũ xóa; 7 trục đủ tên từ bóng; lần đầu trục 1–5 ngắn 6000 (bóng giữa nhà — nhóm không kéo tới
trục xiên A / trục B một mình) → sửa ReachLoneAxes, thử lại đúng. Chưa kiểm: Xong → lưới chung trên file tổng (cần tab xref thật), mini panel cột / trục sau chuẩn hóa — F 1263–1269.
