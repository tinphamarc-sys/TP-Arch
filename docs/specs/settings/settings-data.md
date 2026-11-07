# Dữ liệu cài đặt dự án (ProjectSettings)

Trạng thái: Đã duyệt · Giai đoạn: P1 · Lệnh: `TPA_SETTINGS_SAVE`, `TPA_SETTINGS_RESET` · Quyết định: ADR-0005

## Mục tiêu

Mọi module đọc cùng một bộ cài đặt (tỷ lệ, vật liệu, loại cửa, cao độ, layer, quy tắc đặt tên) của bản vẽ đang mở.

## Hành vi

1. Bản vẽ chưa từng lưu cài đặt → dùng mặc định trong `standards/*.json` (nằm cạnh DLL, thư mục `standards/`).
2. Người dùng sửa ở tab Cài đặt, bấm **Lưu vào bản vẽ** → lệnh `TPA_SETTINGS_SAVE` kiểm tra hợp lệ, ghi vào NOD
   khóa `TPA_SETTINGS`, tạo / cập nhật màu 12 layer `TPA_*`. Dòng lệnh: "TP-Arch: đã lưu cài đặt vào bản vẽ."
3. Dữ liệu không hợp lệ → không ghi, dòng lệnh liệt kê lỗi (tiếng Việt), tab giữ nguyên để sửa.
4. **Về mặc định** → `TPA_SETTINGS_RESET` xóa `TPA_SETTINGS` khỏi bản vẽ (hỏi xác nhận [Có/Không] <Không>).
5. Đổi bản vẽ đang mở (nhiều tab bản vẽ) → tab Cài đặt tự nạp cài đặt của bản vẽ đó.
6. Đổi cài đặt KHÔNG tự vẽ lại tường cũ (ADR-0005); "áp dụng lại" là spec `settings-apply.md`.

## Dữ liệu — `DataEnvelope("tpa.settings", 1)`

```
ProjectSettings {
  drawingScale: 50, paperTextHeightMm: 2.5,
  levels { wallBaseElevation: 0, upperSlabElevation: 3600, beamDepth: 400 },
  wallHeight { manual: false, manualValue: 3200 },
  materials [ { id, name, code, hatch, hatchScale } ],
  doorTypes [ { id, name, code } ],
  layers    [ { id, name, layer, color } ],         // id cố định: wall-axis, wall-edge, finish-inner, ...
  naming    { rules [ { objectType, prefix, startNumber, grouping, order, instanceFormat, keepLockedNames } ] }
}
```

`id` là khóa nội bộ, không đổi khi người dùng đổi tên hiển thị → tường lưu `materialId`, không lưu tên vật liệu.

## Quy tắc tính (Core: `SettingsRules`)

- Cao chữ = `paperTextHeightMm × drawingScale` (1:50 → 125).
- Chiều cao tường = `manual ? manualValue : upperSlabElevation − wallBaseElevation − beamDepth` (3600 − 0 − 400 = 3200).
- Đáy dầm = `upperSlabElevation − beamDepth`.

## Kiểm tra hợp lệ (Core: `SettingsValidator`)

- Tỷ lệ > 0; cao chữ giấy > 0; chiều cao tường tính ra > 0.
- Vật liệu: có tên; `id` không trùng; mật độ `hatchSpacing` > 0 (ký hiệu và hatch được để trống). `hatchScale` chỉ là dự phòng (ADR-0018).
- Loại cửa: có tên và ký hiệu; ký hiệu không trùng (không phân biệt hoa thường).
- Layer: tên không rỗng, không chứa `< > / \ " : ; ? * | , = \``; màu 1–255; có đủ 12 id chuẩn; `trueColor` rỗng hoặc "R,G,B"; `transparency` 0–90.
  Trường thêm 07/11 (có mặc định, không tăng version): `trueColor`, `linetype` (rỗng = Continuous), `lineweight` (1/100 mm, −3 = Default), `transparency`. Lưu
  Tiêu chuẩn đặt lại màu + các thuộc tính ĐÃ KHAI BÁO cho layer đã có (bản vẽ cũ không khai báo kiểu nét / độ dày → giữ chỉnh tay).

## Ca kiểm thử

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Đọc mặc định | 5 file standards | 5 vật liệu, 6 loại cửa, 12 layer, 2 quy tắc đặt tên |
| Cao chữ | 1:50, 2.5 | 125 |
| Chiều cao tự tính | 3600 / 0 / 400 | 3200 |
| Nhập tay | manual, 2800 | 2800 |
| Chiều cao âm | sàn 300, dầm 400 | lỗi "Chiều cao tường phải lớn hơn 0" |
| Trùng ký hiệu cửa | D, d | lỗi |
| Lưu / đọc lại | ProjectSettings | giống hệt (round-trip JSON) |

## File

- `src/Core/TPArch.Core/Settings/*` (+ test) · `src/Infrastructure/TPArch.Standards/*` · `src/Modules/TPArch.Module.Settings/*`
