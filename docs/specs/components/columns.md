# Cột (R3a)

Module `TPArch.Module.Components`, tab **Cấu kiện** (chặng DỰNG HÌNH, ADR-0007). Core `TPArch.Core.Components/Columns.cs`.
Phạm vi: cột kiến trúc trên mặt bằng + khối lượng bê tông / ván khuôn. KHÔNG bố trí thép, KHÔNG tính kết cấu.

## Kiểu cột (như kiểu tường R2a)

| Trường | Ý nghĩa |
| --- | --- |
| Mã | C220, C220x300, D300… — tự đề xuất theo tiết diện (`ColumnRules.NextCode`), trùng thì thêm -2, -3 |
| Mô tả | Tự do |
| Tiết diện | `rect` (B × H) hoặc `round` (D) |
| B / H | mm; B theo trục X CỦA CỘT, H theo trục Y. Cột tròn: D = B |
| Hatch + vật liệu | (người dùng chốt 07/11) Ô **Vật liệu** chọn từ vật liệu ⚙ Tiêu chuẩn, mặc định **Bê tông cốt thép** (BT-01); hatch + mật độ lấy theo vật liệu (tỉ lệ tự tính theo tỷ lệ bản vẽ, ADR-0018) — đổi "Mật độ" vật liệu là cột đổi theo. Mẫu máy chưa có → vẽ không hatch + cảnh báo. Ô mẫu hatch riêng của kiểu (SOLID…) đã bỏ: dữ liệu cũ thiếu vật liệu → BTCT |
| Bê tông | Mác (B20…) — cho thống kê |

- Lưu NOD `TPA_COLUMNTYPES` (`tpa.columntypes` v1). Bản vẽ chưa lưu → bộ mặc định tiết diện thông dụng nhà ở Việt Nam, bước 50 mm (người dùng chốt 07/11): C200, C200x300, C250, C300, C300x400, D300 (Id cố định
  `ct-default-…`).
- Bảng kiểu `TPA_COLUMN_TYPES`: trái danh sách (số cột đang dùng), phải thông số + hình tiết diện. Kiểu đang dùng không xóa được.
  Lưu → mọi cột thuộc kiểu vừa sửa vẽ lại (giữ tâm, góc, cao) — một bước UNDO.

## Dữ liệu cột (`tpa.column` v1, trên BlockReference)

Id, Mark (tên giao trục "1-A", rỗng nếu đặt tự do), TypeId, X, Y (tâm), Rotation (radian), tiết diện + hatch + bê tông (chép từ kiểu),
LevelId, BaseElevation, Height, HeightByLevel.

- BlockReference ĐẶT TẠI TÂM, xoay theo góc cột, nằm trên layer `column` (bảng công ty: **A_Structure slab**, chung dầm / sàn — chốt 07/11). Block vẽ tiết diện ở toạ độ
  cục bộ: nét biên trên layer 0 + ByBlock → **theo layer, màu của cột**: người dùng đổi trên cột là thấy ngay (26/12); hatch layer `wall-hatch` (**A_Hatch**, "Hatch vật liệu" —
  cùng layer hatch tường).
- `materialId` (07/11, trường có mặc định, không tăng version) chép từ kiểu; `hatchPattern` cũ chỉ còn để đọc file cũ.

## Tường dừng ở mặt cột (người dùng chốt 07/11 — như Revit)

- Tường CÙNG TẦNG (hoặc một bên chưa gắn tầng) trong cùng không gian: mép, trát, nắp, má cửa và hatch tường bỏ phần nằm trong tiết diện cột; nét tường trùng mặt
  cột cũng bỏ (nét cột đã vẽ biên). Nét tim tường giữ. Chỉ là hình vẽ — dữ liệu, khối lượng tường không đổi (khối lượng tường CHƯA trừ cột).
- Core `WallColumnCut` (+ `Geometry/ConvexClip`: cắt đoạn / trừ vùng theo đa giác lồi; cột tròn = 48 cạnh ngoại tiếp). Hai module không tham chiếu nhau:
  sổ `TPArch.Cad.AutoCAD.Interop.WallCutters` — Cấu kiện cung cấp tiết diện cột (`ColumnCutterSource`), Tường vẽ lại tường chạm cột (`WallColumnRefresher`).
- Đặt / sửa / dời / xóa cột — bằng lệnh tool hay lệnh AutoCAD bất kỳ (bảng "Sửa tự do" dưới) → tường và dầm chạm chỗ cũ + chỗ mới vẽ lại ngay, cùng một lần Ctrl+Z.
  Cột không đổi chỗ / tiết diện / tầng (⟳, đổi vật liệu) → không vẽ lại tường, dầm.
- Chưa làm: mặt cắt / triển khai phòng / 3D chưa cắt tường theo cột; trát bọc quanh cột.
- Cao theo tầng (mặc định): chân = cos tầng đang vẽ, cao = cos sàn tầng trên − cos tầng (khung công trình ADR-0006; không có module
  Công trình → cao độ ở Cài đặt). Nhập tay cao → bỏ "theo tầng".

## Đặt cột

