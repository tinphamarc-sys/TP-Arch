# 2026-12-16 — Claude Code (PC, Opus 5.5) — Thử toàn bộ tool + tối ưu tốc độ (kế hoạch A–E)

Nhánh / PR: `claude/toi-uu-toc-do` (nền `main` ced0ae5 = 0.4.6), PR: xem HANDOFF.

## Người dùng yêu cầu
- "test thử 1 lượt hết các chức năng của tool, sau đó tối ưu hóa lại toàn bộ tool … mượt mà, nhẹ, không lỗi không giật lag … test trước rồi cho tôi xem kế hoạch".
- Duyệt kế hoạch: "đồng ý, làm 1 lượt xong hết a-e luôn, file thử dùng bản sao chép riêng ra, nghiêm cấm làm trên file gốc."

## Thử trước khi sửa (đo)
- Nhật ký 14 ngày trên máy người dùng: "Sau lệnh: xét bộ triển khai" 2586 lần, p90 1 s, max 2,8 s; đồng bộ 13 bộ tới 8,4 s (xét 1,9 s; không vẽ gì vẫn 1,5 s); bấm hình triển khai
  0,2–0,4 s; Cập nhật trần 2 s (tìm phòng 1,3 s); TAG_DOOR "đọc" 4,7 s (thực ra tính cả lúc rê chuột).
- Lỗi lặp trong log: dừng module walls lúc đóng AutoCAD (110 lần); bảng thống kê tường / cửa / phòng không tạo được trên bản vẽ mới (eNullObjectId — tái hiện 2/2);
  eWasErased ở bộ theo dõi sau lệnh / trục; `WallTrace` "Không dựng trọn được vùng"; `TempDimDisplay` vector độ dài 0.
- Chạy thử tự động bằng script trên bản vẽ trống (smoke: vẽ tường, cửa, cột, phòng, lưới, tag, dim, 3 bảng thống kê, triển khai phòng, MOVE / sync / U, ERASE / U, COPY…).
- Bản vẽ thật: CHỈ bản sao trong scratchpad (`kimton\pristine` → `work` mỗi lần chạy, xref đường dẫn tương đối trỏ bản sao). File gốc trên Google Drive chỉ được ĐỌC để chép.

## Đã làm
- **A — lỗi**: `ToolTables.Create` gọi `RecomputeTableBlock(true)` trước vân tay + `Fingerprints.EffectiveName` chặn id rỗng / đã xóa; `TransientPreview.Clear` không lấy
  TransientManager khi không có gì / AutoCAD đang đóng; `EnvelopeStore.ReadKey` trả null khi từ điển / bản ghi đã xóa; `RoomDeployWatcher.DeploysOf` bỏ đọc dữ liệu của đối tượng
  đã xóa (block xóa = mô hình đổi); `WallTrace.FreeRegions` hợp từng vùng khi hợp cả nhóm hỏng (test `WallTraceBrokenAreaTests` — mẫu tìm bằng thử ngẫu nhiên, đỏ trên code cũ);
  `TempDimDisplay` ngưỡng = `Tolerance.Length`.
- **B — đọc mô hình**: `ViewReader.RoomDeploys` / `RoomDeploySet` (qua block neo, 37 chỗ gọi đổi); `Services/ModelCache.cs` (`CacheModel` / `ForgetModel`, `ModelSnapshot`:
  phòng, tường, lưới, đồ, khối theo lưới, xref) — bật ở bộ theo dõi sau lệnh, lệnh đồng bộ, ⟳ (`UpdateAll`), Áp trần, `TPA_PERF`; `WallMargin` chỉ xét tường quanh phòng.
  ADR-0029.
- **C — bấm chọn**: đo cho thấy chỉ panel ký hiệu chậm (quét cả Model để tìm bộ) — B1 sửa; năm panel còn lại ~1 ms nên KHÔNG gộp bộ điều phối (đổi nhiều, lợi ít).
- **D**: lệnh đồng bộ xét trước bằng `doc.ReadOnly`, không bộ nào cần → không mở giao dịch ghi; Áp trần dùng `CacheModel`; TAG_DOOR / DOOR_BOARD ghi log "đọc" trước lúc người
  dùng rê chuột (số cũ gồm cả thời gian rê).
- **E**: lệnh `TPA_PERF` (`ProjectCommands.Perf.cs`, `PerfStats`, `CommandPlacements.Elsewhere`); bỏ 19 hằng tên lệnh chết trong `WallCommandNames` (TPA_QTO_*, TPA_3D_* trùng
  Project, TPA_SECTION…); pitfalls mục 16/12 (Table mới, đối tượng đã xóa, TransientManager lúc đóng, GetBlockReferenceIds, chạy thử script trên file thật).
- Bộ chạy thử (scratchpad, không vào repo): đóng hộp thoại Proxy Information, đặt cửa sổ AutoCAD thử ngoài màn hình, đo CPU khi treo.

## Kiểm tra
- `dotnet test tests/TPArch.Core.Tests`: 2375 xanh. Build module + Host cho AutoCAD 2021 và 2025: xanh.
- Trong AutoCAD thử (bản sao Kim Ton tầng 3: 12 bộ, 8254 đối tượng) — trước (build `main`) / sau:
  - xét 12 bộ: 1060 ms → 223 ms (`TPA_PERF`, cùng phiên, đã nóng); tìm bộ 9–95 ms → 9–17 ms; `TPA_PERF` không báo lệch giữa hai cách tìm bộ;
  - đồng bộ không có gì đổi: 1198 → 591 ms; đồng bộ vẽ lại 6 bộ: 3967 → 2759 ms (xét 1352 → 478);
  - đóng AutoCAD: bản cũ ghi "[ERR] Lỗi khi dừng module walls", bản mới không.
- Smoke bản vẽ trống (bản mới): 3 bảng thống kê mỗi lệnh +1 bảng (bản cũ +0 — lỗi); mọi bước còn lại chạy, log không lỗi. Bảng giữa màn hình (ELEVATION_VIEW, PLAN_VIEW,
  SHEET_NEW) không thử tự động được.
- Chưa thử được: bộ theo dõi sau lệnh (chạy lúc rảnh — script không có lúc rảnh), bấm ký hiệu bằng chuột thật → F 1800–1807.

## Còn dở / việc tiếp theo
- Vẽ lại một bộ ("dung" 100–420 ms / bộ) là phần chậm còn lại khi nhiều bộ cùng đổi — cần đo riêng bước dựng hình Core (`RoomDeployLayout`).
- B3 (chỉ xét bộ gần chỗ vừa sửa khi sửa tường / cửa) để sau: với ảnh chụp mô hình, xét mọi bộ đã còn ~20 ms / bộ.
