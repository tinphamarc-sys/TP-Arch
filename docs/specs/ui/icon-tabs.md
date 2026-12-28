# Tab công cụ (kiểu F) — ADR-0037

Trạng thái: **đã code 28/12, đúng demo người dùng đã duyệt** (`docs/reference/kieu-f/demo.html`). Tab theo thứ tự làm hồ sơ, khung tên dự án có từ 24/12 (ADR-0035).

Người dùng 28/12, kèm ảnh tab Vẽ của bản 0.6.3: "các tab không còn phân chia ra mặt bằng, mặt đứng, mặt cắt nữa vì người dùng có thể thay đổi chức năng đó nhanh dưới thanh command, các nút icon nên điều
chỉnh lại tinh tế hơn như kiểu này". Người dùng 24/12: "trực quan, tinh tế, gọn gàng, nhiều hình, icon, ít chữ, người dùng nhìn vào là thao tác nhanh để vẽ nhanh được ngay".

Xem demo xong, người dùng chốt ba điều (28/12): "một tab Vẽ", "gom thành nhóm Chuẩn hóa như ảnh", "bỏ Hàng kiểu hay dùng".

## 1. Thanh tab

| Tab | Mã | Trong tab (trên xuống) |
| --- | --- | --- |
| Dự án | `project` | khung tên điền thẳng · Mẫu dự án (Lưu, Nhập, Gốc + mẫu đã lưu) |
| Trục & Cos | `levels` | Lưới trục · lưới đã lưu · Cao độ · cao độ đã lưu |
| Vẽ | `draw` | Tường · Cửa · Kết cấu · Nội thất · Sàn · Trần · Chuẩn hóa · Sửa |
| Bản vẽ | `deploy` | Mặt bằng (mỗi nội dung một nút) · Cắt, đứng · Phòng · Mẫu phòng · 3D |
| Ghi chú | `notes` | Kích thước · Ký hiệu cos · Ký hiệu |
| Thống kê | `schedules` | Bảng |
| Tiêu chuẩn | `standards` | layer, vật liệu, kiểu dim |
| Hồ sơ | `publish` | Bộ bản vẽ + danh sách tờ |
| Đối tác | `partner` | Nhận file + nhật ký (làm sau cùng) |

- Thanh rộng 38 px, chỉ icon; rê chuột = "Tên · trong tab có gì". Nút ở góc phải đầu khung hiện tên dưới icon (thanh 56 px), nhớ trên máy (`ShellPreferences.railNames`).
- Vạch mảnh ngăn bốn chặng: thiết lập · dựng hình · bản vẽ · ra hồ sơ. Đáy: Đồng bộ, Ghi xref, Thiết lập.
- Tab nhớ lần trước vẫn mở đúng: `CommandPlacements.CurrentTab` dẫn mã cũ về mã mới.
- **Không có nút chọn mặt bằng / cắt / đứng.** Trong lệnh vẽ gõ **M** / **C** / **D** (spec `draw-any-view.md` mục 1).

## 2. Nút và nhóm

- **Nút** (`c:ToolButton`, style `Tpa.ToolTile`): rộng 54, icon nét 20 px, chữ 1–2 chữ cỡ 10,5 mờ ở dưới, không nền, không viền. Rê chuột: nền nhạt, icon cam, chữ sáng. Lệnh đang chạy: nền cam nhạt,
  icon cam. Tắt: mờ 35 %. Không nút nào nổi bật sẵn, không màu theo nhóm (người dùng 18/12).
- Rê chuột = "Tên lệnh · gõ tắt".
- **Icon** vẽ trên khung 20 × 20: nét chính 1,3 px, nét phụ mờ (thứ có sẵn: tường, sàn, trần), nét đứt (tim, phạm vi). Vẽ đúng thứ sẽ có trên bản vẽ. Nút lấy từ nét, từ block có **bốn góc ngắm** quanh icon.
- **Nhóm** (`Tpa.Section.Row`): tên chữ hoa mờ 10 px ở cột trái 70 px, dài thì xuống dòng; nút xếp ngang bên phải, đủ 4 nút ở palette 370 px; vạch mảnh dưới nhóm. Bấm tên = thu / mở, nhớ trên máy.
- **Hàng Sửa** (`Tpa.ToolTile.Icon`, 32 × 30): chỉ icon, 7 nút một hàng.
- **Khối danh sách, ô nhập** (`Tpa.Section`): tên khối một dòng, icon thao tác ở bên phải dòng đó (`c:SectionTools.Content`), nội dung dưới.
- **Thanh cuộn** nằm trong lề phải (`Tpa.PageScroll`): hiện ra không đẩy nút xuống hàng.

