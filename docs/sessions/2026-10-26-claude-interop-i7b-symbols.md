# 2026-10-26 — Claude Code (web) — Tương thích đối tác I7b: đường cắt, khung mặt cắt, vùng trích, khung trích đoạn

Nhánh / PR: `claude/interop-i7b-symbols` (đặt trên `claude/interop-i7-symbols`, PR #13), PR vào `main`.

## Người dùng yêu cầu
- "tiep theo" sau I7a → I7b theo lộ trình spec interop.

## Đã làm
- Chia lại: I7b = mặt cắt / mặt đứng + trích đoạn; bóng trục + bảng thống kê / danh mục dời sang **I7c** (spec interop, plan, HANDOFF).
- Core:
  - `Project/SymbolObjects.Views.cs`: tiền tố `TPA_DUONG_CAT_ / TPA_MAT_CAT_ / TPA_VUNG_TD_ / TPA_TRICH_DOAN_`, thuộc tính `ViewSymbolAttributeTags`
    (TEN_MAT_CAT, TEN_MAT_CAT_2, TEN_TRICH_DOAN), mã BIM `<mã>/cut`, `<mã>/callout`, `ApplyCutName / ApplyCalloutName / ApplySectionTitle /
    ApplyDetailTitle`; `SymbolObjects.ApplyPlanTitle` dùng chung `ApplyTitle`.
  - `BimKinds.SectionCut / Section / Callout / Detail`. Test `ViewSymbolObjectsTests` (550 test xanh).
- Module Công trình:
  - `SectionRenderer` / `DetailRenderer`: block có tên (`ToolBlocks.Create / Prepare`) + thuộc tính + vân tay; tên bản vẽ dưới khung dùng chung
    `ViewRenderer.AddTitle` (TEN_BAN_VE / TY_LE); khung trích đoạn xóa block ẩn danh nét chép cũ trước khi Prepare (bản COPY giữ của nó).
  - `ViewFrameSync` (gọi từ `SymbolEditSync`): sửa chữ → dữ liệu + khung đi kèm vẽ lại; dời → vân tay mới; COPY → bỏ bản sao.
  - `ViewFramePartnerApplier` (đăng ký 4 loại ở `ProjectModule`).
  - `ViewUpdater.UpdateAll`: bỏ qua 4 loại có chữ sửa chưa quét; dọn block thừa sau cùng.
- Module Đối tác: block 4 tiền tố mới không vân tay → loại tương ứng.
- Tài liệu: spec interop "Ghi chú I7b" + bảng; AGENTS.md; Project CLAUDE.md; F 345–351; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- Không có quyết định mới.

## Kiểm tra
- Test Core: xanh (550). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 345–351).

## Còn dở / việc tiếp theo
- Đường cắt / vùng trích chưa là block động (lật, độ dài kéo grip) — I8.
- Co giãn đường cắt / vùng trích trong file đối tác (quét file gốc) → bỏ qua + báo.
- I7c: bóng trục (TEN_TRUC), bảng thống kê / danh mục.
