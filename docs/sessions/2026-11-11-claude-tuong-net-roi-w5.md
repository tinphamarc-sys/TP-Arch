# 2026-11-11 — Claude Code (Opus 5.5) — Tường nét rời W5a: sửa đỉnh nét tim + dọn I4

Nhánh / PR: `claude/tuong-net-roi-w5` (tách từ `claude/tuong-net-roi-w4b` 2631c07), https://github.com/tinphamarc-sys/TP-Arch/compare/main...claude/tuong-net-roi-w5

## Người dùng yêu cầu
- "làm w5" (sau khi W4b được giao).

## Người dùng đã chốt (trong chat, hỏi từng câu)
1. Lớp trát: **vùng kín, KHÔNG hatch** (đề xuất được chọn).
2. Sửa đỉnh nét tim bằng AutoCAD thường: **nét tim mới = đường vẽ tường** (kể cả thêm / bớt đỉnh, cung), cửa giữ chỗ, lỗi → trả về như cũ + báo.
- Ghi vào spec `docs/specs/walls/wall-loose.md` "Ghi chú W5". Chia W5a (nét tim + dọn I4 — phiên này) / W5b (trát thành vùng kín — lớn, làm sau).

## Đã làm (W5a)
- Core `Walls/WallAxisEdits.cs` (`Drawn`, `Matches`, `Apply`) + test (10); `WallRegionChanges.Describe` thêm "Đường vẽ: n → m đỉnh".
- Cad `WallEntities.CarrierVertices`, `ReadRaw`, `CarrierScale`, `VertexEdit` (+ `CarrierVertexEdit`); `Fingerprints.CaptureCarrier` bỏ tư thế khi nét tim bị sửa đỉnh.
- Module Tường: `OpeningRefScanner.AxisEdit` + `NeedsSync`; `TPA_OPENING_SYNC` bước 0b; `WallRegionPartnerSource` dòng nét tim (trước dòng vùng).
- Dọn I4: bỏ `WallObjects.BlockName` / `AttributeValues` / `WallAttributeTags`, `WallSync.ApplyAttributes` (+ 8 test); sửa thuộc tính block tường cũ → không áp + báo.

- Reviewer (cad-api-reviewer) — đã sửa: MIRROR / REVERSE nét tim bị nhận nhầm là sửa đỉnh; gõ đồng bộ tay sau khi kéo vùng thì bước nét tim kéo ngược sửa vùng; SCALE
  làm tường co giãn; STRETCH bắt cả mốc làm cửa trượt — sửa một lần bằng `WallAxisEdits.Matches` (so với dữ liệu GỐC qua phép dời / lật của mốc) + `VertexEdit` dùng
  chung (phiên, quét đối tác, vân tay).

## Kiểm tra
- Test Core: 1199 xanh (bỏ 8 test hàm đã xóa, thêm 11). Build 2021 + 2025 xanh.
- AutoCAD 2021 (kịch bản): đồng bộ tay sau ⟳ không báo sai; kéo đỉnh cuối 6000 → 7000; thêm đỉnh; dồn về một điểm (trả về + báo); quét file đối tác có nét tim bị kéo đỉnh
  → "Dài: 6000 → 7000", Áp hết đúng. Sau sửa review: MIRROR / REVERSE không báo, SCALE → báo + trả về, đẩy mặt vùng + đồng bộ tay không bị kéo ngược.
- Chưa kiểm trong AutoCAD: cửa giữ chỗ khi kéo đầu tường có cửa (có test Core), sửa thuộc tính block tường cũ. Người dùng thử F 840–845.

## Còn dở / việc tiếp theo
- W5b: lớp trát thành vùng kín không hatch + đọc lại khi kéo mặt trát.
