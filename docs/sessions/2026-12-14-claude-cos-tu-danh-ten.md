# 2026-12-14 — Claude — Trục cos: tự đánh tên, Bảng cao độ của bộ, COPY / dời đổi cos

**Nhánh:** `claude/cos-dim-ao` (cùng PR #109 với phần nét / grip / dim ảo — xem `2026-12-14-claude-cos-dim-ao.md`)

## Yêu cầu

Ảnh mini panel trục cos Riêng ("cos riêng", Tầng 2, nút Bảng cao độ):
"bên cạnh ô cạnh trên có nút kiểm để tên tầng tự động nhảy lại, ví dụ thêm tầng tự do bằng cách coppy, tên tầng nhảy lại, bảng cao độ trong minitab chưa đồng bộ với hệ đang chọn".

Hỏi 2 câu (AGENTS — chức năng mới):
1. Luật đánh tên → **Như Bảng cao độ** (Tầng 1, 2… từ dưới lên, Mái trên cùng, Hầm dưới ±0.000, Nền giữ).
2. Bộ mới có bật sẵn → **Luôn bật sẵn**.

Bảng cao độ của bộ: theo cách bảng đầy đủ của lưới Riêng đã có (không hỏi).

## Gốc

- Không có cờ / luật đánh tên cho trục cos.
- COPY một trục cos lên / xuống: `AdoptCopy` giữ `Cos` của bản gốc. Bản chép hiện chữ cos cũ và ±0.000 lệch nên rơi khỏi bộ (bộ nhận theo hình, `LevelSets`).
- MOVE / grip giữa một trục: cos cũng không đổi. F 1695 phiên trước ghi "cos đổi theo" là sai, đã sửa câu.
- Nút Bảng cao độ trên panel luôn gửi `TPA_LEVELS_FORM`, tức bảng tầng của dự án, không phải bộ trục đang chọn.

## Đã làm

- Core:
  - `LevelAxis.AutoName` (trường thêm, trục cũ = tắt).
  - `LevelAutoNames` (`For`, `Names`).
  - `LevelSets.CopyShift`.
  - Test `LevelAutoNamesTests` (7).
- Module:
  - `LevelAxes.SetOf` / `FrameLines` / `ReachAt100` / `ReachOf`, dời từ `ProjectCommands`. `SetOf` trả đúng bản trục đang sửa.
  - `LevelAutoNaming` (`Renumber`, `RenumberAll`).
  - `LevelAxisSync`:
    - `CopyShifts`: chép trong cột → cos mới; chép cả bộ / ngang / ra ngoài cột → giữ.
    - `MoveShifts`: dời nguyên một trục Riêng trong cột → cos mới; dời cả bộ → giữ.
    - Cuối mỗi lần đồng bộ gọi `RenumberAll`.
  - `TPA_LEVEL_AXIS_EDIT`:
    - patch `AutoName` áp cho cả bộ;
    - đổi tên / cos trục Riêng của bộ Tự đánh → đánh lại;
    - gõ tên bị đánh lại → báo.
  - Cờ Tự đánh khi tạo:
    - Vẽ cao độ Riêng (cả ★) bật sẵn.
    - Quét: bật sẵn; quét thêm vào bộ có sẵn thì theo bộ.
    - Cos đơn theo bộ bên cạnh; đứng riêng = tắt.
    - `CreateLevelAxes` gọi `RenumberAll`.
  - Bảng cao độ của bộ:
    - `LevelAxisPanelHost` gửi target.
    - `TPA_LEVELS_FORM` → `EditLevelSet` (`ProjectCommands.LevelSetTable.cs`).
    - `LevelsDialogViewModel(setMode)`: kiểm chỉ trùng cos. Dialog bỏ cột dầm / cao tường / tầng đang vẽ.
  - Panel: ô "Tự đánh" (`AutoName`, chỉ hiện khi Riêng).
- Tài liệu:
  - Spec free-drawing mục "Tự đánh tên + Bảng cao độ theo bộ đang chọn".
  - F 1698–1705 (sửa câu F 1695).
  - Glossary ("Tự đánh", "Hệ / bộ trục cos").
  - CHANGELOG, HANDOFF, plan.

## Đã thử

- `dotnet test` 2240 xanh; build 2021 + 2025.
- AutoCAD 2021 thử riêng: AutoCAD người dùng đang mở (PID 3396) — không đụng. DLL thử ZzLv2 thêm các lệnh:
  - `ZZ_L2_AUTO` / `_NAME`: panel thật, chặn panel tự gửi lệnh kèm Esc vì nó ngắt kịch bản.
  - `ZZ_L2_COPY` / `_SETCOPY` / `_MOVE` / `_SETMOVE` / `_ERASE`: DeepClone / TransformBy rồi gọi thẳng `LevelAxisSync.Sync`. Kịch bản không chạy lệnh tự gửi theo sau, nên đây là thử logic đồng bộ chứ không phải đường sự kiện.
  - `ZZ_L2_TABLE`: mở bảng thật, điều khiển qua `Window.Loaded`.
- Kết quả, trên Cos đơn 4 trục:
  - Bật Tự đánh → Tầng 1–4.
  - Tên "Mái" cho trục trên cùng → giữ.
  - Gõ "Tầng 9" cho trục giữa → trả về + báo.
  - COPY trục 3600 lên 1650 → cos 5250 "Tầng 3"; trục trên thành Tầng 4, Mái giữ.
  - ERASE trục giữa → liền số.
  - Bảng của bộ (tiêu đề đúng, 4 dòng): đổi tên dòng 3600, xóa dòng 5250, thêm tầng trên → trục 5250 mất, thêm trục 16800. Tên đánh lại: Mái lên trên cùng, "Lầu 2" trả về + báo.
  - Cos đơn trên Mái → trục mới là Mái.
  - Dời một trục +8000 → cos 11600, tên đổi chỗ.
  - Dời cả bộ +500 → giữ cos.
  - Chép cả bộ sang phải → giữ cos + tên.
  - Ảnh in đúng.

## Chưa kiểm / để sau

- Phần cần thao tác bằng chuột / bàn phím thật → F 1698–1705:
  - ô Tự đánh trên panel thật;
  - COPY / MOVE / grip giữa qua lệnh AutoCAD thật (đường sự kiện + lệnh theo sau);
  - bảng thật bấm tay.
- Dời trục Đồng bộ lên xuống chưa đổi cos tầng trong Bảng cao độ.
- "Tạo nhanh" trong bảng của bộ = xóa + vẽ lại mọi trục, nên ký hiệu đã dời tay về chỗ mặc định.
- Bộ Riêng chưa có nút đưa ngược vào Bảng cao độ dự án.
