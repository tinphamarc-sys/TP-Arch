# 2026-12-26 — Claude Code (Claude 1) — rà "tự do" (TD), phần 5: chỉ trần, len

Nhánh: `claude1/tu-do-noi-that` (nền #180) → `thu-nghiem`. Spec: `docs/specs/interior/ceiling-molding.md` mục "Bấm chọn", "Sửa bằng lệnh AutoCAD"; `skirting.md`. Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 37: mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách; hình ngay sau lệnh và sau khi tool chạy xong phải như nhau.
- Đo bằng `tudo` trước khi sửa: lật, phóng cả phòng thì gân chỉ trần vẽ lại sai chỗ, sai cỡ; EXPLODE thì mất gân; OOPS chỉ đưa mép về, thiếu tám nét kia; đổi màu, layer của gân bị trả về. Dải chỉ trên mặt cắt xoay, lật, phóng xong là nằm ngang trở lại.
- Bấm vào một gân rồi Delete chỉ mất gân đó, tool lại vẽ nó ra ngay.

## Đã làm
- **Bấm vào nét nào của dải cũng là chọn cả dải**: Delete, MOVE, COPY, đổi màu, đổi layer làm trên cả dải, không sót nét. Quét khung trúng mép cũng vậy. Tay nắm chỉ hiện ở mép. Muốn đúng một nét thì quét khung trúng riêng nét đó, hoặc Shift + bấm bỏ các nét khác.
- **Dời, xoay, lật, phóng, kéo, cắt, nối, chép, xóa rồi OOPS**: mọi nét ở đúng chỗ người dùng để, giữ màu, layer; Rộng × Cao đổi theo khi phóng, phía tường đổi theo khi lật.
- **Cắt ngang cả dải (TRIM, BREAK)**: thành hai dải, đầu mới đúng chỗ cắt, thẳng hay chéo đều giữ; trên mặt cắt cũng vậy. JOIN thì lại một dải: chọn cả dải, AutoCAD nối mép với nét đầu của chính dải ấy thành một vòng lẫn lộn, tool xếp lại đủ nét.
- **Sửa hoặc xóa riêng một nét**: nét ấy là của người dùng, tool không vẽ lại.
- **EXPLODE, đóng block**: các nét ở lại đúng chỗ, thành nét thường.
- **Kéo tay nắm bằng chuột rồi Ctrl+Z một lần là về**, với mọi đối tượng của tool, không riêng chỉ trần. Trước đó phải bấm hai lần: lúc kéo, AutoCAD tự tạo rồi xóa vài thứ tạm cho dim động, tool đếm nhầm thành việc của người dùng.
- **Dải chỉ, len trên mặt cắt, mặt đứng**: nằm nghiêng, dựng đứng, lộn ngược, phóng đều được. Dời hay chép cả hình cắt thì nét tường phía sau vẫn bị che, xóa dải thì nét ấy hiện lại đủ dài.

## Tự chốt (người dùng đổi lại được)
- Bấm = cả dải; quét khung trúng mép = cả dải; quét trúng riêng một gân = đúng nét đó. STRETCH thì khung vẫn chọn từng đỉnh.
- Trên mặt cắt, kéo một đầu dải thì góc gấp giữa đứng yên (góc tường không đổi chỗ).
- Bẻ gãy, uốn cong nét đáy của dải trên mặt cắt: không còn là dải chỉ, mọi nét ở lại thành nét thường, báo một dòng.

## Biết trước
- Cắt chéo dải trên mặt cắt: tool đọc là cắt đứng.
- Lấy lại nét đã xóa riêng: Ctrl+Z, hoặc gạt [Gân | Viền] hai lần.
- Lúc vẽ, dải trên mặt cắt chỉ chạy ngang; vẽ xong thì xoay được.

## Kiểm tra
- Core: 4.332/4.332. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot): 15 kịch bản, 339 bước kiểm, đạt hết — 4 kịch bản của phần này (91 bước), 11 kịch bản cũ chạy lại (248 bước).
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

- `docs/CHANGELOG.md` thiếu dòng của phần 2, 3, 4 (#178, #179, #180): thêm luôn ở nhánh này.

## Việc tiếp
TD phần 6: tag tường, dấu cos, tên bản vẽ (đang làm). Rồi bảng thống kê, khung mặt cắt / trích đoạn, tờ, bộ triển khai.
