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

## Lần 2 (cùng ngày) — ảnh thử dim / tag mới + bản vẽ mẫu của người dùng

Người dùng yêu cầu:
1. Dim theo chuẩn bản vẽ kiến trúc VN: nằm BÊN TRONG bóng trục (như bản vẽ mẫu), dim qua cửa còn lỗi, lớp trong cùng phải dim được tường
   bên trong.
2. Tag Đầy đủ làm mặc định. 3. Tách tag cửa và tag tường thành 2 nút. 4. Review ảnh bản vẽ kịch bản (kích thước, nội thất).

Rà ảnh: dim vẫn ngoài bóng trục; đoạn "50" lẻ ở góc (tường góc không nối: tường dưới bắt đầu x = 0, tường đầu hồi chiếm −50…50); số
"50" và "1183" dính nhau; lớp chi tiết thiếu tường trong; bản vẽ kịch bản kích thước: dim bị XCLIP cắt gần hết (xác nhận nghi ngờ); khung
XCLIP hiện viền; nhãn khung tên thành vạch trắng khi zoom xa (nghi hiển thị chữ nhỏ); bản kịch bản kiểu Gọn thiếu ghi chú.

Đã làm (người dùng chốt 1–3 trong chat — ghi ở annotations.md, tags-v2.md):
- `AnnotationRules.DimChains` (bỏ tham số bubbleRadius): dim từ mặt ngoài 2,5 × chữ, cách 2,5 × chữ; chi tiết có hai mặt tường vuông góc
  chạm mặt ngoài, bỏ đầu đoạn sát góc; `RequiredOverhang` (cảnh báo đoạn thò ngắn); `DimTextPositions` + module `Dimtmove` / `TextPosition`.
- Tag: `TagModes.IsFull` (thiếu = Đầy đủ), `AnnotationSet.Content` + `TagsWalls` / `TagsDoors`; lệnh `TPA_TAG_WALL`, `TPA_TAG_DOOR` (bộ
  tag cũ tách), 3 nút trên tab Chú thích + ribbon; ghi chú trên bản vẽ kịch bản, `ScenarioRules.ContentBounds` chừa thêm một dòng.
- Checklist mục F 263–272 viết lại.

Kiểm tra: test Core 386 xanh. Module chưa build trên cloud (thiếu WPF) — dựa vào `release` của PR; API mới dùng: `Dimension.Dimtmove`,
`Dimension.TextPosition` (chưa kiểm trong AutoCAD → mục F 264).

Còn chờ người dùng: thử mục F 263–272; chọn XCLIPFRAME 0 / 2; T2–T4.

## Lần 3 — ảnh thử dim có ghi chú đỏ + khung tên

Người dùng: XCLIPFRAME = 0; "bóng trục xa quá xấu, không giống ảnh mẫu"; "dim ngoài cùng là dim bắt vào trục, nếu chỉ có 2 trục thì dim
2 lớp thôi"; khoanh "50 | 50" (trục 3, trên), "100 | 100" (trục 2), số "200" / "100" sát gạch chéo, số "100" ở góc phải dưới đè dim đứng.
Khung tên zoom gần: đọc được (mục F 272 đạt).

Đã làm: tổng = trục đầu → cuối (2 trục → 2 lớp); bỏ điểm mặt ngoài lùi nằm trong bề dày tường vuông góc; `RequiredOverhang` 1,8 × chữ +
`TPA_DIM_AUTO` tự chỉnh đoạn thò lưới chung (`SetGridOverhang`, tách `UpdateGridBlocks` khỏi `TPA_GRID_FORM`); số ra ngoài đoạn cách đường
gióng 0,6 × chữ, đoạn đầu / cuối vào trong; `HideClipFrame` (XCLIPFRAME = 0). Test Core 388 xanh. Ghi ở annotations.md, CLAUDE.md module.

## Lần 4 — người dùng đặt thông số dim của công ty

Yêu cầu (ảnh có ghi chú "số lệch", "sát tường quá", "không đều"): dimspace 700 cho 1:100 (tỷ lệ khác theo thiết lập dim); khoảng giữa
các lớp = dimspace; lớp trong cách tường 1,5 × dimspace; lớp ngoài cách bóng trục 0,5 × dimspace; số dim nằm giữa, chỉ dời lên xuống /
trái phải khi hai số chồng nhau.

Đã làm: `DimSettings` (standards mục `dim`, `ProjectSettings.Dim`); `DimChains(…, dimSpace, …)`; `RequiredOverhangs` từng phía +
`AxisGrid.OverhangBottom/Top/Left/Right` (GridGeometry, bảng lưới giữ khi sao chép, bỏ khi người dùng đổi đoạn thò) + v2
`startOverhang/endOverhang` (migration, test so hình); `TPA_DIM_AUTO` đặt đoạn thò từng phía (`SetGridOverhangs`); `DimTextPositions`
giữa đoạn + dãn / nhích khi chồng. Test Core 391 xanh. Ghi ở annotations.md, grid-v2.md (Ghi chú G1a).

## Lần 5 — mất dim ở bản vẽ kịch bản, tag S1 đè dim, chân dim, bỏ tag gọn

Người dùng: (1) tạo bản vẽ kịch bản, MOVE rồi ⟳ → mất dim; (2) tag cửa S1 ngoài nhà trùng số dim; (3) chân dim dài 700 theo tỷ lệ như
dimspace; (4) tham khảo bố cục dim Revit (ảnh mẫu: 3 lớp trên / dưới, 2 lớp hai bên, bóng trục sát, số nhỏ giữa đoạn — đã khớp các quy tắc
lần 3–4); (5) bỏ tag tường gọn.

Nguyên nhân (1) (nghi, chờ xác nhận): ⟳ vẽ lại bộ dim rồi chép sang bản vẽ kịch bản trong CÙNG transaction; khung bao của bộ dim mới chưa
có (khối hình *D của dim chưa dựng) → `CollectScenarioSources` bỏ qua. Sửa: chọn bộ dim / tag theo `gridHandle` của mặt bằng nguồn +
`RecomputeDimensionBlock(true)`. Thấy thêm trong ảnh: số "200" lệch và "100 1083" dính là AutoCAD tự đẩy số đoạn hẹp → `Dimtix = true`.

Đã làm: `OpeningTags` (thay `DoorTags`), `WallTags` không còn kiểu ghi (xóa `TagModes`, `WallTagResult`, `WallTag`, ghi chú tên bản vẽ),
chân dim = dimspace, `Dimtix`, scenario chép theo lưới; pitfalls.md 2 bài học. Test Core 390 xanh.
