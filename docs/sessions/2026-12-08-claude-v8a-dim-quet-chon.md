# 2026-12-08 — Claude Code (Opus 5.5) — V8a Dim quét chọn

Nhánh / PR: `claude/v8-chu-thich` (xếp chồng trên `claude/v7c-block-tai-cho` PR #87 ← #86 ← #85 ← #84 ← #83) — PR #88 https://github.com/tinphamarc-sys/TP-Arch/pull/88

## Người dùng yêu cầu
- "làm tiếp các kế hoạch V" → chặng V8 (Chú thích: Cos / Dim / Tag / Ký hiệu). Chặng mới chưa có spec → hỏi từng câu trước khi viết spec.

## Người dùng đã chốt (trong chat — ghi ở spec `docs/specs/project/annotate-free.md` bảng "Các lựa chọn đã chốt")
- V8-1 Dim lấy phạm vi: **Quét chọn vùng**.
- V8-2 Sửa tường / cửa sau khi dim: **Tự theo, giữ chỗ sửa tay** (mini panel Đồng bộ | Riêng).
- V8-3 Tag: **Cả hai** (quét chọn cả vùng + bấm từng cái).
- V8-4 Mẫu ký hiệu bấm từ CAD: **Tự đoán, sửa trên panel**.
- V8-5 Nét CAD chưa chuẩn hóa: **Dim được, Tag gõ mã tay**.

## Đã làm (V8a)
- Core: `AnnotationRules.FreeDimChains` (dùng chung `SideRows` với dim tự động đã duyệt), `Project/DimRegions.cs` (`DimRegion`, `DimRegionSet`, `DimRegionRules`: AxisStations,
  Wanted, WholeMove, Reconcile, Shape, ChangedDims / BulkChange / CommonTurn / Rebase / SameSize, Touched, Adopt…); test `DimRegionsTests`.
- Module Công trình: `Commands/ProjectCommands.DimRegions.cs` (`TPA_DIM_AUTO` viết lại, `TPA_DIM_SYNC_AUTO`, `TPA_DIM_SET_EDIT`), `Services/DimRegionRenderer.cs` (partial
  ViewRenderer), `DimRegionStore`, `DimRegionWatcher`, `DimRegionPanelHost`, `ViewModels/DimSetQuickViewModel`, `Views/DimSetQuickPanel`; `ViewUpdater.UpdateAll` gọi
  `SyncFollowingDimRegions`; `CommandPlacements` (nút "Dim", hai lệnh mới ở `Elsewhere`).
- Sau khi hai agent soát (cad-api-reviewer, ui-reviewer) — sửa: Mở / Trả block tầng làm mất bộ dim (thành viên gồm cả nội dung block), `UpgradeOpen` trên layer khóa, ROTATE /
  MIRROR / SCALE cả hình sinh hai bộ dim (nhận lại khi xoay; không nhận được → giữ nguyên + Riêng), chặn lúc REFEDIT / BEDIT, vân tay theo handle layer / kiểu dim, sửa ngoài lệnh
  (Properties / LISP), try/catch mọi handler sự kiện, dựng lưới một lần mỗi lượt; panel: Gốc vào ▸ Nâng cao, thứ tự ô phía, chú thích rê chuột.
- Tài liệu: spec annotate-free ("Kết quả V8a"), annotations.md (ghi chú đầu file), plan, free-drawing, HANDOFF, CHANGELOG, glossary, F 1507–1535, pitfalls (5 bài học), CLAUDE.md
  module Công trình.

## AI tự chốt (ghi ở spec — cần người dùng duyệt khi thử)
- Nét CAD chưa chuẩn hóa: chỉ lấy điểm đầu nét / đỉnh / khung block (không ghép khối tường tạm như bản nháp).
- Tool không tự sửa đoạn thò trục khi dim (mục 29, 34).
- "Gốc" nằm trong ▸ Nâng cao; nút trên tab tên "Dim".
- MIRROR / SCALE cả hình kèm dim: giữ nguyên + chuyển Riêng + báo, thay vì cố vẽ lại.

## Kiểm tra
- Test Core: xanh (2083). Build 2021 + 2025: xanh.
- AI chạy trong AutoCAD 2021 thử riêng (script + LISP, bản vẽ trắng; thiết lập người dùng sao lưu / trả lại): dim tường + nét CAD, quét lại không trùng, U; chuỗi tự theo
  (MOVE tường → đồng bộ tường → đồng bộ dim), dim sửa tay giữ, dim đã xóa không vẽ lại, dời cả hình, dời hình để dim lại, một U lùi cả chuỗi; lưới 2 trục; UCS 30°; ⟳ sau
  `entmod`; ROTATE 30° cả hình + dim (giữ 20 / 20 dim), MIRROR (giữ nguyên, không vẽ đè), layer dim khóa. Thời gian: quét lần đầu 140–170 ms, tự theo 2–30 ms.
- CHƯA kiểm trong AutoCAD: mini panel Bộ dim + `TPA_DIM_SET_EDIT`, bấm dim → panel / Esc, cửa trên tường thật, cột, block tầng, thay bộ dim cũ theo lưới, Properties, REFEDIT,
  Ctrl+Y, lưu mở lại → F 1507–1535. Người dùng thử: chưa.

## Còn dở / việc tiếp theo
- V8b Tag (spec annotate-free mục 2) + dọn nhánh `dims: true` của `CreateAnnotations`; V8c mẫu ký hiệu bấm từ CAD + Ghi cos block mẫu chung; rồi V9, V2b.
- Để sau của V8a: dim quạt / cung, dim xiên theo nhóm trục xiên, bản vẽ kịch bản chép bộ dim mới, khoảng chừa tên mặt bằng dưới bộ dim mới, MIRROR / SCALE nhận lại hẳn.
