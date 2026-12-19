# 2026-12-19 — Claude (Opus 5.5) — Lưu chép mẫu hatch vào thư viện TP Arch

Nhánh / PR: `claude/hatch-chep-khi-luu` (nền main 19831ce = 0.5.7)

## Người dùng yêu cầu
- Ảnh tab ⚙ Tiêu chuẩn: hút hatch YQ13_600_300, ô vật liệu vẫn "chưa cài", dòng cam "Máy chưa có mẫu". "những thư viện hatch chưa có sẽ được tool tự sao chép đưa vào bộ
  thư viện của TP Arch khi được bấm lưu để máy khác vẫn có thể sử dụng được".

## Đã làm
- Gốc lỗi: `ReadHatch` chỉ dựng mẫu từ hatch kiểu CustomDefined; hatch đối tác dùng mẫu họ chép thêm vào acadiso.pat là kiểu PreDefined → không dựng, không ghi.
- Cad `HatchPatternCatalog.FromHatch` (mọi kiểu trừ User-defined), `FindInDrawing`, `InUserFolder`.
- Hút: mẫu thiếu vào hàng chờ `StandardsPick` (ảnh xem trước dùng được, icon Lưu sáng; hút lại hatch của vật liệu đã có cũng đưa vào hàng chờ).
- Lưu: `SettingsCommands.CopyHatchPatterns` — Core `StockHatchPatterns.ToCopy` (bỏ mẫu AutoCAD gốc, mẫu đã có trong thư viện) → ghi .pat; nguồn chờ → máy → bản vẽ; không nguồn → cảnh báo.
- `PatWriter.Write` kết thúc bằng dòng trống như file tách của `PatLibrary`.
- Spec `settings/harvest.md`, F 1960 (sửa), 1963–1965, CHANGELOG, HANDOFF, CLAUDE.md module.

## Kiểm tra
- Test Core 2660 xanh; build module Settings 2021 + 2025 xanh. Trong AutoCAD: CHƯA.

## Lưu ý cho AI sau
- Chưa chắc mọi hatch PreDefined mất file mẫu vẫn trả `NumberOfPatternDefinitions` > 0 — nếu ảnh thử vẫn "Chưa chép được", đọc DXF hatch (mã 53/43/44/45/46/79/49) để kiểm.
