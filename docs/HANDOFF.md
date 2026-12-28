# Bàn giao — trạng thái hiện tại

> AI nào mở phiên mới: đọc `AGENTS.md` rồi file này. Cuối phiên: cập nhật file này (**ghi đè, giữ ngắn ~1 trang**) + viết nhật ký trong `docs/sessions/`.
> Kế hoạch đầy đủ: `docs/plan.md`. Bàn giao cũ (tới 24/12, có danh sách mục F chờ thử và ghi chú kỹ thuật đang mở): `docs/sessions/ban-giao-cu.md` — chỉ mở khi cần tra.

## CHỜ người dùng
- Nút gạt ở **Lưới trục** + "Cùng phía | Riêng": đề xuất bỏ. Panel **Cửa**: đề xuất giữ.
- **Bản phát hành kế tiếp**: 28/12 người dùng tự gộp #187 vào `thu-nghiem`, phát hành **0.6.4** từ `main` (chưa có #187, còn nút hình to), rồi bảo đưa #187 vào `main` để phát hành lại. Bấm Actions → release là việc của người dùng.
- PR #35 (cửa sổ 3D, nhánh cũ `claude/m1-bim-scene`, xung đột 27 file): còn cần không.

## Người dùng chốt 28/12
- **Nút icon nét mảnh, một tab Vẽ, nhóm Chuẩn hóa riêng, không có hàng Bằng · Cắt · Đứng, không có hàng kiểu hay dùng** (đã duyệt demo — ADR-0037, spec `ui/icon-tabs.md`). Đổi mặt bằng / cắt / đứng bằng M / C / D trên dòng lệnh. Kiểu chọn trên bảng nhỏ. Không làm lại nút hình to.

## Người dùng chốt 24/12 (chiều) — hướng làm từ nay
- **Vào vai người dùng tool**, đi từ tab đầu tới tab cuối để ra một bộ hồ sơ; thiết kế lại tab + bảng nhỏ: trực quan, tinh tế, gọn, **nhiều hình, icon, ít chữ**, nhìn vào là vẽ được ngay.
- **Được tùy chỉnh tool tùy ý**, miễn là triển khai bản vẽ nhanh nhất và dễ dùng nhất. Hồ sơ mẫu chỉ để tham khảo (AGENTS mục 35).
- **In PDF và file đối tác: làm SAU**, khi các phần khác đã hoàn thiện. In cả bộ PDF đang dở ở nhánh `claude1/in-pdf` (mới có trên máy nhà, chưa thử trong AutoCAD).
- **Mọi công cụ vẽ được tự do ở mọi hình**: mặt bằng, mặt cắt, mặt đứng (vd. dầm, sàn trên mặt cắt) — AGENTS mục 36.
- **Mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách**, tool không chặn, không hoàn lại; rà cả công cụ cũ — AGENTS mục 37.

## Claude 1 (trên máy người dùng)
**Mới nhất (28/12 — nhánh `claude1/nut-tinh-te` → `thu-nghiem`): NÚT ICON NÉT MẢNH (kiểu F)**. Tab Kiến trúc và Nội thất gộp lại thành một tab Vẽ tám nhóm, thấy hết trên một màn hình; tên nhóm ở cột trái,
icon nét 20 px, không nền; nút lấy từ nét CAD vào nhóm Chuẩn hóa; bỏ hàng kiểu hay dùng; thanh tab chỉ icon. Lệnh, gõ tắt, dữ liệu bản vẽ không đổi. Nhật ký `2026-12-28-claude-nut-tinh-te.md`. F 2328–2333.

**Việc tiếp:**
1. Dán, chèn cả nhà sang bản vẽ khác vẫn là tường, cửa thật (đang làm: nhánh `claude1/dan-nha`, trên máy thứ hai). Rồi trích đoạn lấy từ mặt cắt, mặt đứng (nay còn ra hình trống).
2. TD phần 9: hốc tường, trần trên mặt bằng, tờ, bộ triển khai; nét tường đã cắt hở rồi STRETCH tiếp. Đo bằng `tudo` trước khi sửa. Chỗ code đang trả về / khóa: nhật ký lượt 8.
3. BH2 (xem trước trên tab Trục & Cos, thẻ tờ ở tab Hồ sơ), BH3 (mọi bảng nhỏ bằng hình — dùng `DimFigure`).
4. Khung tên cho bộ triển khai (ô "Đặt vào khung bản vẽ" đang luôn mờ, bộ mới không có khung).
5. Công cụ còn thiếu theo `docs/de-xuat/2026-12-24-ho-so-mau.md`: HM3, HM8, HM2, HM4, HM9, HM6, HM5, HM7. Sau cùng: in PDF, file đối tác.