Code: icon Core `ToolIcons`, vẽ `ToolIconView`, dựng nhóm `CommandTiles.Group`, bảng nút `CommandPlacements`. Test `ToolIconsTests`, `CommandPlacementsTests`: nút thiếu icon, icon không ai dùng, hai icon giống
nhau, nét ra ngoài khung đều đỏ.

## 3. Kiểu chọn ở bảng nhỏ, tab không có hàng kiểu

Dưới nút không có hàng T110, D1, giường… (người dùng 28/12: "bỏ Hàng kiểu hay dùng"; hàng này có từ 24/12, chưa từng phát hành). Bấm nút là vào lệnh với kiểu dùng lần trước; muốn kiểu khác thì chọn trên bảng nhỏ,
nét đang vẽ giữ nguyên:

- Tường: ô **Kiểu tường**. Cửa: năm ô mã, phím 1–5. Đồ nội thất: năm ô món, phím 1–5, hoặc mở thư viện.
- Cấu kiện trên mặt cắt, mặt đứng: hàng ô hình 40 × 22 có tên (`QuickStrip`): tường, cửa (`TypeStrips` qua `IWallTypeCatalog`, `IOpeningCatalog`), dầm, sàn, cột, trần (`SectionTypeSource.Strip`).
- Kiểu dùng gần đây được ưu tiên, nhưng ô xếp theo thứ tự thư viện: dùng kiểu nào ô cũng không đảo chỗ (`RecentList.PickInOrder`).
- Không có nút thêm / sửa kiểu trên tab: việc đó ở bảng nhỏ của đối tượng (AGENTS mục 32).

## 4. Mẫu bấm là làm

- **Mặt bằng** (tab Bản vẽ): Kiến trúc, Kích thước, Nội thất, Lát sàn, Trần, Kết cấu, Sửa mẫu — nút như mọi nút lệnh. Bấm = quét mặt bằng rồi đặt ngay. Trong lệnh đổi nội dung bằng bảng nhỏ có cùng nút.
- **Mẫu phòng**: "Lần trước" + mẫu đã lưu, xếp thành tên bấm được. Bấm = triển khai phòng theo mẫu đó; chấm cam = mẫu nút Triển khai đang dùng. Rê chuột hiện Nhân bản, Xóa (chỗ của hai icon chừa sẵn, tên bên
  cạnh không nhảy); xóa xong có nút Hoàn tác 8 giây. Nhập, xuất file ở đầu khối.
- **Mẫu dự án**: tên + ngày. Bấm = bảng tick nhóm rồi nạp. Rê chuột hiện Xuất, Xóa (xóa = Thùng rác Windows).

## 5. Khung tên dự án

Thông tin dự án là một khung tên thu nhỏ: nhãn chữ nhỏ trong ô, gõ thẳng, Enter sang ô kế. Nút Lưu ở đầu tab sáng khi có thay đổi. Mọi ô là tùy chọn (AGENTS mục 34).

## 6. Chặng sau: bảng nhỏ bằng hình

Hướng cho mọi mini panel: hình của món đang sửa ở trên, **số đo gõ ngay trên đường dim của hình**; một hàng ô hình cho lựa chọn (đường vẽ, kiểu mở, đầu chỉ…); hàng icon đáy: lật, chép, xóa, ▸ thêm.
Thứ tự làm: tường, cửa, dầm, cột, sàn → phòng, đồ, chỉ, len → khung tên, ký hiệu, dim → Thiết lập bộ.

## 7. Kiểm

- Robot: `tab-cong-cu` (đi hết các tab, ba giao diện, tên tab, bấm nút = chạy lệnh, thu nhóm, chọn kiểu trên bảng nhỏ, đổi hình bằng C / D / M), `mat-bang-noi-dung` (sáu nội dung), `the-mau` (mẫu phòng, mẫu dự án).
- Người dùng thử: F 2328–2332; phần còn đúng của F 2181–2190.
