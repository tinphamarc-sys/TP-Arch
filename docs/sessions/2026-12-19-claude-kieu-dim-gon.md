# 19/12 — Claude — làm gọn khối Kiểu dim theo demo

**Yêu cầu** (ảnh palette thật): "điều chỉnh lại cho gọn gàng giống thiết kế của demo" (demo https://claude.ai/artifact/MtnchkNbumBxdMF497eV2j).

**Lỗi thấy trên ảnh**: nhãn "Gióng cố đị…" bị cắt; chip mũi tên to xuống 2 hàng làm ô cỡ mũi tên cao gấp đôi; "Trên đường | Giữa đường" bị cắt cạnh ô Số lẻ;
nút màu to; chip tỷ lệ có × to, ô "1:" xuống dòng riêng.

**Đã sửa** (chỉ XAML + một cờ ViewModel, không đổi logic):
- `SettingsView.xaml` khối Kiểu dim: cột 92 / 76 / *, style cục bộ `DimField`, `DimHint`, `DimSysvar`, `DimArrowList`, `DimSwatch`, `DimChipButton`, `DimChipBox`.
- Dòng mới "Vị trí chữ" (nhãn cam theo `Edited[TextAbove]`), Số lẻ chỉ còn ô chọn.
- `DimStyleViewModel`: `Scales` có phần tử cuối `DimScaleChip.Adder()` (`IsAdd`) = ô thêm tỷ lệ, để nằm cùng hàng chip; `ScalesSummary` không đếm nó.

**Kiểm**: Core test 2710 xanh; build Release 2021 + 2025 xanh. CHƯA thử trong AutoCAD: F 1977–1978.
