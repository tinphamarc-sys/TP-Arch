# 2026-12-16 — Claude Code (Opus 5.5) — mặt cắt / triển khai chuẩn đúng (sai số 4 mm, khóa theo nội dung, nhường dim)

Nhánh / PR: `claude/mat-cat-chuan` (nền main ced0ae5 = 0.4.6), PR ghi ở HANDOFF.

## Người dùng yêu cầu
- "fix tool xử lí triệt để vấn đề tạo các mặt cắt … vị trí nhận cửa không đúng, nét thấy trên mặt cắt sinh ra dư thừa … sai số dưới 3–4 mm thì coi như nét trùng … tool tự
  cân chỉnh lại sai số dưới 3–4 mm ngay từ lúc chuẩn hóa … tường 200 chứ không phải 199, 198, 197 … cửa … tự cân đối lại về chẵn, khớp với tường" (thử hành lang trong bản chép T3).
- "tool là để sử dụng cho nhiều dự án, chứ không phải để sửa mỗi bản chép T3".
- Đề xuất của người dùng: "tool cứ vẽ đúng phần của mình trước … người dùng thêm vẽ thêm nét … tool tự động ghi nhớ … tool không được cản trở thao tác … khi người dùng gộp dim thủ
  công … tool cũng ngầm nhớ không cần dim lại khi bấm cập nhật".

## Người dùng đã chốt (trong chat)
- P1 4 mm · P2 số tròn ("Bội số 5 mm" + ví dụ 197 → 200 của người dùng → cài: bội 10 lệch ≤ 3, không thì bội 5) · P3 mặt thẳng hàng · P4 chuẩn hóa lại · P5 A–D, nét người dùng
  vẽ thêm "Không tự dim". Ghi ở spec `project/deploy-precision.md` + ADR-0030.

## Đã làm
- Gốc lỗi đo được: khóa món theo thứ tự → món sửa tay chặn món mới khác hẳn cùng số. Core `DeployItemKeys` (khóa nội dung), Module `DeployItemBook` (sổ khóa, bỏ sửa tay lỗi thời,
  nhớ xóa, dọn bản trùng một `SelectAll`), `RoomDeployRenderer.DrawView` dùng khóa mới.
- `Tolerance.Draft = 4`: `SectionModel.Merge` (gộp theo cụm hàng, không nối chuỗi), `RemoveDuplicateLines`, `MergeCollinear`, nét khuất, mốc dim, trục trích đoạn, `LineSnap`.
- Chuẩn hóa: `LineSnap.Round`, `WallTrace.KeptFaceCenter` (giữ mặt chạy tiếp), `XrefDoors` khít đầu tường, cửa mặt cắt co / giãn theo bề dày tường (`DoorSamples.Fit` / `BlockName`
  `_D<sâu>`), `WallTidy` + bấm lại `TPA_XREF_WALLS` = chuẩn hóa lại (hỏi Vẽ / Hủy).
- Dim người dùng tách / gộp (P5-C): Core `DeployDimCover.Overlap` + `UserDimsCover` — dim không thẻ, dim tool đã kéo grip, bản chép đã sửa = dim người dùng; dim tool chồng lên → không vẽ.
  Lượt đầu dùng luật "phủ kín" — thử thấy hành lang chỉ phủ 2400 / 2700 → đổi "chồng"; lượt hai chỉ tính dim sửa tay mã nội dung → thử thấy hàng 5546 của WC là người dùng tự tách
  (2700 + 600 + 1500 + 300 + 446,6, đoạn đầu là dim tool kéo grip) → mọi dim đã sửa đều là của người dùng.
- Test mới: `DeployItemKeysTests`, `DraftToleranceTests`, `DeployDimCoverTests`, `DraftSnapTests`, `WallTidyTests`, + `XrefDoorsTests` khít đầu tường; sửa 3 test cũ giữ số lẻ.

## Kiểm tra
- Test Core 2412 xanh. Build 2021 + 2025 xanh.
- AI thử AutoCAD 2021 riêng (AutoCAD người dùng không đụng, bản chép trong scratchpad, layer nhớ của người dùng không đổi): dời neo 13 bộ 1 mm → đồng bộ (5,0 s lần đầu dọn khóa cũ,
  3,0 s các lần sau, mỗi bộ 110–470 ms); hàng dim hành lang / WC / mặt cắt D giữ đúng dim người dùng tách, không dim tool đè; kéo grip gộp dim 53,9 + 600 → dim 600 không vẽ lại;
  (lượt trước) xóa dim nhớ qua 2 lần đồng bộ, dán trùng khít được dọn. Chuẩn hóa lại xref tầng 3: khít 1 cửa lệch 0,3 mm, lần hai không đổi. 14 dim < 4 mm còn lại là dim chi tiết
  profile (phóng 10×) người vẽ — không phải lỗi.
- Người dùng thử AutoCAD: chưa — F 1813–1822.

## Còn dở / việc tiếp theo
- P5-D phần dời: món tool người dùng dời rồi nguồn đổi → giữ độ lệch (hiện: bỏ món sửa tay, vẽ theo mô hình).
- Bước Cửa chưa có "chuẩn hóa lại" riêng (cửa được cân chỉnh cùng bước Tường); đỉnh đường bao tường vùng tự do chưa nắn 4 mm.
- Gộp với PR #116 sẽ xung đột ở `RoomDeployRenderer`, `RoomDeployMarkupRenderer`, `WallTrace` + tài liệu (#116 / #117).
