# 2026-10-26 — Claude Code (web) — Tương thích đối tác I8d: ký hiệu mặt cắt block động của công ty

Nhánh / PR: `claude/interop-i8d-section-symbols` (đặt trên `claude/interop-i8c-dynamic-symbols` PR #20 + gộp `claude/interop-i7c-fixes` PR #21), PR vào `main`.

## Người dùng yêu cầu
- "làm i8d" (sau khi hỏi bước tiếp theo).

## Đã làm
- Gộp PR #21 (sửa review I7c) vào nhánh — giải xung đột tài liệu (HANDOFF, mục F: dòng sửa review I7c đổi số thành F 391).
- Core: `Project/SectionCutBlocks.cs` — `SectionCutBlockMap` (block, tham số dài / lật, thuộc tính ký hiệu 1–2 đầu, phía nhìn khi chưa lật),
  `SectionCutBlocks.Suggest / Values / Attributes / Read / ToCutFields`; `ProjectModel.SectionCutBlock` (trường tùy chọn). Test `SectionCutBlocksTests`
  (608 xanh).
- Module Công trình:
  - `Services/SectionCutBlockRenderer.cs` (partial ViewRenderer): vẽ đường cắt = chính block động (thuộc tính, tham số), đổi qua lại với đường cắt
    tool, `CutGeometry` (dài / phía nhìn thật cho khung mặt cắt), `ReadCustomCut`.
  - `SectionRenderer`: CreateCut / UpdateCut / UpdateSection dùng block công ty khi có.
  - `ViewFrameSync.SyncCustomCut` (trong phiên), `ViewFramePartnerApplier` (tham số động đối tác), `SymbolEditSync` nhận tham số động của đường cắt,
    ⟳ bỏ qua tham số động sửa chưa quét (`ViewUpdater.HasPendingDynamic`).
  - Lệnh `TPA_SECTION_SYMBOL` + nút "✎ Ký hiệu cắt…" ở tab Khung nhìn.
- Tài liệu: spec interop "Ghi chú I8d"; `docs/user-guide/block-dong-mat-cat.md`; F 392–397; AGENTS.md; Project CLAUDE.md; HANDOFF; plan.

## Người dùng đã chốt (trong chat)
- Làm I8d trước khi thử máy (người dùng chọn).

## Kiểm tra
- Test Core: xanh (608). Build PR: xem check `release`. Người dùng thử AutoCAD: chưa (F 392–397).

## Còn dở / việc tiếp theo
- Chặng I đã code hết (I1 → I8d) — cần thử máy F 287 → 397 trước khi làm G1b.
- Tham số góc (Angle) của block công ty chưa ánh xạ (tool giữ như block).
