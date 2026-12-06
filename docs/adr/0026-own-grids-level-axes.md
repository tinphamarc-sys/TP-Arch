# ADR-0026: Lưới riêng (PlacedGrid.Own) và trục cos có dữ liệu

Trạng thái: Chấp nhận (2026-12-06, chặng V4, người dùng chốt V4-1 → V4-5). Spec `docs/specs/ui/free-drawing.md` "V4 — Trục & Cos". Bổ sung ADR-0012 / ADR-0024 (lưới),
ADR-0025 (vẽ tự do).

## Bối cảnh

Trước V4 mọi lưới đặt trên bản vẽ (`PlacedGrid`) là bản sao của MỘT hệ trục chung (`ProjectModel.Grid`): sửa một lưới là sửa tất cả, vẽ lưới thứ hai phải đè lưới chung.
Người dùng (V4-1): "mỗi lần vẽ / quét là một lưới riêng; sửa lưới này không đổi lưới khác", nhưng vẫn giữ được lưới theo dự án (Đồng bộ). Mặt cắt / mặt đứng vẽ tự do cần
nét cao độ từng tầng (V4-4) đổi được ngay trên bản vẽ và theo Bảng cao độ.

## Quyết định

1. **`PlacedGrid.Own`** (bool, mặc định false = Đồng bộ — bản vẽ cũ không đổi; trường thêm có mặc định an toàn nên không tăng schemaVersion): Own = true → `PlacedGrid.System` là
   hệ trục của chính lưới đó. `Source(shared)` trả hệ trục dùng để vẽ, `Follow(shared)` trả bản Đồng bộ đã cập nhật. Lưới vẽ bằng Vẽ lưới / đặt lưới ★ = Riêng. Nút gạt
   Đồng bộ | Riêng trên mini panel lưới; Đồng bộ khi lưới chung còn trống → lưới đó THÀNH lưới chung.
2. Ghi lưới Riêng chỉ đụng block lưới đó (`UpdateOwnBlock`), bỏ qua nếu block có tên trục / bóng sửa tay chưa đọc lại (cảnh báo, không ghi đè — ADR-0011).
   `GridStacking.SamePlace`: lưới khác Own không bao giờ là "cùng chỗ"; hai lưới Riêng chỉ cùng chỗ khi hệ trục giống hệt (so JSON).
3. **Lưới đã lưu ★** dùng lại thư viện mẫu lưới cá nhân trên máy (G7, `PersonalGridLibrary`) — không thêm kho mới; chỉ lưu khi người dùng bấm ★ Lưu (V4-3).
4. **Trục cos** = Polyline (đối tượng AutoCAD chuẩn, đối tác sửa được) mang envelope `tpa.levelaxis` (Core `LevelAxis`: Id, LevelId, tên, cos, Own, gốc, chiều dài, góc UCS),
   ký hiệu cos là block cos có sẵn của tool (`LevelMark`, ADR-0010), tên là DBText; cả ba đóng vân tay (`BimKinds.LevelAxis`). Sổ handle trong NOD `TPA_LEVEL_AXES` để
   `ViewUpdater.UpdateAll` dời các trục cos Đồng bộ theo cos tầng (`LevelAxes.FollowAll`) mà không quét cả bản vẽ. Bản COPY (vân tay khác handle) → nhận thành trục cos mới
   khi sửa. Tầng bị xóa → trục cos thành Riêng (không xóa nét người dùng).
5. Bỏ `TPA_LEVEL_UP / _DOWN` (LT / XT): `ShortcutSet.CurrentVersion` 9, migration xóa gõ tắt cũ.

## Hệ quả

- Code đọc lưới phải qua `placed.Source(shared)`, không đọc thẳng `ProjectModel.Grid` cho lưới Riêng. Chưa làm theo: `GridPartnerApplier` (đối tác đổi tên trục của
  lưới Riêng vẫn vào lưới chung), khớp đoạn thò theo dim tự động (chỉ lưới chung).
- Kéo grip khi có nhiều lưới Riêng: mỗi lưới một lần ghi — chậm hơn lưới chung; tối ưu khi người dùng báo.
- Trục cos sinh từ dữ liệu nhưng tool chỉ dời nét theo vectơ (giữ sửa tay khác của người dùng — mục 29).
