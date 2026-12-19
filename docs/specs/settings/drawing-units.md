# Số lẻ đơn vị bản vẽ (UNITS › Precision) trong ⚙ Tiêu chuẩn

Người dùng 19/12 (ảnh bảng Drawing Units, Precision 0.00 → 0): "thêm vào tab tiêu chuẩn dưới mục tỷ lệ và chữ, thêm 1 dòng thiết lập thông số này, có nút gạt, nếu bật nút thì
theo thiết lập trong tool, nếu bỏ gạt thì không theo tool nữa, luôn nhớ vào lần lưu trước đó trên tool, cho tôi xem demo trước". Demo đã duyệt:
https://claude.ai/artifact/RqXw6duhw3nxqkhKwSxvk2

## Đã chốt

1. **Chỗ**: khối Tỷ lệ & chữ, dòng thứ 4 dưới "Chữ dim": nhãn **Số lẻ** · ô chọn `0 / 0.0 / 0.00 / 0.000 / 0.0000` (= ô Precision, biến LUPREC) · chữ mờ "VD 1250.00" ·
   nút gạt cuối dòng (`Tpa.Switch`). Tắt → ô mờ, chữ "Không theo tool".
2. **Lưu**: thuộc bộ chuẩn chung (`ProjectSettings.Units` — `follow` + `precision`), đổi xong bấm Lưu như các ô khác của tab. Tắt vẫn nhớ số đã chọn; bật lại dùng luôn.
   Mặc định (bộ chuẩn cũ không có trường) = TẮT, số lẻ 0 → tool không tự đổi bản vẽ của ai khi cập nhật.
3. **Khi nào đặt** (câu hỏi 1 — người dùng "duyệt" demo, theo phương án đề xuất): nút gạt bật →
   - mở / tạo bản vẽ: tool đặt LUPREC MỘT lần mỗi bản vẽ, lúc rảnh đầu tiên (chỉ khi số khác);
   - bấm Lưu (Lưu, Lưu và áp chuẩn) và Áp chuẩn: đặt ngay cho bản vẽ đang mở (trong lệnh, chung bước UNDO).
   Ngoại lệ có chủ ý của ADR-0031 ("Lưu không đụng bản vẽ"): người dùng muốn "bật thì theo tool".
4. **Tự do** (AGENTS mục 29): sau khi tool đặt, người dùng đổi UNITS trong bản vẽ đó → tool GIỮ, không đặt lại tới lần mở sau. Không đồng bộ ngược số của bản vẽ về bộ chuẩn.

## Code

- Core `Settings/UnitsSettings.cs` (`UnitsSettings`, `UnitRules`: `Label`, `Format`, `PrecisionToApply`, `ToSettings`) + test `UnitRulesTests`.
- Module Settings: `SettingsViewModel` (`UnitsFollow`, `UnitsPrecision`, `PrecisionChoices`, `UnitsSample`, `UnitsTip`), `SettingsView.xaml` dòng Số lẻ,
  `Services/UnitsFollower` (mở bản vẽ → Idle → khóa + `Database.Luprec`), `SettingsCommands.ApplyUnits` (Lưu / Áp chuẩn). UI: style `Tpa.Switch` trong `Dark.xaml`.

## Lưu ý

- LUPREC lưu trong file: tool đặt khi mở → AutoCAD coi bản vẽ có thay đổi (hỏi lưu khi đóng); ghi ngoài lệnh tạo một bước UNDO (chỉ khi số khác, một lần mỗi bản vẽ).
- Bản vẽ đã mở trước khi bấm Lưu với số mới chỉ theo khi đang là bản vẽ hiện hành lúc Lưu, hoặc lần mở sau.
