# 02/12 — Claude — X5: triển khai trên file tổng đọc xuyên xref

Người dùng: "làm tiếp kế hoạch" → chặng tiếp theo của spec xref-normalize là X5 (đã có trong "AI đề xuất", duyệt cùng spec) → làm, không hỏi thêm.

Làm (đi qua đường cũ của triển khai phòng — block nhóm B4 / nền đối tác — chỉ thêm phần đọc xref):
- Cad `Interop/XrefModels` + Core `XrefModelRules`: đọc tường / cột / dầm / sàn trong các xref đã tải (database xref, chỉ đọc), đổi toạ độ theo bản chèn, tầng theo xref đã nhớ;
  nối vào `RoomDeployRenderer.ReadWorldWalls`, `SectionRenderer.ReadSolids` (mặt cắt / 3D / triển khai), `RoomRenderer.FaceLines` / `AllWalls` (dò phòng).
- Core `RoomDeployInput.Xrefs` + nhóm `GroupBlockGroups.Xref`: mặt bằng phòng = bản chèn xref cắt theo đường bao, đồ nội thất file tổng vẫn chèn; block bọc `TK_XREF_`.
- Dò phòng: mặt cột tool trong xref + `RoomRules.CloseGaps` (khe ≤ 1200 giữa mặt tường thẳng hàng, gộp thành một đoạn).
- Bấm bản chèn xref trên hình triển khai: không chọn xuyên vào cấu kiện.

Tìm gốc khi thử AutoCAD 2021 (file thử: bản chép ABC_HOUSE + bản KIMTON đã chuẩn hóa, gắn lệch + xoay 30°), 7 lượt:
- lượt 1: `-XATTACH` không có trong 2021 (dùng `-XREF` A);
- lượt 2: không dò được phòng — lệnh dò tạm cho thấy đọc xref ĐÚNG (71 tường) nhưng vùng không kín; xuất dữ liệu tường → test tạm + ảnh: tường đối tác dừng ở mặt cột (cột chưa
  chuẩn hóa) → khe; thêm khép khe thẳng hàng (lần đầu thêm đoạn nối rời → bộ tìm vùng không nối đoạn thẳng hàng chồng nhau → đổi sang gộp) + mặt cột xref;
- lượt 3–5: mặt bằng thiếu bản chèn (InvalidInput ở `SpatialFilter.Definition`); bọc block vẫn lỗi → xuất đường bao: hai đỉnh trùng liền kề → bỏ đỉnh trùng trong `Clip`
  (lỗi chung, cả block nhóm B4);
- lượt 6–7: bộ đủ (mặt bằng xref cắt + 4 mặt cắt + kịch bản, 6 khung), ⟳ giữ nguyên.

Test 1769 (+14: XrefModelsTests 10 ca, RoomDeployLayout 1, RoomTests 3). state.json trả lại sau thử. Chưa kiểm: F 1287–1290 (phòng cột giữa cạnh trên file thật, sửa trong
tab rồi ⟳, đồ nội thất file tổng, bấm / U trên hình xref).
