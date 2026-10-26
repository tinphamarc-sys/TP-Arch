# 2026-10-25 — Claude Code (web) — Tương thích đối tác I4: tường thành block có tên + thuộc tính

Nhánh / PR: `claude/interop-i4-walls` (đặt trên `claude/interop-i3-doors`, PR #9), PR vào `main`.

## Người dùng yêu cầu
- "làm tiếp" sau I3 (và sau bản sửa quét file đối tác có TP-Arch) → I4 theo lộ trình spec interop.

## Đã làm
- Core:
  - `Walls/WallObjects.cs`: `WallAttributeTags` (MA_KIEU, DAY, CAO, CAO_DO_CHAN), `WallObjects` (tên block `TPA_TUONG_<mã>_<băm>`,
    giá trị thuộc tính, `MakeCopy`), `WallSync.ApplyAttributes / ApplyPose`;
  - `Interop/BimPose.cs` (phép biến đổi giữa hai tư thế, `FollowsMap`);
  - `ChangeScanner.FollowParents` (cửa / tag dời theo tường → bỏ phần dời); tham số `detectPartnerTool` (tắt khi quét file đang mở).
  - Test `WallObjectsTests`, `ChangeScannerTests` (dời / copy kèm tường). 511 test xanh.
- Module Tường:
  - `WallRenderer`: block có tên + ATTDEF / AttributeReference + vân tay; tách / đổi tên / dọn block; bản COPY → tường mới;
  - `WallCommands.Sync.cs` + `OpeningRefScanner`: đồng bộ trong phiên cho tường (dời → vẽ lại, copy, sửa thuộc tính);
  - `Services/WallPartnerApplier` (đăng ký ở `WallsModule`).
- Module Đối tác: block `TPA_TUONG_` không vân tay → loại "tường".
- Tài liệu: spec interop "Ghi chú I4" + bảng mức hỗ trợ; AGENTS.md (trạng thái chuyển); Walls CLAUDE.md; F 314–322; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới.

## Kiểm tra
- Test Core: xanh (511). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 314–322).

## Còn dở / việc tiếp theo
- Block tường đặt tại gốc toạ độ (điểm chèn 0,0) — giữ để không đổi cách đọc MOVE / ROTATE cũ; có thể chuyển điểm chèn về điểm đầu tường sau.
- Áp thay đổi tường của đối tác chưa tự nối lại chỗ giao (cập nhật ở lần ⟳ / `TPA_WALL_REGEN`).
- I5: cột / dầm / sàn.
