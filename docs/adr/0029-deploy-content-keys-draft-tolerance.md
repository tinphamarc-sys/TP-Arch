# ADR-0029: Món của hình triển khai khóa theo NỘI DUNG, sai số bản vẽ 4 mm, dim người dùng được nhường

Trạng thái: Chấp nhận (2026-12-16, người dùng chốt P1–P5 trong chat — spec `docs/specs/project/deploy-precision.md`). Bổ sung ADR-0016 (neo + nét rời), ADR-0011 (tự do sửa).

## Bối cảnh

Người dùng thử triển khai hành lang + WC trong bản chép T3 (16/12): "vị trí nhận cửa không đúng, nét thấy trên mặt cắt sinh ra dư thừa … sai số dưới 3–4 mm thì coi như nét trùng
… tường 200 chứ không phải 199, 198, 197". Đo bản chép: gốc lớn nhất là khóa món theo THỨ TỰ (`D/L/0`, `D/D/2`): một món người dùng đã sửa giữ khóa số thứ tự và chặn món MỚI
khác hẳn cùng số — nét thấy cũ + mới cùng hiện, dim cũ 1524 + 250 chặn dim mới. Sai số so trùng 0,5–1 mm quá chặt với bản vẽ người bắt điểm lệch.

## Quyết định

1. **Khóa món theo nội dung** (Core `DeployItemKeys`): `<hình>/<loại>/k<12 hex>` = băm vai trò + nguồn + hình học trong hình (làm tròn 1 mm), trùng → `-2`, `-3`. Món sửa tay chỉ chặn
   món cùng khóa. Khóa không còn được gọi trong hình đã vẽ = nguồn đổi → bỏ món sửa tay đó, báo số (Ctrl+Z lấy lại). Bộ lưu sổ `itemKeys` (handle → khóa) + `removedKeys` (món người
   dùng xóa — không vẽ lại tới khi nguồn đổi). Trường thêm có mặc định → không tăng phiên bản dữ liệu.
2. **Sai số bản vẽ** `Tolerance.Draft = 4 mm` dùng chung: nét trùng / gộp nét thấy (`SectionModel.Merge`, `RemoveDuplicateLines`, `MergeCollinear`), mốc dim, trục trích đoạn,
   bắt nét tường (`LineSnap`), mép cửa khít đầu tường, bề sâu cửa mặt cắt theo tường. Bề dày tường về số tròn (bội 10 lệch ≤ 3, không thì bội 5), giữ mặt thẳng hàng.
3. **Dim người dùng được nhường**: dim tool chồng (cùng hàng, > 4 mm) lên dim không thẻ / dim tool đã sửa / bản chép đã sửa → không vẽ; dim sửa tay đang chồng không bị bỏ.
4. **Bản trùng mang thẻ bộ** ngoài sổ: chưa sửa → xóa; đã sửa → để nguyên (của người dùng).

## Hệ quả

- Lần vẽ lại đầu tiên trên bộ vẽ trước 16/12 bỏ một lần các món sửa tay khóa cũ (báo số) — trừ dim người dùng tách / gộp (mục 3).
- Mọi luật mới ở Core có test (`DeployItemKeysTests`, `DraftToleranceTests`, `DeployDimCoverTests`, `DraftSnapTests`, `WallTidyTests`).
- Còn: dời món tool rồi nguồn đổi → giữ độ lệch (P5-D phần dời) chưa làm; bước Cửa chưa có "chuẩn hóa lại" riêng.
