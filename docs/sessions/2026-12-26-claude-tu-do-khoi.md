# 2026-12-26 — Claude Code (Claude 1) — rà "tự do" (TD), phần 4: khối Tường, khối Vật dụng đang đóng

Nhánh: `claude1/tu-do-khoi` (nền #179) → `thu-nghiem`. Spec: `docs/specs/project/room-deploy.md` mục "Sửa khối tầng đang đóng", ADR-0022 ghi chú 26/12. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 37: mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách; hình ngay sau lệnh và sau khi tool chạy xong phải như nhau.
- Khối Hệ trục đã nhận đủ từ phần 1. Khối Tường, khối Vật dụng thì chưa: dời khối rồi mở ra, tường nhảy về chỗ cũ; EXPLODE ra thì cửa bị vẽ đôi; xóa khối thì bảng thống kê vẫn đếm tường trong đó.

## Đã làm
- **Dời, xoay, lật, phóng, kéo tay nắm khối đang đóng**: khối nằm đúng chỗ người dùng để, mở ra thì tường, cửa, cột, đồ đúng chỗ đang thấy. Một lần Ctrl+Z.
- **EXPLODE khối Tường**: tường, cửa ra Model vẫn là của tool, bấm chọn, sửa, xóa như thường. EXPLODE cả bản chép thì thành nhà thứ hai thật.
- **Xóa khối**: bảng thống kê tường đổi ngay; OOPS, Ctrl+Z thì đếm lại.
- **Cắt rồi dán khối**: bản dán thành khối gốc, dời tiếp vẫn đúng.
- **Bộ triển khai phòng** đang có: dời riêng khối Tường, dời / xoay / lật cả mặt bằng thì hình trong bộ vẫn đúng phòng. Lật cả mặt bằng: trước đây hình trong bộ bị quay nửa vòng, nay lật đúng như mặt bằng.
- **Lưới có trục cung kéo đầu bằng tay** (lỗi cũ, gặp khi thử lật lưới): lưới đặt xoay thì đầu cung vẽ lệch; nay đi theo lưới.
- Phóng cả tường 1,5 lần: thôi báo nhầm "không co giãn được" khi tường đã phóng đúng.
- **Máy thử** (không đụng tool): lúc không ai ngồi máy, AutoCAD thử nhảy lên trước, robot giành lại chỗ làm ô gõ số đóng trước khi kịp Enter → các bước gõ số báo hỏng oan. Nay robot chờ gõ xong mới nhường (ADR-0034).

## Tự chốt (người dùng đổi lại được)
- Dời riêng khối Tường thì lưới và đồ đứng yên. Muốn dời cả mặt bằng thì chọn cả ba khối.
- COPY khối đang đóng = chép hình, bảng thống kê không đếm thêm (như trước). EXPLODE bản chép mới thành nhà thật.
- Kéo méo khối (hai chiều phóng khác nhau): giữ hình, số liệu trong khối giữ như cũ, báo một dòng.

## Biết trước
- Khối tường trên mặt cắt phòng của bộ triển khai (`…-MCA-…`): vẫn như trước, dời là dời hình.
- Khối của đối tác (xref, block nhận về): chưa xét (phần đối tác làm sau cùng).

## Kiểm tra
- Core: 4.214/4.214. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot): 26 kịch bản, 705 bước kiểm, đạt hết — 3 kịch bản của phần này (115 bước), 23 kịch bản cũ chạy lại (590 bước). `tu-do-tuong-14` lần đầu báo hỏng 8 bước gõ số vì lỗi máy thử nói trên; sửa máy thử rồi chạy lại: 40/40.
- Nhà 32 phòng, 128 tường: dời khối đang đóng xong trong khoảng 0,2–0,35 giây.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

## Việc tiếp
TD phần 5: chỉ trần, len (đang làm). Rồi tag tường, dấu cos, bảng thống kê, khung mặt cắt / trích đoạn, tờ, bộ triển khai.
