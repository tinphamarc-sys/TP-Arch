# Thư viện model cửa (cá nhân) — spec

Lệnh: `TPA_DOORLIB` (Thư viện cửa), `TPA_DOORLIB_BLOCK` (tạo model từ nét vẽ), `TPA_OPENING_REPLACE` (Thay cửa theo model).
Code: Core `OpeningStyle`, `DoorModel`, `DoorLibrary`, `DoorModelApplier`, `OpeningSymbolGeometry` (có test `DoorLibraryTests`);
module `DoorLibraryStore`, `DoorBlocks`, `DoorLibraryViewModel` / `DoorLibraryWindow`, `WallCommands.DoorLibrary.cs`.

> Mở rộng 30/11: hình 3 mặt (mặt bằng / mặt đứng / mặt cắt) + chọn mẫu trên bản vẽ — spec `door-views.md`.
>
> Nâng cấp 15/12: thư viện thành THƯ MỤC `TP_Doors` (4 phần Mặt bằng / Mặt đứng / Mặt cắt / Bộ cửa → nhóm → file .dwg), ô chọn nhanh cạnh panel — spec
> `door-folder-library.md` (đè lên phần lưu trữ `door-library.json` bên dưới; "model" = Bộ cửa).
## Model = cửa gốc của tool + chi tiết

| Trường | Ý nghĩa |
| --- | --- |
| Tên model, ghi chú | hiện trong danh sách |
| Loại cửa, kiểu ký hiệu, B, H, bậu, tên cửa gợi ý | như bảng "Thông tin cửa" |
| Khuôn (mm) | bề rộng khuôn ở hai má (vẽ hình chữ nhật qua bề dày tường), cánh lùi vào sau khuôn; 0 = không |
| Cánh dày (mm) | cánh vẽ hình chữ nhật (bề dày về phía vị trí đóng); 0 = một nét |
| Góc mở (°) | 15–180, nét cánh + cung theo góc này |
| Cánh bản lề (%) | cửa 2 cánh: phần bề rộng cánh phía bản lề (mẹ bồng con), 10–90 |
| Block | block tự vẽ (tùy chọn) — thay cho hình tham số, co giãn đều theo B / bề rộng gốc |

Bản lề / hướng mở KHÔNG thuộc model (chỉnh bằng phím / chuột khi đặt). Bảng "Thông tin cửa" không còn ô bản lề / hướng mở.

## Lưu ở đâu

- Theo người dùng: `%AppData%\TPArch\DoorLibrary\door-library.json` + `<tên block>.dwg` cùng thư mục. Dùng cho mọi bản vẽ.
- Cửa trong bản vẽ chép chi tiết vào `WallOpening.style` (`modelId`, `modelName`, `frameWidth`, `leafThickness`, `swingAngle`,
  `leafRatio`, `blockName`, `blockBaseWidth`) → bản vẽ tự đủ; block được chèn định nghĩa vào bản vẽ khi dùng.
- Xuất: file .json (model chọn hoặc tất cả) + chép các .dwg block cạnh file. Nhập: chọn .json, block .dwg cạnh file được chép vào
  thư viện; model cùng id → thay bản mới, id mới → thêm (trùng tên → "Tên (2)").
- File thư viện hỏng → đổi tên `door-library.bad-<thời gian>.json`, bắt đầu thư viện trống, báo cảnh báo.

## Quy ước block

Gốc = mép ô cửa phía BẢN LỀ trên mặt tường phía cửa MỞ; trục X dọc ô cửa về mép kia; trục Y ra phía cửa mở.
Tạo từ nét vẽ: chọn nét → bấm mép bản lề → mép kia (= bề rộng gốc) → một điểm phía cửa mở → tên. Nét được chép (gốc giữ nguyên),
đưa về hệ block (lật gương nếu cửa vẽ mở về bên phải), ghi ra .dwg (WBLOCK). Khi vẽ: chèn BlockReference trong block tường,
xoay theo đoạn tường, lật Y theo bản lề / hướng mở, tỉ lệ = B / bề rộng gốc. Thiếu block (bản vẽ + thư viện) → vẽ hình tham số + cảnh báo.

## Giao diện

- Tab Shop Tường nhóm 4: chỉ còn nút (Chèn, Sửa, Lật, Xóa, Thư viện cửa, Thay cửa theo model) — thông số nhập ở bảng nhỏ.
- Bảng "Thông tin cửa": ô **Model** (đầu bảng) + nút **Thư viện…**; nhóm thu gọn **Chi tiết vẽ**; ô tên + nút **Lưu thành model**.
  Chọn model → điền mọi thông số; "(Cửa thường của tool)" → bỏ chi tiết riêng. Sửa chi tiết sau khi chọn model vẫn giữ id model
  (đồng bộ model sau này sẽ ghi đè).
- Cửa sổ **Thư viện cửa**: danh sách có ảnh xem trước (vẽ bằng chính Core) | ô sửa + ảnh lớn; Thêm / Nhân bản / Xóa / Lưu /
  Nhập… / Xuất model chọn… / Xuất tất cả…; mở từ tab còn có: Lấy từ cửa trong bản vẽ, Tạo model từ nét vẽ (block),
  Gắn block từ nét vẽ (cho model đang chọn), Cập nhật cửa trong bản vẽ. Đóng khi còn thay đổi → hỏi lưu.
- **Thay cửa theo model**: chọn model (cửa sổ thư viện, nút "Dùng model này" / bấm đúp) → bấm từng cửa; K = đổi giữ kích thước
  của cửa ↔ theo model (theo model thì giữ khoảng cách tới nách gần — ResizeCenter); C = bấm một cửa mẫu → thay mọi cửa cùng
  loại (cùng model, hoặc cùng loại + kiểu + B × H) trong Model + Layout; M = đổi model. Tên cửa đã đánh số giữ nguyên.
- **Cập nhật cửa trong bản vẽ**: mọi cửa có `modelId` = model → áp chi tiết mới, giữ B / H / bậu / vị trí / bản lề / hướng mở / tên.

## Ca kiểm thử (Core)

Khuôn 50 → 7 nét, cánh 800, bản lề lùi 50 · cánh dày 40 → 4 nét, bề dày phía trong cung · góc 45° → cung π/4 ·
2 cánh 70% → 700 / 300 · block: gốc / xoay / lật theo bản lề + hướng mở, tỉ lệ 2 · nhập trùng tên → "(2)", cùng id → thay ·
JSON cũ không có `style` → mặc định · áp model giữ / không giữ kích thước · kẹp giá trị sai.
