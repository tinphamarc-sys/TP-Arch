# Tab bằng hình (kiểu E) — ADR-0035

Trạng thái: **đã làm 24/12** (tab, nút hình, hàng "vẽ ngay", thẻ mẫu, khung tên dự án). Chặng sau: bảng nhỏ bằng hình (mục 6).

Người dùng 24/12: "giao diện trực quan, tinh tế, gọn gàng, nhiều hình, icon, ít chữ, người dùng nhìn vào là thao tác nhanh để vẽ nhanh được ngay"; "Tôi cho phép bạn, tùy chỉnh lại tool tùy ý bạn,
miễn sao đạt được hiệu quả công cụ triển khai bản vẽ hiệu quả và thân thiện với người dùng nhất có thể". Các mục dưới đây là AI tự chốt theo hai câu đó.

## 1. Thanh tab

| Tab | Mã | Trong tab (trên xuống) |
| --- | --- | --- |
| Dự án | `project` | khung tên điền thẳng · Mẫu dự án (Lưu, Nhập, Gốc + thẻ mẫu đã lưu) |
| Trục & Cos | `levels` | Lưới trục · lưới đã lưu · Cao độ · cao độ đã lưu |
| Kiến trúc | `draw` | Tường (+ vẽ ngay) · Cửa (+ vẽ ngay) · Kết cấu · Sửa |
| Nội thất | `interior` | Phòng, đồ đạc (+ vẽ ngay) · Sàn · Trần |
| Bản vẽ | `deploy` | Mặt bằng (thẻ nội dung) · Mặt cắt, mặt đứng · Phòng, 3D · Mẫu phòng |
| Ghi chú | `notes` | Kích thước, cos · Ký hiệu cos · Tên, ký hiệu |
| Thống kê | `schedules` | Bảng |
| Tiêu chuẩn | `standards` | như trước (layer, vật liệu, kiểu dim) |
| Hồ sơ | `publish` | Bộ bản vẽ + danh sách tờ |
| Đối tác | `partner` | như trước (làm sau cùng) |

- Icon 20 px + tên 10 px ngay dưới, không phải rê chuột mới biết tên. Vạch mảnh ngăn bốn chặng: thiết lập · dựng hình · bản vẽ · ra hồ sơ. Đáy: Đồng bộ, Ghi xref, Thiết lập.
- "Từ nét", "từ block" nằm cạnh công cụ vẽ cùng loại đối tượng (trước là nhóm Chuẩn hóa riêng).
- Tab nhớ lần trước vẫn mở đúng: `CommandPlacements.CurrentTab` dẫn mã cũ về mã mới.

## 2. Nút hình

- Ô hình cao 50, nền thẻ (`Tpa.Surface`), không viền; hình vẽ trên lưới 64 × 40; tên 1–3 chữ dưới hình. Lưới tự chia cột, mỗi cột ít nhất 70 px (`TileGrid`): palette 300 px được 3 cột, 400 px được 4 cột.
- Hình vẽ **thứ sẽ có trên bản vẽ**, nét chính đậm, nét phụ mờ, tối đa một mảng tô nhẹ. Không chữ trong hình, trừ chữ thật sự có trên bản vẽ (tên phòng, số trục).
- Màu trung tính. Cam chỉ khi rê chuột hoặc lệnh của nút đang chạy. Tắt = mờ. Không nút nào nổi bật sẵn, không màu theo nhóm (người dùng 18/12).
- Rê chuột: "Tên lệnh · gõ tắt".
- Hàng **Sửa** (lệnh theo nhịp AutoCAD) giữ kiểu chỉ icon.
- Tên nhóm một dòng chữ mờ phía trên, bấm = thu / mở, nhớ trên máy.

Code: hình Core `ToolPictures` (dữ liệu nét), vẽ `ToolPictureView`, nút `PictureButton` + style `Tpa.PictureTile`, dựng nhóm `CommandTiles.Group`. Test `ToolPicturesTests`, `CommandPlacementsTests`: nút thiếu
hình, hình không ai dùng, nét ra ngoài khung đều đỏ.

## 3. Hàng "vẽ ngay"

Dưới nút của nhóm Tường, Cửa, Phòng – đồ đạc: một hàng ô hình nhỏ (40 × 22) + mã (T110, D1, G1…), số ô theo bề ngang palette, tối đa 8.

- Bấm ô = chọn kiểu đó rồi vào lệnh vẽ. Đang trong lệnh vẽ thì chỉ đổi kiểu, nét đang vẽ giữ nguyên.
- Ô của kiểu đang dùng: nền thẻ + chữ đậm (không cam — cam chỉ khi rê chuột / lệnh đang chạy).
- Ưu tiên kiểu dùng gần đây, nhưng xếp theo thứ tự thư viện: dùng kiểu nào ô cũng không đảo chỗ (`RecentList.PickInOrder`).
- Không có nút thêm / sửa kiểu ở đây: việc đó ở bảng nhỏ của đối tượng (AGENTS mục 32).
- Chưa dùng món đồ nào thì hiện tám món thông dụng.
- Nạp lúc rảnh, chỉ khi tab đang thấy; chỉ có món dựng sẵn thì không đọc thư mục thư viện (Google Drive chậm).

Code: `QuickStrip` (UI), `TypeStrips` (Walls), `FurnitureStrip` (Interior); gắn vào nhóm bằng khối không tên có mã "<mã nhóm>.…" (`ITpaHost.AddPaletteSection`).

## 4. Thẻ

- **Mặt bằng** (tab Bản vẽ): Kiến trúc, Kích thước, Nội thất, Lát sàn, Trần, Cột – dầm – sàn, Sửa mẫu. Bấm thẻ = quét mặt bằng rồi đặt ngay. Trong lệnh đổi nội dung bằng bảng nhỏ có cùng hình.
- **Mẫu phòng**: "Lần trước" + mẫu đã lưu. Bấm = triển khai phòng theo mẫu đó; chấm cam = mẫu nút Triển khai đang dùng. Rê chuột hiện Nhân bản, Xóa; xóa xong có nút Hoàn tác 8 giây.
- **Mẫu dự án**: tên + ngày. Bấm = bảng tick nhóm rồi nạp. Rê chuột hiện Xuất, Xóa (xóa = Thùng rác Windows).

## 5. Khung tên dự án

Thông tin dự án là một khung tên thu nhỏ: nhãn chữ nhỏ trong ô, gõ thẳng, Enter sang ô kế. Nút Lưu ở đầu tab sáng khi có thay đổi. Mọi ô là tùy chọn (AGENTS mục 34).

## 6. Chặng sau: bảng nhỏ bằng hình

Cùng hướng cho mọi mini panel: hình của món đang sửa ở trên, **số đo gõ ngay trên đường dim của hình**; một hàng ô hình cho lựa chọn (đường vẽ, kiểu mở, đầu chỉ…); hàng icon đáy: lật, chép, xóa, ▸ thêm.
Thứ tự làm: tường, cửa, dầm, cột, sàn → phòng, đồ, chỉ, len → khung tên, ký hiệu, dim → Thiết lập bộ.

## 7. Kiểm

- Robot: `tab-bang-hinh` (đi hết các tab, ba giao diện, bấm nút = chạy lệnh, thu nhóm, vẽ ngay), `mat-bang-noi-dung` (sáu nội dung), `the-mau` (mẫu phòng, mẫu dự án).
- Người dùng thử: F 2181–2190.
