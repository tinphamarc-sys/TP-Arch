# Bàn giao — trạng thái hiện tại

> AI nào mở phiên mới: đọc `AGENTS.md` rồi file này. Cuối phiên: cập nhật file này (**ghi đè, giữ ngắn ~1 trang**) + viết nhật ký trong `docs/sessions/`.
> Kế hoạch đầy đủ: `docs/plan.md`. Bàn giao cũ (tới 24/12, có danh sách mục F chờ thử và ghi chú kỹ thuật đang mở): `docs/sessions/ban-giao-cu.md` — chỉ mở khi cần tra.

## CHỜ người dùng
- Nút gạt ở **Lưới trục** + "Cùng phía | Riêng": đề xuất bỏ. Panel **Cửa**: đề xuất giữ.
- Gộp `thu-nghiem` vào `main` (PR #158).

## Người dùng chốt 24/12 (chiều) — hướng làm từ nay
- **Vào vai người dùng tool**, đi từ tab đầu tới tab cuối để ra một bộ hồ sơ; thiết kế lại tab + bảng nhỏ: trực quan, tinh tế, gọn, **nhiều hình, icon, ít chữ**, nhìn vào là vẽ được ngay.
- **Được tùy chỉnh tool tùy ý**, miễn là triển khai bản vẽ nhanh nhất và dễ dùng nhất. Hồ sơ mẫu chỉ để tham khảo (AGENTS mục 35).
- **In PDF và file đối tác: làm SAU**, khi các phần khác đã hoàn thiện. In cả bộ PDF đang dở ở nhánh `claude1/in-pdf` (mới có trên máy nhà, chưa thử trong AutoCAD).
- **Mọi công cụ vẽ được tự do ở mọi hình**: mặt bằng, mặt cắt, mặt đứng (vd. dầm, sàn trên mặt cắt) — AGENTS mục 36.
- **Mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách**, tool không chặn, không hoàn lại; rà cả công cụ cũ — AGENTS mục 37.

## Claude 1 (trên máy người dùng)
**Mới nhất (25/12 — nhánh `claude1/do-mat-cat` → `thu-nghiem`, PR #175, xếp trên #174): ĐỒ NỘI THẤT ĐẶT THẲNG TRÊN MẶT CẮT / MẶT ĐỨNG.** Món tự đứng trên sàn (tủ bếp trên treo đúng cao), áp sát tường, má cửa, món bên cạnh;
đầu bảng nhỏ có ba ô hình Bằng · Đứng · Bên, bấm ô nào vẽ mặt đó ngay trong lệnh. Bảng đồ chỉ đếm món ở mặt bằng. Spec `ui/draw-any-view.md` mục 11; nhật ký `2026-12-25-claude-do-mat-cat.md`. F 2222–2227.

**Việc tiếp:**
1. VH3 còn: trần giật cấp, khe rèm, khe LED vẽ thẳng trên mặt cắt / mặt đứng (nay chỉ vẽ được trên mặt bằng của bộ Triển khai phòng). Dùng lại `SectionBays` (phòng quanh con trỏ), `SectionScene`, `SectionSteering`, `DimFigure`.
2. TD: robot rà "tự do" mọi loại đối tượng; chỗ code đang trả về / khóa đã liệt kê ở nhật ký lượt 8.
3. BH2 (xem trước trên tab Trục & Cos, thẻ tờ ở tab Hồ sơ), BH3 (mọi bảng nhỏ bằng hình — dùng `DimFigure`).
4. Khung tên cho bộ triển khai (ô "Đặt vào khung bản vẽ" đang luôn mờ, bộ mới không có khung).
5. Công cụ còn thiếu theo `docs/de-xuat/2026-12-24-ho-so-mau.md`: HM3, HM8, HM2, HM4, HM9, HM6, HM5, HM7. Sau cùng: in PDF, file đối tác.

**Các lượt trước, 24–25/12** (chi tiết ở nhật ký cùng tên):

| Lượt | Việc | PR | F |
| --- | --- | --- | --- |
| 12 | đồ nội thất đặt thẳng trên mặt cắt / mặt đứng | #175 | 2222–2227 |
| 11 | chỉ trần, len vẽ thẳng trên mặt cắt / mặt đứng | #174 | 2218–2221 |
| 10 | cửa trên mặt cắt / mặt đứng là một khối, vẽ theo mẫu của mã cửa | #173 | 2213–2217 |
| 9 | cửa, cửa sổ, hốc trên mặt cắt / mặt đứng (VH2) | #172 | 2203–2212 |
| 8 | vẽ sàn, dầm, tường, cột trên mặt cắt / mặt đứng (VH1) | #171 | 2191–2202 |
| 7 | tường khép góc, tab bằng hình (ADR-0035) | #169, #170 | 2178–2190 |
| 6 | bảng Thiết lập bộ | #168 | 2172–2177 |
| 5 | kéo cửa bằng tay nắm | #166 | 2167–2171 |
| 4 | cửa rời tường vẫn là cửa | #165 | 2159–2166 |
| 3 | len theo cửa | #164 | 2153–2158 |
| 2 | phòng trên nét CAD; len, chỉ trần vẽ trước tag | #163 | 2147–2152 |
| 1 | thêm 6 kịch bản robot | #162 | — |

**Biết trước, chưa làm:**
- Đặt phòng ở chỗ chưa khép kín: AutoCAD bật hộp thoại tiếng Anh "A closed boundary cannot be determined".
- Dời cả bức tường thì len không theo. Kéo đầu tường qua cửa thì bị từ chối. Đổi màu tường bằng Properties rồi sửa cửa thì tường về ByLayer.
- Đầu tường chạm giữa đoạn đầu của chính nó: chưa tự nối chữ T.
- Triển khai phòng nét CAD chưa vẽ tường / cửa trên mặt cắt. COPY tag phòng giữ nguyên số.

## Claude 2 (web)
Xem `docs/de-xuat/` (PR #160): ba đề xuất đã được ĐỒNG Ý kèm điểm đổi. Đề xuất 1 (in cả bộ PDF) Claude 1 làm trọn (đã có code trên máy).
**Việc tiếp: soát bù #161–#167** (người dùng bảo gộp ngày 24/12 nên đã vào `thu-nghiem` trước khi soát; thấy lỗi thì mở PR sửa hoặc ghi vào PR #158), **rồi soát #168 → #169 → #170 → #171 → #172 → #173 → #174 → #175** (xếp chồng, soát theo thứ tự).

## Cách người dùng làm việc
- Treo máy cho hai AI tự làm (`docs/HAI-AI.md`), ít thời gian ngồi duyệt. Báo bằng tiếng Việt ngắn, dễ hiểu.
- Có hai máy. Máy thứ hai: màn hình chính dựng dọc, chỉ có AutoCAD 2021 → robot chạy `-Cho duoi -AcadVersion 2021`, không đụng AutoCAD người dùng đang mở.
- Thử bản của một nhánh trên PC: `THU-NHANH.bat` (AutoCAD thử riêng: `THU-SONG-SONG.bat`). Phát hành: người dùng tự bấm Actions → release.
