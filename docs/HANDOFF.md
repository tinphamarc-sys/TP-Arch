# Bàn giao — trạng thái hiện tại

> AI nào mở phiên mới: đọc `AGENTS.md` rồi file này. Cuối phiên: cập nhật file này (**ghi đè, giữ ngắn ~1 trang**) + viết nhật ký trong `docs/sessions/`.
> Kế hoạch đầy đủ: `docs/plan.md`. Bàn giao cũ (tới 24/12, có danh sách mục F chờ thử và ghi chú kỹ thuật đang mở): `docs/sessions/ban-giao-cu.md` — chỉ mở khi cần tra.

## CHỜ người dùng
- Nút gạt ở **Lưới trục** + "Cùng phía | Riêng": đề xuất bỏ. Panel **Cửa**: đề xuất giữ.
- Gộp `thu-nghiem` vào `main` (PR #158).

## Người dùng chốt 24/12 (chiều) — hướng làm từ nay
- **Vào vai người dùng tool**, đi từ tab đầu tới tab cuối để ra một bộ hồ sơ; thiết kế lại tab + bảng nhỏ: trực quan, tinh tế, gọn, **nhiều hình, icon, ít chữ**, nhìn vào là vẽ được ngay.
- **Được tùy chỉnh tool tùy ý**, miễn là triển khai bản vẽ nhanh nhất và dễ dùng nhất. Hồ sơ mẫu chỉ để tham khảo (AGENTS mục 35).
- **In PDF và file đối tác: làm SAU**, khi các phần khác đã hoàn thiện. In cả bộ PDF đang dở ở nhánh `claude1/in-pdf` (chưa thử trong AutoCAD).
- **Mọi công cụ vẽ được tự do ở mọi hình**: mặt bằng, mặt cắt, mặt đứng (vd. dầm, sàn trên mặt cắt) — AGENTS mục 36.
- **Mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách**, tool không chặn, không hoàn lại; rà cả công cụ cũ — AGENTS mục 37.

## Claude 1 (trên máy người dùng)
**Mới nhất (24/12, lượt 8 — nhánh `claude1/ve-moi-hinh` → `thu-nghiem`, nền PR #170): VẼ TRÊN MẶT CẮT / MẶT ĐỨNG (VH1).** Công tắc Bằng · Cắt · Đứng ở đầu tab Kiến trúc; sàn, dầm, tường, cột vẽ rời, không cần tầng / trục /
mặt bằng; tường tự đầy từ sàn tới đáy dầm, dầm tự treo dưới sàn. Món vẽ ra là polyline thường, sửa bằng lệnh AutoCAD thì tool nhận lại. Bảng nhỏ mẫu mới: số gõ thẳng trên hình. Spec `ui/draw-any-view.md`; nhật ký
`2026-12-24-claude-ve-moi-hinh.md`. F 2191–2202.

**Việc tiếp:**
1. VH2 cửa, cửa sổ, hốc trên tường mặt cắt / mặt đứng → VH3 len, chỉ trần, đồ theo hình đang chọn; trần giật cấp, khe rèm, khe LED.
2. TD: robot rà "tự do" mọi loại đối tượng; chỗ code đang trả về / khóa đã liệt kê ở nhật ký lượt 8.
3. BH2 (xem trước trên tab Trục & Cos, thẻ tờ ở tab Hồ sơ), BH3 (mọi bảng nhỏ bằng hình — dùng `DimFigure`).
4. Khung tên cho bộ triển khai (ô "Đặt vào khung bản vẽ" đang luôn mờ, bộ mới không có khung).
5. Công cụ còn thiếu theo `docs/de-xuat/2026-12-24-ho-so-mau.md`: HM3, HM8, HM2, HM4, HM9, HM6, HM5, HM7. Sau cùng: in PDF, file đối tác.

**Các lượt trước trong ngày** (chi tiết ở nhật ký cùng tên):

| Lượt | Việc | PR | F |
| --- | --- | --- | --- |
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
**Việc tiếp: soát bù #161–#167** (người dùng bảo gộp ngày 24/12 nên đã vào `thu-nghiem` trước khi soát; thấy lỗi thì mở PR sửa hoặc ghi vào PR #158), **rồi soát #168 → #169 → #170 → PR vẽ mặt cắt** (xếp chồng, soát theo thứ tự).

## Cách người dùng làm việc
- Treo máy cho hai AI tự làm (`docs/HAI-AI.md`), ít thời gian ngồi duyệt. Báo bằng tiếng Việt ngắn, dễ hiểu.
- Thử bản của một nhánh trên PC: `THU-NHANH.bat` (AutoCAD thử riêng: `THU-SONG-SONG.bat`). Phát hành: người dùng tự bấm Actions → release.
