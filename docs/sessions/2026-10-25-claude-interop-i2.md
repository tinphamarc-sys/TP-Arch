# 2026-10-25 — Claude Code (web) — tương thích đối tác I2: tab Đối tác, bảng thay đổi, áp an toàn

Nhánh / PR: `claude/interop-i2` (đặt trên `claude/interop-plan` / PR #7), PR vào `main` (link trong chat cuối phiên)

## Người dùng yêu cầu
- "làm tiếp" sau I1 → I2 theo lộ trình đã chốt (spec interop Q2: bảng thay đổi, áp từng mục / áp hết, xung đột cảnh báo, không hỏng file).

## Đã làm
- Core:
  - `Interop/ChangeScanner.cs`: `ApplyStatuses`; `PartnerChange` thêm `Theirs`, `SourceFile`, `ApplyStatus`, `ApplyMessage`, `Field()`.
  - `Interop/ChangeLog.cs`: nhật ký `TPA_CHANGELOG`.
  - `Project/Annotations.cs`: `TagOverride` + `AnnotationSet.TagOverrides` (Order 7, có mặc định nên không tăng version), `TagIds`,
    `AnnotationRules.ToLocal`, `ApplyOverride`.
- Cad: `Interop/PartnerAppliers.cs` (`IPartnerApplier`, `PartnerAppliers`, `PartnerApplyResult`).
- Project:
  - `Services/TagPartnerApplier.cs`;
  - `AnnotationRenderer` vẽ tag theo `TagOverride` (vị trí, chữ, ẩn); `GridByHandle` thành internal;
  - đăng ký bộ áp ở `ProjectModule`.
- Partner:
  - tab `Views/PartnerView`;
  - bảng `Views/PartnerChangesDialog` + ViewModels;
  - `Services/PartnerState`, `PartnerApplyRunner`, `ZoomHelper`;
  - lệnh `TPA_PARTNER_CHANGES`; `TPA_PARTNER_SCAN` quét xong mở bảng.
- Abstractions `PaletteTabIds.Partner`; icon `partner` (`ShellIcons`).
- Tài liệu: spec interop (ghi chú I2, UNDO), test F 292–298, CLAUDE.md module Partner, HANDOFF, plan.

## Người dùng đã chốt (trong chat)
- Không có gì mới (làm theo Q2 đã chốt).

## Kiểm tra
- Test Core: 472 xanh. Lớp Cad biên dịch được trên máy ảo.
- Module Partner / Project có XAML → chờ check `release` của PR.
- Người dùng thử AutoCAD: chưa (F 287–298).

## Còn dở / việc tiếp theo
- I3: cửa / cửa sổ thành block reference riêng (tách khỏi block tường, tường khoét theo cửa) + thuộc tính + bộ áp. Rồi I4–I8, rồi G1b.