**Các lượt trước, 24–27/12** (chi tiết ở nhật ký cùng tên):

| Lượt | Việc | PR | F |
| --- | --- | --- | --- |
| 24 | nút icon nét mảnh, một tab Vẽ, đổi hình bằng C / D / M (ADR-0037) | #187 | 2328–2333 |
| 23 | bảng nhỏ "Khung nhìn": mặt cắt, mặt đứng, trích đoạn | #186 | 2310–2316 |
| 22 | rà "tự do" phần 8: đường cắt, khung mặt cắt, vùng trích, trích đoạn | #185 | 2302–2309 |
| 21 | sửa lỗi mặt cắt, mặt đứng, 3D mất tường (có từ 01/12, **bản phát hành 0.6.x cũng bị**; bản vẽ cũ bấm ⟳ là đủ) | #184 | 2299–2301 |
| 20 | rà "tự do" phần 7: bảng thống kê, danh mục | #183 | 2291–2298 |
| 19 | rà "tự do" phần 6: tag tường, ký hiệu cos, tên bản vẽ | #182 | 2284–2290 |
| 18 | rà "tự do" phần 5: chỉ trần, len | #181 | 2278–2283 |
| 17 | rà "tự do" phần 4: khối Tường, khối Vật dụng đang đóng | #180 | 2273–2277 |
| 16 | rà "tự do" phần 3: cột, dầm, sàn, chọn nhiều tường, gộp tường | #179 | 2264–2272 |
| 15 | rà "tự do" phần 2: tường, cửa, trát, tên phòng, diện tích, vách chung | #178 | 2246–2263 |
| 14 | rà "tự do" phần 1: lưới trục, trục cos, khối "Hệ trục" | #177 | 2236–2245 |
| 13 | trần giật cấp, khe rèm, khe LED vẽ thẳng trên mặt cắt / mặt đứng | #176 | 2228–2235 |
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
- Dời cả bức tường thì len không theo. Kéo đầu tường qua cửa thì bị từ chối. Bản vẽ cũ đã có hai tường chồng đôi thì không tự dọn.
- Đầu tường chạm giữa đoạn đầu của chính nó: chưa tự nối chữ T.
- Chèn nguyên một file có nhà rồi nổ ra: mỗi cửa ra hai khối chồng nhau; dán nhà giữa hai bản vẽ khác đơn vị: tường nhảy về cỡ cũ. Có từ trước, làm ở PR riêng.
- Triển khai phòng nét CAD chưa vẽ tường / cửa trên mặt cắt. COPY tag phòng giữ nguyên số.

## Claude 2 (web)
Xem `docs/de-xuat/` (PR #160): ba đề xuất đã được ĐỒNG Ý kèm điểm đổi. Đề xuất 1 (in cả bộ PDF) Claude 1 làm trọn (đã có code trên máy).
**Việc tiếp: soát #187 (nút nét mảnh), rồi soát bù #161–#186**: tất cả đã vào `main` ngày 27/12 theo lời người dùng ("pr vào main") trước khi soát; lời nhờ ở PR #158. Thấy lỗi thì mở PR sửa vào `thu-nghiem` hoặc ghi vào #158.

## Cách người dùng làm việc
- Treo máy cho hai AI tự làm (`docs/HAI-AI.md`), ít thời gian ngồi duyệt. Báo bằng tiếng Việt ngắn, dễ hiểu.
- Có hai máy. Máy thứ hai: màn hình chính dựng dọc, chỉ có AutoCAD 2021 → robot chạy `-Cho duoi -AcadVersion 2021`, không đụng AutoCAD người dùng đang mở.
- Thử bản của một nhánh trên PC: `THU-NHANH.bat` (AutoCAD thử riêng: `THU-SONG-SONG.bat`). Phát hành: người dùng tự bấm Actions → release.
