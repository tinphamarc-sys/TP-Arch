# 2026-11-02 — Claude Code (web) — Triển khai phòng: đánh giá kế hoạch + TK1

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau phát hành 0.2.3), PR mới

## Người dùng yêu cầu
- Đánh giá, chọn lọc kế hoạch "ROOM BIM GENERATOR — Triển khai phòng nhanh" (tab mới: chọn polyline thông thủy → mặt bằng triển khai + 4 mặt cắt nội thất,
  dữ liệu BIM liên kết, xem trước, mẫu phòng, 7 giai đoạn, 12 tiêu chí nghiệm thu).

## Người dùng đã chốt (trong chat) — ghi ở ADR-0015 + spec room-deploy.md
- Dùng mô hình BIM chung của TP-Arch (không làm bộ dữ liệu riêng mỗi phòng).
- Polyline chưa có tường → dựng tường bao (kiểu tường chọn), phía ngoài polyline.
- Mặt bằng điện / đèn / máy lạnh để chặng sau.

## Đã làm (TK1)
- Kế hoạch chặng TK1–TK5 (`docs/plan.md` hàng TK, spec, ADR-0015).
- Core `Interior/RoomGeometry` + test; `Polyline2.Centroid` (dùng chung với sàn); `Room` thêm `FixedBoundary`, `FloorFinishThickness`, `CeilingThickness`
  (không tăng phiên bản) + test đọc JSON cũ.
- `TPA_ROOM_FROM_PLINE` (Nội thất), `TPA_WALL_AROUND` (Tường) + nút ribbon; `TPA_ROOM_UPDATE` giữ biên cố định.

## Kiểm tra
- Test Core 940 xanh; biên dịch thử sạch AutoCAD 2025. Chưa thử AutoCAD (F 689–694).

## Còn dở / việc tiếp theo
- TK2: `SectionCutter` giới hạn sâu + lọc theo phòng, Core `RoomElevationLayout`, `RoomDeployRenderer` (mặt bằng phòng cắt đa giác + 4 mặt đứng + ký hiệu mặt đứng
  `TPA_KH_MDNT`), `tpa.roomdeploy`, gắn ⟳ (`ViewReader.All`, `ViewUpdater.UpdateAll`, `IsFrameObject`, `PurgeOrphans`).
