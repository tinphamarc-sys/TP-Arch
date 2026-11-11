# 2026-11-11 — Claude Code (Opus 5.5) — Tường nét rời W4b: file đối tác gửi lại

Nhánh / PR: `claude/tuong-net-roi-w4b` (tách từ `claude/tuong-net-roi-w4` d77bb93), https://github.com/tinphamarc-sys/TP-Arch/compare/main...claude/tuong-net-roi-w4b

## Người dùng yêu cầu
- "đã test oke, làm bước tiếp theo" (W4 thử OK F 826–833 → W4b: file đối tác + mục "chưa hiểu" ở bảng Thay đổi).

## Người dùng đã chốt (trong chat, hỏi từng câu)
1. Bảng Thay đổi: **mỗi tường một dòng** (không phải mỗi vùng một dòng).
2. **"Áp hết" gồm cả dòng chưa hiểu** (file đang mở: vẽ lại vùng theo tường; file đối tác: tường của bạn giữ nguyên) — không theo đề xuất "Áp hết bỏ qua".
- Đã ghi vào spec `docs/specs/walls/wall-loose.md` "Ghi chú W4b".

## Đã làm
- Core: `Walls/WallRegionChanges.cs` — `WallRegionBatch.Decide` (quyết định nhiều vùng, dùng chung với `TPA_OPENING_SYNC`), `WallRegionPatch`, `WallRegionChanges`
  (`Describe` dòng bảng, `SameShape`, `Merge`); `PartnerChange.Payload`; `BimKinds.WallRegion`. Test `WallRegionChangesTests` (9).
- Cad: `Fingerprints.CaptureCarrier` + `ScanModel` quét nét tim; `IPartnerChangeSource` / `PartnerChangeSources`.
- Module Đối tác: `PartnerScanner` gọi nguồn thêm trong `Scan` / `ScanSelf`.
- Module Tường: `Services/WallRegionPartner.cs` (nguồn + bộ áp dòng "Vùng tường"), `WallPartnerApplier.ApplyRegionPatch` (+ tự trim `WallCommands.JoinChanges` tách
  từ `Rejoin`), nét tim bị xóa trong file đang mở → vẽ lại vùng các tầng chứa tường đó, dọn cửa bản COPY nét tim; `WallRegionScanner.WallIdsByLevel`; `SyncRegions` dùng `WallRegionBatch`.

- Reviewer (cad-api-reviewer) — đã sửa: xung đột so TOÀN BỘ dữ liệu tường (trừ chỗ nối / handle cửa) — trước chỉ so hình nên áp đè cửa / cao / kiểu bạn sửa sau khi gửi;
  tự trim bỏ bản COPY trùng mã; nét tim bị xóa chỉ vẽ lại tầng có vùng chứa tường đó (mọi Model / Layout); không lặp dòng "vùng bị xóa"; nhận bản sao cần bản gốc còn
  + cùng mã; ghi chú dòng chưa hiểu nói rõ áp dòng khác cùng tầng cũng vẽ lại.

## Kiểm tra
- Test Core: 1197 xanh. Build 2021 + 2025 xanh.
- AutoCAD 2021 (kịch bản + UI Automation chỉ trên PID AutoCAD thử, bấm "Áp hết" / "Đóng" của bảng):
  - quét file đang mở: đẩy mặt + kéo lệch → 2 dòng; Áp hết → dày 80 → 130 (tim −25), vùng lệch vẽ lại;
  - quét file đối tác (SAVEAS bản đối tác trong scratchpad, sửa + lưu; UNDO; SAVEAS bản của tôi): MOVE nét tim 300 + đẩy mặt + kéo lệch → 3 dòng; Áp hết → tường dời 300,
    dày 130, tường kia giữ.
- Chưa kiểm trong AutoCAD: xung đột (bạn cũng sửa sau khi gửi — có test Core `SameShape`), vùng bị ERASE trong file đối tác đã lưu, Ctrl+Z sau Áp hết. Người dùng thử
  F 834–839.

## Còn dở / việc tiếp theo
- W5: sửa đỉnh nét tim (PEDIT / grip của đối tác), lớp trát thành polyline kín + hatch, dọn I4.
- Dòng nét tim ("Tường — Vị trí …") chưa có tên tường (vân tay nét tim không ghi tên) — có thể thêm sau.
