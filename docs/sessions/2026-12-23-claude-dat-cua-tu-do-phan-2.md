# 23/12 — Claude — Đặt cửa tự do, phần 2 (cửa trên nét CAD / xref)

Nhánh `claude/dat-cua-tu-do` (PR #154). Người dùng: "tiep" (sau phần 1).

## Đã làm

- Core `Walls/RawWalls.cs`: `RawSegment`, `RawWall` (tim, dày, các nét + lệch, mặt trái / phải, `Cuttable`, `Key`), `RawWallIndex.Find(point, reach)` (lưới 1 m, cặp song song 40–600,
  đoạn chung ≥ 100, con trỏ trong cặp → mỏng nhất, gộp nét trát ≤ 30), `RawWalls.ToWall` (tường bộ nhớ căn giữa, cửa tự do có sẵn → ô cửa).
- Core `Walls/RawDoorCuts.cs`: `RawDoorMark` (XData: s / p / c / j, `Moved` bỏ qua xoay 180°), `RawDoorCuts` (SplitLine / SplitOpen / OpenClosed / Reverse / JoinLines / JoinOpen / Close /
  Jambs). Test `RawWallsTests` (17).
- Module Tường: `Services/RawLines` (nguồn nét + cửa tự do có sẵn), `Services/RawDoorCutter` (Cut / Restore theo hình / NeedsSync / Sync / Refresh / BeforeErase; má cửa dấu `TPA_CUA_MA`);
  `WallCandidate.FromRaw` + `Raw / RawSources`; jig `RawLookup` (sau tường tool); `AddOpening` bỏ chặn "chưa có tường TP-Arch", đọc lại nét sau mỗi lần cắt (`rawPlacements`);
  `Place` → `PlaceRaw` (block cửa tự do + cắt). Hook: `OpeningRefScanner.NeedsSync`, `WallCommands.Sync`, `FreeDoorQuickEdit` (xóa / vẽ lại), `UpdateFreeDoors`.
- Tài liệu: spec door-free-place (phần 2), opening.md, CHANGELOG, plan CTD, HANDOFF, F 2051–2060.

## Kiểm

- `dotnet test tests/TPArch.Core.Tests`: 2810 xanh. Build AutoCAD 2025 + 2021 xanh.
- CHƯA thử trong AutoCAD (F 2051–2060) — phần đọc / ghi nét, XData trên block đã xóa, đồng bộ sau MOVE / COPY / ERASE chỉ kiểm được trong AutoCAD.

## Lưu ý cho AI sau

- Trả nét tìm theo HÌNH (đầu nét đúng chỗ hở, thẳng hàng) — handle trong dấu chỉ là gợi ý; nhiều cửa trên một nét gỡ thứ tự nào cũng đúng (test `Two_Doors_On_One_Line_Heal_In_Any_Order`).
- Tách nét: Line mới dựng bằng `SetPropertiesFrom` (không Clone); polyline Clone khi KHÔNG có extension dictionary. Không gọi `tr.AppendTo` cho nét người dùng (nó đặt lại độ giãn nét).
- Phần 3 (cửa đứng riêng ở chỗ trống, tự gắn tường vẽ sau): `RawDoorMark` rỗng đã có nghĩa "cửa đặt bằng Đặt cửa, chưa nằm trên nét" — có thể dùng lại.