- `TPA_COLUMN_PLACE` (nút Đặt cột): bảng nhỏ "Đặt cột" (kiểu, góc, ⟲ 90°) + rê cột theo con trỏ.
  - Con trỏ trong bán kính hút max(600, 1,5 × cạnh lớn) quanh một giao trục → cột nhảy vào giao trục (tô đặc cyan), xoay theo góc
    lưới, hiện tên "1-A". Ngoài vùng hút → cột theo con trỏ (viền vàng).
  - Bấm = đặt, lặp tới Enter / ESC. Giao trục đã có cột (tâm cách ≤ 1 mm) → bỏ qua, báo dòng lệnh.
  - Từ khóa: **X**oay (+90°), **T**ruc (hỏi khung 2 góc → cột tại mọi giao trục trong khung).
- `TPA_COLUMN_GRID` (nút Cột theo lưới trục): hỏi khung → cột kiểu đang chọn tại mọi giao trục trong khung, bỏ chỗ đã có cột.
- Giao trục = mọi cặp trục dọc × trục ngang của MỌI lưới trong không gian hiện tại (`ColumnRules.GridNodes`, đã xoay theo lưới;
  hai lưới chồng nhau → bỏ điểm trùng).

## Sửa cột

- Bấm chọn một / nhiều cột khi không có lệnh → bảng nhỏ "Cột 1-A" / "3 cột": Kiểu (⚙ mở bảng kiểu), dòng thông tin (tiết diện,
  vị trí, bê tông m³), Góc (gõ + Enter, ⟲ 90°), Cao (theo tầng / nhập tay), Xóa cột. Đổi ô = `TPA_COLUMN_QUICKEDIT` cho MỌI cột
  đang chọn, một bước UNDO.
- Lựa chọn có cả tường TP-Arch → bảng tường (không hiện bảng cột). Mọi lúc chỉ một bảng nhỏ (`QuickPanelWindow.AnyShown`).
- ⟳ đầu khung → `TPA_COMPONENT_REGEN`: vẽ lại mọi cột theo kiểu hiện tại + cao độ tầng đã lưu trên cột.

## Sửa tự do bằng lệnh AutoCAD (AGENTS 29, 37 — 26/12)

Thấy gì ngay sau lệnh thì đúng thứ đó nằm lại, cả khi bấm ⟳. Một thao tác = một lần Ctrl+Z.

| Người dùng làm | Kết quả |
| --- | --- |
| MOVE, COPY, ROTATE, MIRROR, cắt – dán, dán từ file khác | Cột ở đúng chỗ, đúng góc; tường + dầm chừa chỗ mới, chỗ cũ liền lại. Bản chép là cột mới (mã riêng) |
| SCALE, kể cả phóng lệch hai chiều | Cỡ mới là cỡ thật của cột; chưa có kiểu cỡ đó → tự tạo kiểu (C300x500…) |
| Kéo **grip cạnh** (4 ô nhỏ ở giữa cạnh; cột tròn: 4 điểm trên đường tròn → đổi đường kính) | Chỉ mặt đó dời, mặt đối diện đứng yên. Rê chuột → cỡ làm tròn 10 mm; bắt điểm hoặc gõ số → đúng số đó. Zoom xa quá thì chỉ hiện grip giữa (dời cột) |
| STRETCH trùm một cạnh / một góc của cột chữ nhật | Như kéo grip cạnh; trùm cả cột (hoặc cột tròn trùm tâm) → dời |
| ERASE, cắt ra file riêng (WBLOCK) | Tường, dầm quanh đó liền lại ngay; OOPS → cột cũ về, chừa lại đúng chỗ |
| EXPLODE | Nét là của người dùng. Tường, dầm **giữ nguyên chỗ chừa** (không cho nét chạy xuyên qua hình cột đang thấy), cả sau ⟳; xóa nét biên đó rồi vẽ lại thì tường liền |
| BEDIT / REFEDIT sửa hình tiết diện | Cỡ đọc lại từ hình, tường chừa theo; nét người dùng thêm trong khối còn nguyên |
| Biến thành block động của mình | Giữ block đó (02/12) |
| Đổi layer, màu, chữ thuộc tính | Giữ; tool không trả về như cũ |

- Grip + STRETCH: `ComponentGripOverrule`, luật kéo ở Core `ComponentStretch`. Cột đã EXPLODE: handle nét biên nhớ trong NOD `TPA_COLUMNREMAINS` (`ColumnRemains`).
- Giới hạn: đóng cột thành block khác / ARRAY → tường liền lại ở lần vẽ lại sau; xóa hay dời mảnh của cột đã EXPLODE thì chỗ chừa đổi ở lần vẽ lại sau, không đổi ngay.

## Khối lượng (chuẩn bị cho R3d / R6)

- Bê tông (m³) = diện tích tiết diện × cao; ván khuôn (m²) = chu vi × cao (`ColumnRules.ConcreteVolume / FormworkArea`).
  Chưa trừ giao dầm / sàn (làm cùng dầm R3b).

## Kiểm thử

- Core: `tests/TPArch.Core.Tests/Components/ColumnTests.cs` (kiểu mặc định, mã, validate, áp kiểu, góc, khối lượng, cao theo tầng,
  giao trục + tên + xoay, hút, khung, trùng chỗ, JSON).
- `ComponentStretchTests` (kéo cạnh, làm tròn), `ColumnRemainTests` (sổ cột đã EXPLODE).
- AutoCAD: `docs/user-guide/test-autocad-2021.md` mục F dòng 139–152 và mục "Cột, dầm, sàn sửa tự do"; robot `tu-do-cau-kien*.txt`.
