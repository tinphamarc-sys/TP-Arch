# 2026-12-09 — Claude Code (Opus 5.5) — V8b ký hiệu cửa (Tag cửa) + ô Rộng

Nhánh / PR: `claude/tag-cua` (xếp chồng trên `claude/cua-dinh-ma` PR #91 — merge #91 trước)

## Người dùng yêu cầu
- (Ảnh mini panel cửa xref D301 + ký hiệu cửa.) "Thêm độ rộng cửa vào bảng, nút tag cửa: chọn nút, quét chọn qua các cửa, tool tự tạo ra kí hiệu cửa như trong ảnh, kí hiệu
  trong file cad mẫu, có minitab điều chỉnh, có thể chỉnh tỉ lệ tự do, đúng quy chuẩn nét tỉ lệ,"

## Người dùng đã chốt (4 câu, ghi spec `annotate-free.md` mục 2b)
- V8b-1 Tool dựng giống hệt block mẫu "Ky hieu cua" làm mẫu mặc định; mẫu tag cũ vẫn chọn được.
- V8b-2 Dòng 3 = bậu so với sàn, dạng cos mét (±0.000, +0.900).
- V8b-3 Chữ tự theo cửa, chỗ giữ; xóa cửa → ký hiệu giữ nguyên.
- V8b-4 Panel: Tỷ lệ gõ tự do + Đồng bộ ǀ Riêng + ẩn / hiện dòng kích thước, cos + Xóa; ▸ mẫu.

## Đã làm
- Đọc block mẫu đúng số đo từ BẢN SAO file mẫu bằng accoreconsole (không đụng AutoCAD người dùng): tròn R6, 2 vạch ±1.5, dây cung 5.80948, chữ 2.5 / 1.8, hệ số rộng 0.8.
- Core `Project/DoorTags.cs` (`DoorTagLook`, `DoorTagLink`, `DoorTagRules`: hình chuẩn + mẫu tag có sẵn, chữ, tỷ lệ, `Changes` giữ chữ gõ tay, chỗ đặt qua
  `AnnotationRules.OpeningTags`); `PartnerBase` / `XrefDoorEdits` thêm Width. Test `DoorTagsTests` + 1 test Width.
- Module Project: `Services/DoorTagService` (đọc cửa, dựng block, chèn, đổi kiểu / tỷ lệ bằng TransformBy), `DoorTagJig`, `DoorTagPanelHost`, `ViewModels/DoorTagQuickViewModel`,
  `Views/DoorTagQuickPanel`; `Commands/ProjectCommands.DoorTags` (`TPA_TAG_DOOR` viết lại, `TPA_DOOR_TAG_EDIT`, `SyncDoorTags` / `DoorTagsStale`); tự theo qua
  `DimRegionWatcher` → `TPA_DIM_SYNC_AUTO`, sau `TPA_PARTNER_OPENING`, ⟳. Panel cửa xref: ô Rộng.
- Tài liệu: spec, CHANGELOG, plan, HANDOFF, F 1577–1590.

## Kiểm tra
- Test Core 2119 xanh. Build AutoCAD 2021 + 2025 xanh.
- AutoCAD 2021 thử riêng (thu nhỏ, bản sao file mẫu + thư mục xref, script + LISP): quét cả bản vẽ → 10 ký hiệu (D10–D13, S8–S10) đúng chữ, tỷ lệ 50, layer A_Symbol / A_Text;
  quét lại → không tạo trùng; U ×2 → sạch; sửa tay chữ MA → TPA_VIEW_UPDATE giữ "XX". Tìm + sửa lỗi: XData chỉ có tên app (không giá trị) bị AutoCAD bỏ → panel không nhận ký hiệu.
- Hai agent soát (cad-api-reviewer, ui-reviewer) — đã sửa: ký hiệu trên layer khóa vẫn cập nhật (mở ghi có force, không UpgradeOpen); đổi mẫu / ẩn dòng không phóng lại
  ký hiệu đã SCALE tay (chỉ phóng khi tỷ lệ vừa đổi / về Đồng bộ; sang Riêng lấy cỡ đang thấy); đổi mẫu giữ dòng chữ đã kéo (MovedAttributes); block BEDIT thành block động
  không bị gán lại định nghĩa, bản chèn *U vẫn được nhận; panel đóng khi đổi / đóng bản vẽ, nạp lại sau ERASE / U / MOVE; bộ theo dõi không đọc thiết lập khi không có gì
  để xét, lỗi ký hiệu không chặn dim tự theo; đọc xref + bộ kiểu MỘT lần cho cả lệnh (`DoorTagService.DoorReader`); đo `RedrawTimer` (quét cả file mẫu: đọc 270 ms, ghi
  10 ký hiệu 40 ms). Panel cửa: ô Rộng cửa nền đối tác hiện chữ mờ (không phải ô gõ khóa); chú thích nút "Sửa trong xref" bỏ "rộng".
- CHƯA kiểm: mini panel (WPF) + `TPA_DOOR_TAG_EDIT`, jig một cửa, chữ tự theo sau sửa cửa, ô Rộng → F 1577–1590.

## Lượt 2 (cùng ngày, ảnh ký hiệu W301)
- Người dùng: "giảm đồng bộ kích thước mặc định 1/100 chữ mã phòng 200, kích thước và cote bậu 150, thêm sẵn các tỉ lệ 1/10,20,25,50,100,200, mặc định tool ban đầu để 1/100".
- Làm: mẫu chuẩn thu × 0,8 (chữ 2 / 1,5 mm giấy), khóa `CHUAN2-` + ⟳ đổi block `CHUAN-` cũ (`IsOldStandard`, Restyle không phóng); `DefaultScale` 100 (bỏ theo tỷ lệ bản vẽ);
  hàng nút `ScalePresets` (RadioButton `Tpa.Segment`) dưới ô Tỷ lệ; chữ dài co hệ số rộng cho vừa vòng (`MaxWidth` + `FitWidthFactor`, đo GeometricExtents — chữ xoay thì
  xoay tạm về 0 để đo). Test 2125. AutoCAD thử: 10 ký hiệu chữ 200 / 150 ở 1/100, UCS 30° đúng; file mẫu không có chữ đủ dài để co ("1600x2400" rộng 803 < chỗ 849) → F 1592.

## Còn dở / việc tiếp theo
- Cửa nền đối tác (nét CAD) chưa tag được; tường tool bị tách / gộp đổi handle → ký hiệu thôi theo cửa (giữ chữ) — cần tìm lại theo id cửa; tag gõ mã tay cho nét / block CAD (V8-5); tag tường quét chọn (V8-3 phần tường); panel cửa tool chưa có ô Rộng.
- Tiếp: V8c (mẫu ký hiệu bấm từ CAD + Ghi cos block mẫu chung).
