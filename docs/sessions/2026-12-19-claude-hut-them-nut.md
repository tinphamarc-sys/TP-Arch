# 2026-12-19 — Claude (Opus 5.5) — Hút trên bản vẽ để thêm ô layer / vật liệu

Nhánh / PR: `claude/hut-them-nut` (nền main 4311623 = 0.5.6, đã gộp main a0a1cf2 có PR #139)

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn, mũi tên chỉ icon hút cạnh LAYER / VẬT LIỆU: "điều chỉnh chức năng này dùng để hút trên bản vẽ để thêm nhanh nút layer / vật liệu, cho xem demo".
- Demo (canvas https://claude.ai/artifact/VQswLjM35HYGre6Ahx2GC2) → hỏi lưu thế nào → "chờ bấm lưu, và thư viện vd: hatch sẽ lưu vào thư mục TP Arch chung".

## Đã làm
- Core `Settings/StandardsHarvest` (ô layer / vật liệu mới từ thông số đã hút, null khi đã có; mật độ tính ngược ADR-0018), `Hatching/PatWriter` (mẫu .pat từ nét hatch),
  `LayerStyles.TransparencyPercent` — 11 test mới.
- Lệnh `TPA_LAYER_PICK` / `TPA_MATERIAL_PICK`: bấm liên tiếp, Enter = xong; đọc kiểu layer (màu / RGB, kiểu nét, độ dày, trong suốt) và hatch (mẫu, tỉ lệ, góc, màu, layer).
  Mẫu Custom chưa có trên máy → ghi .pat vào TP Arch › Thư viện › Hatch (`HatchPatternCatalog.SaveUserPattern`).
- Tab: ô mới vào bản nháp (icon Lưu cam), thông báo nhỏ, không hiệu ứng nổi.
- Spec `settings/harvest.md`, F 1957–1961, CHANGELOG, HANDOFF, CLAUDE.md module.

## Kiểm tra
- Test Core 2650 xanh (sau khi gộp main); build module Settings 2021 + 2025 xanh. Trong AutoCAD: CHƯA (F 1957–1961).

## Còn dở / lưu ý cho AI sau
- Hatch User-defined (U) chưa thêm được thành vật liệu (không có tên mẫu để lưu).
- F 1952–1956 thuộc PR #139 (Số lẻ, đã gộp).
