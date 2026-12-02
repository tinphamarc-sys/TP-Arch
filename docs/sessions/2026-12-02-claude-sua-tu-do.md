# 02/12 — Claude — Sửa tự do: tool không hoàn tác thao tác của người dùng

Người dùng gửi 2 ảnh + yêu cầu: (1) bấm ⟳ xong block động bị biến thành block thường — ⟳ không được tác động đối tượng khác; (2) lớp vữa sửa thành 1 nét liền; (3) từ giờ mọi đối tượng tool vẽ người dùng sửa tự do,
tool không chặn / tự undo, nhận lại (tường xô lệch = tường tự do, tường kéo song song = kiểu mới tự đặt tên); rà soát các công cụ tương tự. "Không cần bạn test trong cad."

Tìm gốc (1): đọc bản sao `ABC_MB_T1_XREF.dwg` bằng accoreconsole → cột trong file là `DA_COT_COT_…` (cột tool) → `ColumnRenderer.Update` so `BlockTableRecord` (*U của block động) với block tiết diện, khác → gán
lại. Suy từ code + file, chưa tái hiện đúng thao tác của người dùng. Kèm: hàm dọn block đếm sót bản chèn đã kéo của block động.

Làm: xem HANDOFF + spec wall-loose "Sửa tự do". Cũng đính chính giải thích sai về block bọc xref (X5).

Kiểm: test Core 1787 (+18: WallRegionFreeTests 16, WallFinishRegionsTests sửa theo nét liền), build 2021 + 2025. Soát bằng `cad-api-reviewer` (đọc tĩnh): 20 mục, đã sửa 18; còn chữ đường cắt sai vẫn trả về (mục 19)
và đồng bộ tường lúc REFEDIT giữ như cũ (chủ ý có từ trước). CHƯA thử trong AutoCAD (theo lời người dùng) — F 1291–1304.
