# Trát tường 4 mặt

Trạng thái: Đã duyệt · Giai đoạn: P1 · Ảnh: `01-shop-tuong.png` nhóm "2. Trát tường"

## Giao diện

Bảng 4 dòng Trái / Phải / Trên / Dưới × cột: Kiểu trát (Trát trong / Trát ngoài / Không trát) · Dày · Hết · Cao.
"Hết" chọn → trát hết chiều cao tường, ô Cao khóa và hiện chiều cao tường. Dòng Trên / Dưới không có Hết / Cao.
Mặc định giống ảnh: Trái = Trát trong 15 Hết; Phải = Trát ngoài 15, cao 2700; Trên / Dưới = Không trát 15.

## Quy tắc (Core: `WallQuantities`)

- `L` = chiều dài tim tường (tổng các đoạn của nét tim), `t` = dày, `H` = cao tường.
- Xây (m³) = L × t × H (P2 trừ lỗ mở, cột).
- Trát mặt Trái / Phải (m²) = L × Hf, với Hf = H nếu "Hết", ngược lại min(Cao, H). Không trát → 0.
- Trát Trên / Dưới (m²) = L × t nếu có trát.
- Trên mặt bằng: nét trát dời ra ngoài mép tương ứng một khoảng = dày trát (mặt trái ra phía trái, mặt phải ra phía phải).

## Ca kiểm thử

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Xây | L 4500, t 200, H 3600 | 3.24 m³ |
| Trát hết | Trái hết, H 3200, L 4500 | 14.4 m² |
| Trát theo cao | Phải cao 2700 | 12.15 m² |
| Cao > H | Cao 4000, H 3200 | dùng 3200 |
| Trên | trát, t 110 | 0.495 m² |
