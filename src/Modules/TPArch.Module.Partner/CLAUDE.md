# Module Đối tác (TPArch.Module.Partner) — chặng I

Spec: `docs/specs/interop/README.md`. Quyết định: ADR-0011 (+ ADR-0010). Nguyên tắc chung: AGENTS.md mục "Nguyên tắc cốt lõi: tương thích
đối tác".

## Vai trò

- `Services/IndexWriter`: trước mỗi lần LƯU (`Database.BeginSave`) ghi mục lục `TPA_INDEX` (NOD) = vân tay mọi đối tượng gốc. Lỗi chỉ ghi log.
- `TPA_PARTNER_SCAN` (`Commands/PartnerCommands`): chọn file đối tác (hoặc cả thư mục) → `Services/PartnerScanner` đọc ngầm
  (ReadDwgFile, không sửa file đó) → `ChangeScanner.Compare` (Core, so 3 chiều) → I1 in ra dòng lệnh, lưu `PartnerRuntime.LastScan`.
- I2 (sắp làm): tab bảng thay đổi, áp từng mục / áp hết trong giao dịch riêng, cảnh báo xung đột, nhật ký `TPA_CHANGELOG`; các module đăng
  ký bộ áp cho loại đối tượng của mình.

## Quy tắc

- Module này CHỈ đọc vân tay (`TPArch.Cad.AutoCAD.Interop.Fingerprints`) — không tham chiếu module khác.
- Đóng vân tay là việc của module vẽ đối tượng (`Fingerprints.Stamp` ngay sau khi vẽ / vẽ lại).
- Logic so sánh / đọc số liệu ở Core `TPArch.Core.Interop` (có test) — không viết ở đây.
