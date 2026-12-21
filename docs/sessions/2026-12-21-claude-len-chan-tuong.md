# 21/12 — Claude — Len chân tường (code)

**Nhánh**: `claude/len-chan-tuong` (nền `claude/chi-tran-4`, PR #150 chưa gộp) · **PR** #151 · Spec `docs/specs/interior/skirting.md` (7 câu chốt cùng ngày, nhật ký
`2026-12-21-claude-len-chan-tuong-spec.md`).

**Người dùng**: "tận dụng lại công cụ vẽ chỉ trần để làm nút vẽ len chân tường, nằm trong mục Sàn trong tab công cụ vẽ, cho xem demo trước" → duyệt demo → "bat dau code".

**Làm**
- Core: `MoldingPlaces` (chỗ trần / sàn: hướng, cos mặc định 0, tiền tố mã L, mẫu, chip vật liệu, tên); `SkirtingProfiles` L1–L5; `CeilingMolding.Place` / `Continuous` (thêm trường,
  không đổi schema — mặc định rỗng = chỉ trần); `SectionOutline(…, away)`, `MoldingCover` (edge / slab / Away) và `MoldingRunRules` theo hướng; `SkirtingRules` (`DoorGaps` cửa đi bậu ≤ 1,
  `Cut`, `Bridge`); thư viện / mã theo chỗ (`MoldingLibraryRules`, `MoldingLibraryStore`, `TpaFolder.SkirtingsFolder` "Len chân tường"); bảng len (`MoldingScheduleRules.Rows(…, place)`,
  CAO×DÀY, dài theo tường); triển khai phòng: mặt cắt vẽ len từ đối tượng len (`SkirtingPart`, layer len), mặt bằng không vẽ (trùng nét tường); bỏ nét len cũ. `CommandPlacements`:
  nhóm `draw.floor` "Sàn", nút `TPA_SKIRTING`, `TPA_SKIRTING_SCHEDULE`; tông `PaletteTones.Floor`; icon `Tpa.Icon.Skirting`.
- Module Interior: `MoldingTool` (lệnh, nhóm thông báo, state, panel, thư viện, layer theo chỗ); `MoldingDrawState` thành đối tượng theo chỗ; `MoldingCommands` mọi lệnh có bản len
  (vẽ / sửa / gắn / bảng / pick / chèn), `WritePlan` cắt ở cửa đi, `ReCutAtDoors` cho gạt Cắt cửa / Liền; `MoldingCeilingPick.FloorAt`; panel / jig / writer / watcher theo chỗ.
- Module Project: bỏ ô "Len (mm)", "Len chân tường" (thiết lập bộ), mắt "Nét len", đọc ngược nét len; mắt Len trên mặt cắt giữ.

**Kiểm**: Core test 2779 xanh (thêm `SkirtingTests` 10 ca, sửa 2 ca len cũ); build 2021 + 2025 xanh. CHƯA thử trong AutoCAD: F 2020–2031.

**Còn lại / lệch**: hình tạm lúc vẽ chưa hiện chỗ hở cửa (cắt lúc ghi); dữ liệu len cũ (`Room.SkirtingHeight`, `SkirtingRuns`) còn trong bản vẽ cũ nhưng không vẽ nữa.
