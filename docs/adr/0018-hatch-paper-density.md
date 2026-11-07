# ADR-0018: Hatch vật liệu theo mật độ trên giấy — tỉ lệ hatch tự tính

Trạng thái: Đã chốt (2026-11-07, người dùng yêu cầu "tỉ lệ hatch tự tính, chuẩn theo tỷ lệ bản vẽ, không quá dày / quá thưa" khi gửi bảng hatch vật liệu công ty).

## Bối cảnh

Vật liệu lưu `hatchScale` là SỐ CỐ ĐỊNH (vd. 200) và chỉ được nhân tay theo tỷ lệ trong tab ⚙ Tiêu chuẩn. Ba lỗi làm hatch lúc quá dày, lúc quá thưa:
1. Cùng tên mẫu, AutoCAD đọc **acadiso.pat** (bản vẽ hệ mét, MEASUREMENT = 1) hoặc **acad.pat** (hệ inch) — kích thước chênh 25,4 lần (ANSI31: 3,175 / 0,125).
2. Mỗi mẫu một cỡ gốc riêng (ANSI31 3,175; AR-CONC hạt ~40; mẫu công ty bất kỳ) → một số tỉ lệ chung không hợp mọi mẫu.
3. Triển khai phòng có khung 1:20 / 1:50 trong cùng bộ nhưng dùng chung một tỉ lệ; cột dùng hằng 10.

## Quyết định

1. Vật liệu lưu **mật độ** `hatchSpacing` = khoảng nét khi in (mm trên giấy, mặc định 2). `hatchScale` giữ làm DỰ PHÒNG (mẫu không đọc được định nghĩa).
   Trường mới có mặc định → không tăng `schemaVersion`.
2. Lúc vẽ: **tỉ lệ = mật độ × tỷ lệ khung nhìn ÷ khoảng nét gốc của mẫu** (Core `TPArch.Core.Hatching.HatchDensity`, có test). Khoảng nét gốc đo từ định nghĩa
   .pat: mỗi họ nét liền = khoảng giữa hai đường, họ nét đứt / chấm = √(khoảng × chu kỳ nét); gộp 1/s² = Σ 1/e² (mẫu ngẫu nhiên ra cỡ hạt nhìn thấy).
   Làm tròn 2 chữ số có nghĩa, kẹp [0,01; 100000]. SOLID = 1.
3. Định nghĩa đọc ĐÚNG file AutoCAD dùng cho bản vẽ (`HatchPatternCatalog.Find(name, db)`: mẫu người dùng = file riêng; mẫu có sẵn = acadiso.pat / acad.pat theo
   `db.Measurement`). Không đổi biến MEASUREMENT của người dùng (AGENTS 20).
4. Tỷ lệ khung nhìn: tường / cột = `ProjectSettings.DrawingScale`; triển khai phòng = tỷ lệ RIÊNG của từng khung (`RoomViewDrawing.Scale`).
5. ⚙ Tiêu chuẩn: cột "Tỉ lệ" thành **"Mật độ"** (mm khi in); bỏ logic nhân tay theo tỷ lệ (`SettingsRules.HatchScaleFor`).

## Hệ quả

- Cùng mật độ in ra như nhau ở 1:20 / 1:50 / 1:100 và ở bản vẽ inch / mm; mẫu riêng công ty (BT-01, AGAVEL, WOOD7…) tự đúng cỡ khi đọc được file .pat.
- Bản vẽ cũ: vật liệu chưa có `hatchSpacing` nhận 2 mm → lần vẽ lại sau, hatch đổi về mật độ chuẩn (đúng mục đích).
- Block tiết diện cột có tỉ lệ hatch trong khóa tên → đổi tỷ lệ bản vẽ thì block mới được tạo đúng mật độ.
- Mẫu máy chưa có → như trước: không hatch + cảnh báo.
