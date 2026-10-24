# 2026-10-24 — Claude Code (web) — review tag R6b, chốt tag v2, làm T1

Nhánh / PR: `claude/r6b-tags-t1` (đặt trên `claude/r6b-dim-fixes`)

## Người dùng yêu cầu
- Gửi 2 ảnh thử `TPA_TAG_AUTO` (nhà 3 nhịp; ảnh 2 có đoạn T200), hỏi có cần ký hiệu riêng theo từng công ty không.

## Rà ảnh — thấy
- Đúng spec: mã kiểu trong khung, xoay theo tường; tag cửa phía không mở cánh.
- 12 tag T100 cho nhà 3 phòng (mỗi đoạn tường một tag); tag tường ngoài lúc trong lúc ngoài nhà (luôn bên trái chiều vẽ).
- Ảnh 2: đoạn T200 ngoài lệch mặt ngoài 50 mm so với T100 (người dùng cố ý vẽ để thử).

## Người dùng đã chốt (trong chat) — ghi ở spec `docs/specs/project/tags-v2.md` mục "Quyết định đã chốt"
1. Hai kiểu ghi Gọn (mặc định) / Đầy đủ, chọn được.
2. Tag tường ngoài luôn vào trong nhà.
3. Đổi kiểu tường ngoài → giữ mặt ngoài (T2).
4. (Mã T100 với tường dày 80: người dùng thiết lập nhầm, bỏ qua.)
5. Ký hiệu theo công ty + người dùng tự thiết kế ký hiệu có xem trước, lưu thư viện cá nhân (T3, T4).

## Đã làm (T1)
- Core `AnnotationRules.WallTags` (mặt tường liền, mã chủ đạo, phía trong nhà bằng tia), `TagModes`, `WallTagResult`,
  `AnnotationSet.TagMode` (`tagMode`, thiếu = compact), `PlanTitleLayout` có dòng ghi chú.
- Module: `FillTags` dùng `WallTags`; `TagNote` → ghi chú dưới tên khung mặt bằng; `TPA_TAG_AUTO` gõ K đổi kiểu ghi; tạo / cập nhật bộ dim
  hoặc tag đều vẽ lại khung mặt bằng của lưới.
- Checklist thử tay mục F 263–269; spec tags-v2 (T1–T4).

## Kiểm tra
- Test Core 383 xanh (thêm 8 ca T1, dựng lại 2 ảnh thử). Module AutoCAD chưa build được trên cloud — dựa vào `release` của PR.

## Còn dở / việc tiếp theo
- Người dùng thử mục F 263–269 (269: dim trong bản vẽ kịch bản có bị XCLIP cắt không).
- T2, T3, T4 (spec tags-v2); G1b.
