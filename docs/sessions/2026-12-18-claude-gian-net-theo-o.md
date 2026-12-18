# 2026-12-18 — Claude (Opus 5.5) — Độ giãn nét theo ô cho nét người dùng vẽ

Nhánh / PR: `claude/gian-net-theo-o` (nền main 718dfab)

## Người dùng yêu cầu
- Ảnh: menu ô A_Hidden Line "Độ giãn nét 5 ×", Properties (không chọn gì) "Linetype scale 1", mũi tên nối nét trên bản vẽ: "yêu cầu đồng bộ thông số trên nút đúng với thực tế".
- Hỏi 1 câu (mọi nét trên layer / chỉ nét vẽ mới / ô đọc số thực tế) → người dùng: "chọn vào nét, hoặc chọn nút layer đó vẽ mới thì thông số phải theo nút".

## Đã làm
- Core `LinetypeFollow.Next` (CELTSCALE theo ô layer hiện hành, nhớ số người dùng để trả lại) + `Assigned` (độ giãn một nét khi gán layer); 9 test.
- `TPA_LAYER_ASSIGN`: nét người dùng = hệ số ô (kể cả nét đã nằm trên layer đó); hai layer ×1 → giữ; nét tool giữ phần tự tính (`LayerLinetypeScales.HasToolData` public).
- `Services/LinetypeFollower.Sync`: gọi trong sự kiện CLAYER (`SettingsModule`) và trong `TPA_LAYER_CURRENT` (kể cả khi layer đã hiện hành); lỗi chỉ ghi log.
- `StandardsPick.LayerFactor` = số trên ô (ViewModel gắn); `LayerTileViewModel.FactorEdited` → ô hiện hành gửi `TPA_LAYER_CURRENT`.
- Thông báo thêm " · giãn nét ×N". Spec `settings/system-layers.md`, F 1903–1907, CHANGELOG.

## Kiểm tra
- Test Core 2571 xanh; build 2021 + 2025 xanh.
- Trong AutoCAD: CHƯA (F 1903–1907). Điểm chưa chắc: `SetSystemVariable("CELTSCALE")` ngay trong `SystemVariableChanged` khi CLAYER đổi bằng hộp layer (ngoài lệnh) — nếu
  AutoCAD không cho thì chỉ ghi log (bấm ô vẫn đúng vì chạy trong lệnh); cần thử Ctrl+Z sau khi đổi hộp layer.
