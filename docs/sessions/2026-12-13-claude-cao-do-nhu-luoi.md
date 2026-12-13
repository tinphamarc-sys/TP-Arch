# 2026-12-13 — Claude Code (Opus 5.5) — Cao độ như lưới trục

Nhánh / PR: `claude/cao-do-nhu-luoi` (nền `claude/truc-don-quet-layer`, PR #106)

## Người dùng yêu cầu
- "đồng bộ bố trí giao diện và các nút chức năng vẽ nhanh và quét của cao độ giống như lưới trục"

## Người dùng đã chốt (hỏi 5 câu — ghi spec free-drawing "Cao độ như lưới trục")
1. 3 nút như lưới: [Vẽ cao độ] (chính) · [Cos đơn] · [Quét cao độ]; Bảng cao độ mở bằng bấm hình (bỏ nút riêng).
2. Vẽ cao độ = bảng gọn (Cao tầng "3600 3x3300", Cos đầu, Tên đầu, xem trước) → bấm 2 điểm; tạo bộ cos Riêng, không đổi Bảng cao độ.
3. Cos đơn: cos tự tính theo bộ trục cos gần; xa mọi bộ → hỏi gõ cos (Enter = ±0.000).
4. Quét cao độ như Quét lưới mới (chọn layer, xuyên block / xref), luôn bấm nét ±0.000 (Enter = nét thấp nhất), không đọc chữ đối tác.
5. Làm thêm ô Tỷ lệ trên panel trục cos + Cao độ đã lưu ★.

## Đã làm
- Core: `Project/LevelQuick.cs` (đọc cao tầng, tên tự đánh, tầng trên cùng "Mái"), `Project/LevelSets.cs` (hệ phương vẽ, bộ cao độ, tính cos theo bộ gần), `Project/LevelScan.cs`
  (nét ngang → hàng, gộp đoạn ≤ 1000, mốc ±0.000, bỏ hàng đã có trục cos), `Project/PersonalLevelLibrary.cs` (thư viện ★, JSON), `LevelAxis.Scale` + `ScaleOr`,
  `CommandPlacements` thêm 4 lệnh. Test mới `LevelQuickTests`, `LevelSetsTests`, `LevelScanTests`.
- Module Project: `TPA_LEVEL_AXIS` mở `LevelQuickDialog` (Mẫu Nhập số / Bảng cao độ / ★); lệnh mới `TPA_LEVEL_SINGLE`, `TPA_LEVEL_SCAN`, `TPA_LEVEL_SAVE`, `TPA_LEVEL_PLACE`
  (`Commands/ProjectCommands.LevelQuick.cs`); dùng lại `AskScanLayers` / `ReadNestedCurves` / `OfferEraseCurves` của lưới (thêm tham số chữ nhắc + khóa nhớ); panel trục cos thêm
  hàng Tỷ lệ (`GridScales`) + nút ★; tab Cao độ 3 nút + thẻ Cao độ đã lưu (`LevelLibraryViewModel`); ribbon. UI icon `Tpa.Icon.LevelSingle`.
- Tài liệu: spec free-drawing, CHANGELOG, HANDOFF, plan, glossary, F 1679–1686.

## Kiểm tra
- Test Core 2215 xanh. Build 2021 + 2025 xanh, không cảnh báo mới.
- AI thử AutoCAD 2021 riêng (DLL thử `TPArch.Module.ZzLevel` dựng nét cao độ đối tác + block, giả lập panel bằng reflection): Cos đơn lần đầu hỏi cos, sau tự tính +3.300 / −0.450;
  quét layer A-LEVEL bỏ nét A-WALL, đọc trong block, hai phần cạnh nhau cùng cao giữ hai hàng, bấm ±0.000 đúng; tỷ lệ 200 chỉ bộ đó, U một lần về 100; lưu ★ rồi đặt → 3 trục;
  UCS 30°. Ảnh bảng Vẽ cao độ (render WPF) đúng cả mẫu Nhập số lẫn Bảng cao độ.
- Mẹo thử: REDO chỉ chạy ngay sau U — lệnh in kết quả xen giữa làm mất REDO.
- Người dùng thử AutoCAD: chưa (F 1679–1686).

## Còn dở / việc tiếp theo
- Cos đơn chưa có hình tạm ký hiệu cos; quét cao độ không đọc chữ cos đối tác; bộ Riêng chưa đưa ngược vào Bảng cao độ được.
- Merge PR #106 trước, rồi đổi base PR này về main.
