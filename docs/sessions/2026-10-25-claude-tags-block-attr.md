# 2026-10-25 — Claude Code (web) — ký hiệu tag: sửa theo ảnh thử + block có thuộc tính

Nhánh / PR: `claude/tags-v3-block-attr` (từ `main` sau PR #5), PR vào `main` (link trong chat cuối phiên)

## Người dùng yêu cầu
- Hai ảnh thử bảng Ký hiệu tag. Yêu cầu:
  1. review và sửa;
  2. thêm hình tam giác;
  3. cỡ chữ chỉnh riêng từng dòng;
  4. bỏ "Block công ty" — ý là một chỗ để tự tạo, điều chỉnh, lưu vào thư viện cá nhân từ ký hiệu mẫu;
  5. từ giờ ký hiệu của tool nên là block có thuộc tính, để đối tác không có TP-Arch vẫn sửa được thông số.
- Hỏi cách merge PR → đã ghi các bước vào `docs/HUONG-DAN-QUY-TRINH.md` mục ③ (PR #5).

## Đã làm
- Lỗi thấy trên ảnh:
  - viên thuốc xem trước có hai cung lõm vào, cắt chéo nhau (WPF SweepDirection ngược) → sửa;
  - số "1200x1500" sát vòng tròn → ước bề rộng chữ 0,8 × cao (trước 0,75);
  - ô Tên vẫn ghi "Mẫu tool…" khi đã sửa → sửa mẫu tool thì tự đổi tên thành "Ký hiệu <loại> của tôi".
- Core `Settings/TagSymbols.cs`:
  - hình `triangle`; `lineScales` (cỡ chữ từng dòng; `textScale` cũ nhân vào rồi về 1);
  - bỏ `block` / `drawnScale` / `AttributeTemplate`;
  - `TagRowContent` / `TagRowLayout`, `Rows`, `Tokens`, `AttributeFor` (tên + lời nhắc thuộc tính), `BlockName` (FNV theo hình);
  - `Layout` theo cỡ từng dòng, thêm tam giác.
- Core `Project/Annotations.cs`: `AnnotationSet.TagHandles`, `TagItem` + `AnnotationStorage.TagItems` (`tpa.tag`), `AnnotationRules.ToWorld`;
  `ScenarioViews` xếp `tpa.tag` vào Chú thích.
- Module Project:
  - `AnnotationRenderer.FillTags / EraseTags / InsertTag / EnsureTagBlock`: tag là block có thuộc tính đặt riêng ngoài Model, block neo
    để trống;
  - `ScenarioRenderer` chép tag theo gridHandle;
  - bỏ nạp block công ty.
- Module Settings: bảng mới (1. tạo từ mẫu → 2. chỉnh + cỡ từng dòng → 3. lưu); bỏ Lấy block; lệnh `TPA_TAG_SYMBOLS` gọn lại.
- Tài liệu: ADR-0010, AGENTS.md nguyên tắc giao diện 10, spec tags-v2 T3 / T4, test F 276–286, HANDOFF, plan, CLAUDE.md module.

## Người dùng đã chốt (trong chat)
- Bỏ block công ty. Bảng là chỗ tự tạo / chỉnh / lưu thư viện cá nhân từ ký hiệu mẫu (spec T4).
- Ký hiệu tool từ giờ là block có thuộc tính (ADR-0010, AGENTS.md).
- Thêm tam giác; cỡ chữ từng dòng (spec T3).

## Kiểm tra
- Test Core: xanh (423).
- Module: chờ build `release` của PR (máy ảo Linux không build được WPF).
- Người dùng thử AutoCAD: chưa (F 276–286).

## Còn dở / việc tiếp theo
- Chưa kiểm chứng trong AutoCAD: `AttributeReference.AdjustAlignment` sau khi điền chữ, `AttributeDefinition` căn giữa. Đúng thì ghi
  api-cheatsheet.
- Ký hiệu cos, bóng trục, tag phòng, khung tên → block có thuộc tính khi sửa tới.
- Sau đó G1b.
