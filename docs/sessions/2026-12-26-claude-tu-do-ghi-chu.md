# 2026-12-26 — Claude Code (Claude 1) — rà "tự do" (TD), phần 6: tag tường, ký hiệu cos, tên bản vẽ

Nhánh: `claude1/tu-do-ghi-chu` (nền #181) → `thu-nghiem`. Spec: `docs/specs/project/tags-v2.md` mục "Sửa tay", `docs/specs/project/README.md` mục "Sửa tay", "Tạo tầng". Máy thứ hai của người dùng (chỉ có AutoCAD 2021).

## Vì sao làm
- AGENTS mục 37: mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách; hình ngay sau lệnh và sau khi tool chạy xong phải như nhau.
- Đo bằng `tudo` trước khi sửa: ⟳ xóa hết tag tường rồi vẽ lại → tag xoay, lật, phóng, đổi màu, gõ chữ đều mất; tag đã xóa hiện lại. Tên bản vẽ dời tay bị kéo về giữa lưới. Ký hiệu cos phóng, lật bị trả về cỡ cũ; đổi màu không thấy gì vì nét trong khối có màu riêng.

## Đã làm
- **Tag tường**: ⟳ sửa ngay trên tag đang có. Mỗi tag có một dòng sổ: bám đoạn tường nào, đoạn đó nằm ở đâu, tool đặt tag ở đâu lần trước. So với bản vẽ là biết người dùng đã đổi gì → chỗ, góc, cỡ, lật, chữ, màu, layer đều giữ.
  Tag chưa ai đụng thì đi theo tường như trước. Tag đã xóa thôi vẽ, tới khi bấm **Tag tường** lại; tag xóa bằng bản cũ của tool cũng vậy. Chép thêm một tag cạnh tường: thành tag thứ hai của tường đó.
- **Tách, cắt, xóa tường, lật và chép cả mặt bằng, đóng mở khối tầng, xóa lưới vẽ lại**: tường nào đúng tag tường nấy, không chồng hai tag.
- **Tên bản vẽ**: lưới dời thì tên theo, giữ khoảng người dùng đã để; đổi tỷ lệ thì phóng tại chỗ. Nét gạch chân dài theo chữ.
- **Ký hiệu cos**: giữ cỡ, chiều lật, góc; số dài ra thì nét ngang dài theo, về phía trống. Dời ra ngoài mặt bằng vẫn giữ cỡ của mặt bằng đó.
- **Khối ký hiệu người dùng mở ra vẽ thêm (BEDIT), đổi sang khối khác, khối động**: tool chỉ thay chữ.
- **Màu**: nét, chữ trong tag, cos, tên bản vẽ theo màu bản chèn → đổi màu là thấy ngay.
- **Chữ thuộc tính sau khi lật**: đọc xuôi, nằm đúng chỗ trong hình lật; dùng chung cho cửa, cột, tên phòng, khung tên (`AttributeEdits`).
- **"Tạo tầng" bấm lại không làm mất tầng**: trước đây mọi tầng thành tầng mới → tên bản vẽ ghi "TẦNG ĐÃ XÓA", cos ghi "?", tường mất tầng. Giờ tầng nào giữ tầng nấy theo thứ tự, chỉ đổi cos, cao; tên, tỷ lệ, cao dầm riêng cũng giữ.

## Tự chốt (người dùng đổi lại được)
- Tag đã xóa hiện lại khi bấm nút Tag tường (không phải khi bấm ⟳).
- Số tầng thêm bớt khi "Tạo tầng": tầng trên cùng tên "Mái" vẫn là "Mái", tầng mới chen vào dưới nó.
- Bản chép riêng của tên bản vẽ là khối thường (một mặt bằng chỉ có một tên do tool viết).

## Biết trước
- Tag dời tay mà chỉ lật riêng bức tường của nó: tag có thể nằm phía bên kia tường.
- Ký hiệu cos của bản vẽ cũ nằm trong mặt bằng có tỷ lệ riêng, dời ra ngoài trước lần ⟳ đầu tiên thì lấy tỷ lệ chung.
- Đổi tỷ lệ, tên đặt tay ở yên chỗ nên có thể chạm bóng tên trục.

## Kiểm tra
- Core: 4.387/4.387. Build 2021 và 2025: 0 lỗi.
- AutoCAD 2021 thật (robot): 35 kịch bản, 792 bước kiểm, đạt hết — 6 kịch bản của phần này (77 bước), 29 kịch bản cũ chạy lại (715 bước). Bản vẽ làm bằng bản cũ của tool (tag đã xóa, tên và cos đã dời) mở lên, bấm ⟳ hai lần: giữ nguyên.
- Chưa thử: AutoCAD 2025 thật, chuột thật, bản vẽ thật.

## Việc tiếp
TD phần 7: bảng thống kê (đang làm). Rồi khung mặt cắt / trích đoạn, tờ, bộ triển khai.
