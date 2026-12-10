# 2026-12-10 — Claude Code (Opus 5.5) — Cửa tự do (chuẩn hóa cửa không đụng tường)

Nhánh / PR: `claude/cua-tu-do` (xếp chồng trên `claude/cua-xref-bam` PR #94 — merge #91 → #92 → #93 → #94 → PR này)

## Người dùng yêu cầu
- "nâng cấp phần chuẩn hóa cửa có thể nhận tự do, độc lập các nét, layer, block khi người dùng chọn và quét qua cửa kể cả cửa đó không nhất thiết phải nằm trên tường mới
  nhận chuẩn hóa, có thể coi nó là cửa tự do"

## Người dùng đã chốt (spec `project/normalize.md` mục 3b)
- FD1-1: giữ cách quét nhận; NGHIÊM CẤM chuẩn hóa cửa làm hỏng tường (ảnh: cửa trượt trong khe, chuẩn hóa xong mất một đoạn tường).
- FD1-2: cửa không trong tường = block cửa tool đứng riêng (panel Cửa, Tag + bảng cửa, không vào mặt cắt / triển khai, tường giữ nguyên).
- FD1-3: (trả lời bằng ảnh "CỬA TRƯỢT + XẾP" trong khe) AI chọn đề xuất: cửa dọc + trọn trong thân một đoạn tường → khoét như cũ; còn lại → cửa tự do; không nối / gộp / xóa tường.

## Gốc lỗi "mất tường"
- `PlanDoors` gọi `XrefDoors.BridgeGap` → nối khe tường (xóa / gộp đoạn tường) để đặt cửa trong khe. Bỏ hẳn; BridgeGap chỉ còn để đọc khung đặt cửa trong khe.

## Đã làm
- Core `Walls/FreeDoors.cs`: `FreeDoor` (envelope `tpa.freedoor` v1), `Carrier` (tường mang ảo trong bộ nhớ → dùng đúng bộ dựng cửa trên tường), `Placed` (theo bản chèn,
  lật X = đổi đầu bản lề, lật Y = đổi phía mở, mã = ô cửa @ handle → bản COPY là cửa riêng), `LocalSymbol`, `Place`, `Guess` (khung đặt từ nét: cung cánh / cạnh dài),
  `InsideFrame`. `XrefDoors.AlongWall` / `FreeFrame`. Test `FreeDoorsTests` (11).
- Cad `Walls/FreeDoorEntities`. Module Tường: `WallRenderer.RenderFreeDoor` (giữ bản chèn, chỉ đổi định nghĩa + thuộc tính), `WallCommands.FreeDoors` (mini panel), đổi kiểu
  / mẫu cửa cập nhật cả cửa tự do, bảng thống kê cửa đếm cửa tự do, lệnh chuẩn hóa cửa (`DoorPlan.Free`, không AutoJoin, xóa nét khung / kính rời trong thân cửa tự do, layer
  khóa vẫn xóa được nét gốc). Module Dự án: Tag cửa / bảng cửa đọc cửa tự do (`WallByHandle` → tường mang ảo), đóng block tầng: cửa tự do theo vị trí.
- Tài liệu: spec mục 3b, CHANGELOG, plan, HANDOFF, F 1601–1608.

## Kiểm tra
- Test Core 2148 xanh. Build AutoCAD 2021 + 2025 xanh.
- cad-api-reviewer: sửa hết (bản COPY trùng mã khi Tag, lật Y, quét cửa tự do một lần cho mọi bảng, nét rời quanh block cửa tự do, layer khóa).
- AutoCAD 2021 thử riêng (thu nhỏ, bản sao file, script + LISP): 2 đoạn tường có khe + cửa lùa trong khe + cửa đi đứng riêng → `TPA_XREF_DOORS` → 2 cửa tự do (D305 rộng 1000
  giữa khe, D306 rộng 800), tường trước / sau GIỐNG HỆT, nét gốc xóa, hình block trùng nét gốc từng điểm; Tag cửa → 2 ký hiệu đúng chữ; MOVE + ⟳, ROTATE + ⟳ giữ chỗ / góc;
  COPY + Tag → ký hiệu riêng cho bản chép.
- CHƯA kiểm: mini panel Cửa trên cửa tự do (WPF), bảng thống kê cửa có cửa tự do, MIRROR, cửa block đối tác thành cửa tự do, cửa nằm ngang qua tường trên file thật → F 1601–1608.

## Còn lại
- Cửa tự do chưa vào mặt cắt / triển khai phòng; chưa đọc cửa tự do nằm trong xref ở file tổng; bộ áp file đối tác chưa nhận sửa cửa tự do; chưa có dim tạm Tab / dời dọc tường.
