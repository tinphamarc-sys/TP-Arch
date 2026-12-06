# ADR-0025: Vẽ tự do, vẽ nhanh — vẽ trước định nghĩa sau, tab = nút tạo, mini panel = sửa

Trạng thái: Chấp nhận (2026-12-06, người dùng chốt 9 câu 05–06/12). Spec `docs/specs/ui/free-drawing.md`. Thay bố trí tab của ADR-0007 (theo quy trình BIM) từ chặng V2;
giữ mọi nguyên tắc khác (tương thích đối tác ADR-0011, tự do sửa mục 29, tốc độ mục 33).

## Bối cảnh

Tool lớn dần theo "quy trình chuẩn BIM" (ADR-0007): nhiều lệnh đòi có tầng, lưới, khung mặt bằng tầng, tường tool… trước ("chưa có lưới trục — tạo lưới trước", "chưa có
tầng", "chưa có mặt bằng tầng" — ~25 chỗ), lưới tự kéo trục về khi sửa không hợp lệ, cùng một chức năng có nút ở tab lẫn mini panel. Người dùng (05/12): "tool không được
phép ràng buộc bất cứ thao tác nào của người dùng, tool chỉ là công cụ để vẽ … vẽ trước, định nghĩa sau … không muốn tab chính hoặc minitab có các nút chức năng y hệt nhau
nhưng lại nằm lung tung".

## Quyết định

1. **Vẽ trước, định nghĩa sau**: mọi nút vẽ / triển khai chạy trên bản vẽ trống và đối tượng chưa chuẩn tool; thiếu thông tin → mặc định / gõ tay, không chặn, không tự hoàn tác.
2. **Thông tin dự án là gợi ý**: tầng / cos / lưới / thông tin dự án chỉ áp khi người dùng bật Đồng bộ trên mini panel; đối tượng mới không tự gắn tầng (câu 4).
3. **Mỗi chức năng một chỗ**: tab = nút tạo; mini panel hai lớp = sửa; dòng lệnh `[Lưới/Nét]` = tùy chọn khi vẽ. Bảng lệnh → chỗ bấm có test chặn trùng / thiếu.
4. **Thanh icon 7 ô**: Dự án · Trục & Cos · Vẽ · Triển khai · Thống kê · Xuất bản · Đối tác (+ ⚙, Trợ giúp). Bỏ Quy trình, ô tầng đang vẽ, khung tầng bắt buộc.
5. Làm theo chặng V0 → V1 (gỡ ràng buộc) → V2 → V3 → V4 → V6 → V5 → V7 → V8 → V9; dời giao diện không đổi logic lệnh, lệnh `TPA_*` giữ tên, thuật toán đã có dùng lại.

## Hệ quả

- Dữ liệu: đối tượng có `LevelId` rỗng là hợp lệ (renderer, thống kê, mặt cắt phải chấp nhận); bản vẽ cũ giữ tầng / khung tầng / kịch bản và vẫn ⟳ được.
- Lệnh vẽ theo lưới / theo tầng thành tùy chọn của lệnh tự do (không lưới → đặt tự do).
- `GridAxisSync` không còn "từ chối → vẽ thẳng lại": giữ đúng hình người sửa.
- Spec / test cũ nói "bắt buộc tầng / lưới / khung" phải sửa theo trong chặng tương ứng.
