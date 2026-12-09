# 2026-12-09 — Claude Code (Opus 5.5) — Panel cửa: đỉnh cửa + đổi tên mã

Nhánh / PR: `claude/cua-dinh-ma` (từ `main` 0.3.9)

## Người dùng yêu cầu
- (Ảnh mini panel Cửa của cửa xref, mã D7.) "Thêm thông số đỉnh cửa, khi đó tool tự tính toán lại cao cửa, bỏ chữ mã cửa bên dưới đi, chọn vào mã cửa góc trên bên phải có thể
  tự do đổi tên."

## Đã làm
- `Views/PartnerOpeningQuickPanel.xaml` + `ViewModels/PartnerOpeningQuickViewModel.cs` (module Project): ô **Đỉnh (mm)** = bậu + cao; gõ đỉnh → đặt Cao = đỉnh − bậu (đi
  qua đúng đường ô Cao, một lệnh `TPA_PARTNER_OPENING`); đổi cao / bậu → đỉnh tự tính lại; đỉnh ≤ bậu → toast, ô trả số cũ. Bỏ dòng "Mã …" (`Scope` / `HasCode`).
- `UI/QuickPanel/QuickPanelWindow` (dùng chung): `SubtitleEditable` + sự kiện `SubtitleEdited` — bấm dòng phụ → ô gõ (Activate để có focus bàn phím), Enter / rời ô = đổi,
  Esc = thôi (không đóng panel), ẩn panel = thôi. Mặc định tắt → các panel khác không đổi.
- `Services/PartnerOpeningPanelHost`: bật cho mã cửa, đổi tên → `PartnerOpeningPatch.Code`.
- Core `PartnerBase.cs`: `PartnerOpeningPatch.Code` / `CleanCode`, `PartnerOpeningOverride.Code` (tùy chọn), `PartnerOpeningEdits.Apply(…, width)` đổi mã (ô tự thêm / mẫu /
  mã theo cỡ / Riêng), `HeightFromTop`; `PlaceOpenings` dùng mã riêng của ô Riêng. Lệnh truyền bề rộng ô đang sửa.
- Core `XrefDoorEdits`: `Values` nhận `Code` (Đồng bộ = kiểu, Riêng = cửa); `CodeTaken` — lệnh `WriteXrefDoors` chặn đổi tên Đồng bộ trùng mã kiểu khác (bộ kiểu cửa báo trùng mã).
- Test: `PartnerRoomsTests` (+4: đỉnh, đổi mã ô tự thêm / mẫu theo cỡ / Riêng + JSON), `XrefDoorEditsTests` (+3).
- Tài liệu: spec partner-base + xref-normalize, CHANGELOG, HANDOFF, F 1571–1576 (sau 1568–1570 của PR #90).

## Người dùng đã chốt (trong chat)
- Như yêu cầu trên (ghi vào spec partner-base "Đỉnh cửa + đổi tên mã (09/12)"). AI tự chọn (sửa nhỏ, không hỏi): đổi bậu giữ cao (đỉnh dời) như bảng cửa 26/11; Đồng bộ
  đổi tên cửa xref trùng mã kiểu khác → chặn (Riêng thì được).

## Kiểm tra
- Test Core 2098 xanh. Build AutoCAD 2021 + 2025 xanh.
- CHƯA kiểm trong AutoCAD (AutoCAD của người dùng đang mở; phần chính là WPF mini panel) → F 1571–1576.

## Còn dở / việc tiếp theo
- Panel cửa của tool (`DoorQuickPanel`, mã theo kiểu cửa) chưa có ô Đỉnh / đổi tên trên đầu panel — người dùng chỉ hỏi panel cửa triển khai; làm thêm nếu người dùng muốn.
