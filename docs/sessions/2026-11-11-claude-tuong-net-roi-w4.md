# 2026-11-11 — Claude Code (Opus 5.5) — Tường nét rời W4: sửa vùng gộp bằng lệnh AutoCAD → tường

Nhánh / PR: `claude/tuong-net-roi-w4` (tách từ `claude/tuong-net-roi` f74cfa4), https://github.com/tinphamarc-sys/TP-Arch/compare/main...claude/tuong-net-roi-w4

## Người dùng yêu cầu
- "w1 -3 đã test oke" → "làm tiếp" (W4 của spec `docs/specs/walls/wall-loose.md`).

## Đã làm
- Core: `WallRegionEdits` (vòng như tool vẽ có cung, dời / xoay cả vòng, mặt tường phải dời đều), `WallRegionApply` (vùng sửa → bản sao tường: dời / xoay, bề dày,
  dời ngang, kéo đầu; tường còn mảnh ở vùng khác chưa sửa → không hiểu; `SameResult` so kết quả một tường ở nhiều vùng). Test `WallRegionApplyTests` (17).
- Cad: thẻ vòng `TPA_VUNG_TUONG` thêm handle chính nó / biên ngoài / số vòng (`TagRegion`, `RegionLoopTag`); `EditSync.Mark` theo dõi vòng vùng, bỏ qua lệnh TPA_
  trước khi đọc XData; `CarrierMap` bỏ phép biến đổi không cứng.
- Module Tường: `Services/WallRegionScanner` (chỉ Model / Layout), `WallCommands.Sync.cs` `SyncRegions` (hai lượt: tính hết → xung đột → áp), `WallRenderer.Keep`
  (giữ hình không hiểu trừ khi tường tầng đó đổi; cảnh báo đúng theo kết quả), `TouchLevel`; `OpeningRefScanner.NeedsSync` thấy vùng bị sửa; `WallItem.Wall` gán được.
- Reviewer (cad-api-reviewer) hai lượt — đã sửa: mặt tường bị T chia, tường nhiều vùng, xung đột giữa vùng, phép biến đổi không cứng, chỉ Model / Layout, giữ hình
  trong cùng lệnh, chủ vùng lọc theo không gian + tầng, chi phí `Mark`; lượt 2: `SameResult` đọc nhầm mẩu số trong GUID ("5e412" tràn số trên net48), vùng không
  áp được chặn vùng khác đổi cùng tường (lặp), `TouchLevel` / nét tim bị xóa buộc vẽ lại cả tầng đang giữ hình, scanner đọc envelope mỗi không gian một lần.

## Người dùng đã chốt (trong chat)
- (từ 10/11, ADR-0021) không hiểu → giữ hình người dùng vẽ, báo. Không có kiểu cùng bề dày → tường thành thông số riêng + ghi chú (ghi spec "Ghi chú W4").

## Kiểm tra
- Test Core: 1188 xanh. Build 2021 + 2025 xanh.
- AutoCAD 2021 thử bằng kịch bản (`thu-song-song.ps1 -Script`): đẩy mặt 50 → dày 80 → 130; MOVE vùng → tường dời; MOVE mọi vùng → mọi nét tim dời đúng 500, không
  báo xung đột giả (lần đầu có — sửa bằng `SameResult`); mảnh tường bị cửa chia → giữ hình + cảnh báo; ERASE / COPY vùng → vẽ lại; lệch đỉnh giữ qua hai lần đồng bộ;
  ⟳ → về theo dữ liệu. Người dùng chưa thử: F 826–833.
- Lúc đầu phiên thử COM `GetActiveObject` bắt vào AutoCAD của người dùng (đang ở tab Start, không có bản vẽ, không chạy gì) → bỏ COM, chỉ dùng script.

## Còn dở / việc tiếp theo
- W4b: file đối tác gửi lại (tab Đối tác "Quét file đang mở" + `WallPartnerApplier` cho vùng gộp), mục "chưa hiểu" ở tab Thay đổi (Áp / Bỏ qua).
- W5: dọn I4, lớp trát thành polyline kín, sửa đỉnh nét tim bằng PEDIT / Properties.
