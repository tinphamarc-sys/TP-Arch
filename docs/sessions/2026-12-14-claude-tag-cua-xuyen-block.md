# 2026-12-14 — Claude Code (Opus 5.5) — Tag cửa / Bảng cửa quét xuyên block / xref

Nhánh / PR: `claude/tag-cua-xuyen-block` (nền main sau #103–#107)

## Người dùng yêu cầu
- "tag cửa đang lỗi không thể quét xuyên qua xref/block"

## Gốc lỗi
- `ProjectCommands.DoorsIn` (dùng chung Tag cửa + Bảng cửa) chỉ đọc: cửa / tường tool là đối tượng ở Model được chọn, và xref chèn THẲNG ở Model (`XrefModels.Read`).
- Mặt bằng đã đóng block tầng (block nhóm, ADR-0022): quét chỉ chọn được bản chèn block → tường / cửa bên trong không lọt vào → "vùng quét không có cửa".
- Xref nằm trong block / xref lồng xref: không có trong `XrefModels.Read`.
- Thêm (thấy khi thử): xref bị AutoCAD tự nhân tỷ lệ vì khác đơn vị (INSUNITS) → luật cũ bỏ qua cả xref, chỉ báo "không có cửa" — có thể là gốc lỗi trên máy người dùng.

## Đã làm
- Module Project `DoorsIn`: khung quét / điểm bấm trên block → tìm cửa trong mọi tường + cửa tự do của mô hình (Model + block nhóm, đọc MỘT lần); bản chèn block thường / xref
  → cửa của xref lồng bên trong; `DoorTagService` (chữ ký hiệu, bảng cửa) đọc `ReadDeep`.
- Cad `XrefModels.ReadDeep` (xref trong block lồng tới 8 cấp + xref lồng xref, đi ngược chuỗi bản chèn — `PlacementsOf`, `XrefHosts` cho bản chèn nằm trong database xref cha),
  `XrefModels.Scaled`. `Read` (bộ triển khai, mặt cắt, bấm cửa) KHÔNG đổi.
- Core `XrefModelRules.NestedSuffix` (mã cửa lồng = mã + "@" chuỗi handle), `ScaleNote` (câu báo xref lệch tỷ lệ); test.
- Tài liệu: spec annotate-free mục 2b, CHANGELOG, HANDOFF, F 1687–1691, api-cheatsheet pitfalls (xref lồng xref, tỷ lệ theo đơn vị).

## Kiểm tra
- Test Core 2226 xanh; build 2021 + 2025 xanh.
- AI thử AutoCAD 2021 riêng (DLL thử `TPArch.Module.ZzTag`: tường + cửa tool đóng block nhóm, xref trong block chèn 2 lần, xref lồng xref, xref ở Model): block nhóm quét
  ngang / khung / bấm điểm → 2 / 2 / 1 ký hiệu đúng chỗ; block chứa xref 2 chỗ → 4 ký hiệu mã khác nhau; xref lồng xref → 2 ký hiệu đúng chỗ; xref ở Model mã giữ nguyên;
  Bảng cửa quét xref trong block → 2 mã; xref lệch tỷ lệ → câu báo tên + ×0,0394.
- Mẹo thử: file thử phải cùng INSUNITS (không thì xref bị nhân ×25,4); U ngay sau lệnh in kết quả chỉ lùi lệnh in — cần U hai lần.
- Người dùng thử AutoCAD: chưa (F 1687–1691).

## Còn dở / việc tiếp theo
- Block THƯỜNG (người dùng tự BLOCK, không phải block nhóm của tool) chứa tường tool: chưa đọc.
- Bấm cửa mở mini panel / triển khai với xref lồng: vẫn như cũ (chỉ xref ở Model).
