# ADR-0032: Hốc tường là block đứng riêng, gắn vào tường chỉ lúc dựng hình

Trạng thái: Chấp nhận (2026-12-18 — spec `docs/specs/walls/niche.md` mục "Bản đã code"; người dùng chốt "code 1 lượt cho xong luôn", làm cả tường tool lẫn nét CAD / nền đối tác).

## Bối cảnh

Spec lượt đầu định lưu hốc trên tường tool như cửa (`WallOpening` + trường mới `NicheDepth` / `NicheSide`) và dùng block riêng chỉ cho tường nét CAD / nền đối tác — hai đường
dữ liệu, hai bộ vẽ, đổi schema tường. Người dùng muốn "vẽ tự do nhất", hốc hình bất kỳ (phím N), và hốc phải có trên mặt cắt / mặt đứng triển khai cho CẢ hai loại tường.

## Quyết định

1. Mọi hốc = MỘT bản chèn block tool `TPA_HOC_…` (định nghĩa dùng chung theo hình: `TPA_HOC_600x100`, `…_XUYEN`, `TPA_HOC_TD_<băm>`), dữ liệu `WallNiche` (`tpa.niche` v1)
   trên bản chèn, vân tay `BimKinds.Niche`. Chỗ đặt = phép biến đổi của bản chèn (gốc = mép đầu miệng, X dọc miệng, Y vào tường).
2. Mặt bằng chính: block tự khoét bằng wipeout (che quá mặt tường 20 mm) + nét tường cắt + polyline kín nét thấy — tường tool / nét đối tác KHÔNG bị sửa.
3. Dựng hình triển khai: `NicheRules.Attach` gắn hốc vào BẢN CHÉP tường (`Wall.Niches`, có `DataMember` để bản chép JSON giữ, nhưng không bao giờ ghi vào bản vẽ) → cùng bộ dựng
   hình Core (`WallGeometry`, mặt cắt, mặt đứng) như cửa.

## Hệ quả

- Không đổi schema tường, không migration. MOVE / ROTATE / MIRROR / SCALE / xóa hốc bằng lệnh AutoCAD là đủ (mục 29); đối tác thấy block có tên + thuộc tính ẩn.
- Hốc không "đi theo" tường khi dời tường (khác cửa) — dời tường thì dời hốc theo bằng tay.
- Wipeout phụ thuộc WIPEOUTFRAME của bản vẽ (khung trùng nét thấy miệng hốc, cùng layer); in ra đúng khi WIPEOUTFRAME = 0 / 2.
- Hình triển khai chưa tự biết hốc vừa đổi — bấm ⟳ (giai đoạn sau: theo dõi sửa block hốc như cửa).
