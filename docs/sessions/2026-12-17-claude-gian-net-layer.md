# 2026-12-17 — Claude (Opus 5.5) — Độ giãn nét của layer (tab ⚙ Tiêu chuẩn, lượt 8)

Nhánh / PR: `claude/gian-net-layer` (nền main d1f5f53 — sau PR #129)

## Người dùng yêu cầu
- Ảnh menu chuột phải ô A_Hidden Line, mũi tên chỉ dưới dòng Trong suốt: "thêm phần điền độ giãn nét" — "độ giãn nét linetype scale".

## Lựa chọn (hỏi 1 câu)
- Layer AutoCAD không có độ giãn nét riêng (chỉ LTSCALE cả bản vẽ, LinetypeScale từng nét). Ba cách: hệ số nhân / số cố định / cả nét tự vẽ. Người dùng chọn **Hệ số nhân**:
  nét tool vẽ = độ giãn tool tự tính theo tỷ lệ × hệ số; Áp chuẩn đổi cả nét tool đã vẽ; nét người dùng tự vẽ giữ nguyên.

## Đã làm
- Core: `LayerDefinition.LinetypeScale` (JSON `ltScale`, 0 = 1, chỉ ghi khi khác 1 — không tăng version), `LayerStyles.LinetypeFactor` / `StoredLinetypeFactor` /
  `RescaleLinetype` (kẹp 0,01–100), `TileFieldInput.TryLinetypeFactor` (nhận "0,5", "x2"), kiểm hợp lệ ở `SettingsValidator`.
- Cad: `LayerLinetypeScales` — hệ số trong XData `TPA_LTF` của layer (ghi ở `SymbolTables.EnsureLayer` khi tạo / Áp chuẩn, chỉ khi khác); đọc có nhớ theo giao dịch;
  `ApplyNew` sau `AppendEntity` trong `AppendTo` / `AppendToCurrentSpace` (chỉ `Curve`); `Set(base)` thay 11 chỗ tự gán `LinetypeScale` (lưới trục, trục cos, dầm khuất, bảng cửa,
  mẫu cửa, nét đối tác, triển khai phòng, viền, nét cửa trong tường — layer 0 → hệ số layer nét khuất); `RescaleTool` (Áp chuẩn: nét có XData `TPA…` hoặc trong block tên tool,
  mở ghi được cả layer khóa) gọi từ `DrawingSettingsStore.ApplyLayers` chỉ khi hệ số đổi.
- Module Settings: ô **Độ giãn nét** [×] dưới Kiểu nét trong `LayerMenu`; `LayerTileViewModel.ApplyLinetypeScale`, `LayerRowViewModel.LinetypeFactor`; chú thích ô thêm "giãn ×…".

## Kiểm tra
- Test Core 2561 xanh (+ ca hệ số, đổi hệ số, gõ số, JSON không ghi khi = 1); build 2021 + 2025 xanh.
- Harness ngoài AutoCAD: gõ "0,5" Enter → 0.5, menu đóng; mở lại thấy "0.5 ×"; gõ 0 → giữ 0.5 + báo. Ảnh `menuLayerLt.png` đã soát.
- Trong AutoCAD: CHƯA (F 1892–1895).

## Còn lại / lưu ý
- Nét tool không mang XData `TPA…` và không nằm trong block tool → Áp chuẩn không đổi (vẽ lại thì đúng). Nét cửa trong block tường (layer 0) chỉ đổi khi tường vẽ lại.
- Chỗ mới tự đặt độ giãn nét phải dùng `LayerLinetypeScales.Set`, không gán trần.
