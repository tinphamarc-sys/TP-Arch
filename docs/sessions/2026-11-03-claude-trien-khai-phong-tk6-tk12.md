# 2026-11-03 — Claude Code (web) — Triển khai phòng làm lại TK6–TK12

Nhánh / PR: `claude/jolly-feynman-2xr104` (làm lại từ `main` sau PR #41), PR mới.

## Người dùng yêu cầu
- (02/11) Ảnh bảng Vật liệu: đổi hatch không có chỗ cập nhật bản vẽ → PR #41 (Lưu Tiêu chuẩn tự vẽ lại), đã merge.
- (02/11) Review dài "TP-ARCH – REVIEW VÀ KHẮC PHỤC MODULE TRIỂN KHAI PHÒNG" + 5 ảnh (xem trước xô lệch, hồ sơ mẫu IGCONS WC02): bộ là một block, A–D chỉ là khung,
  mặt bằng có bản sao ngoài khung, ký hiệu đè nhau, thiếu trần / sàn / cửa / lanh tô / dầm, hatch sai, tiêu đề có gạch chân, khổ giấy / chữ không hợp, cần layout
  engine, viền bao, chuẩn nét / chữ / dim, chọn → xem → sửa, xem trước tương tác, bảng chia nhóm. "Không sửa code ngay — phân tích và đưa kế hoạch."

## Người dùng đã chốt (trong chat)
- Khung giấy trên Model; bấm đối tượng → panel cấu kiện gốc (nét sửa tay giữ, grip để sau); thiếu cấu tạo → mặc định ⚙ Tiêu chuẩn, sửa được, lưu vào phòng;
  làm hết rồi thử một lần. Kế hoạch duyệt. → ADR-0016, spec room-deploy mục TK6–TK12.

## Đã làm
- Core: `Settings/Construction.cs` (+ `ProjectSettings.Construction`, standards), `Room` lớp sàn / trần / sàn kết cấu / len / phào, `SectionSolid.SourceKind / SourceId`,
  `Geometry/PolygonClip.cs` (`PolygonClip`, `LabelPlacement`), `Project/RoomDeployLayout.cs` viết lại (mặt bằng từ dữ liệu, mặt cắt diện tường, dim / cos, tiêu đề,
  xếp hình, khổ + tỷ lệ tự, viền), `Project/RoomDeployTags.cs` (thẻ, vân tay, layer chuẩn), `RoomDeploy` (khổ, viền, handles, neo, dấu nguồn), mẫu mang khổ / viền / lớp.
- Module Công trình: `RoomDeployRenderer` viết lại (neo + nét rời, ⟳ giữ sửa tay, bộ cũ tự chuyển), `RoomDeployWatcher`, lệnh `TPA_ROOM_DEPLOY_SYNC`, lọc nét `TPA_REPR` ở
  trích đoạn / kịch bản; bảng `RoomDeployDialog` chia nhóm + VM; `RoomDeployPreview` tương tác. Cad: `Fingerprints.IsDeployRepresentation` (quét / nhận nuôi bỏ qua).
- Tài liệu: ADR-0016 (+ README, ADR-0015 ghi thay một phần), spec, plan, HANDOFF, CHANGELOG, CLAUDE.md module, F 695–706 thay mới.

## Kiểm tra
- Test Core: 983 xanh. Biên dịch thử (stub AutoCAD + XAML) xanh, khóa XAML đủ. Build PR: chờ CI. Người dùng thử AutoCAD: chưa.

## Còn dở / việc tiếp theo
- Chờ người dùng thử F 695–706. Để sau: grip trên hình triển khai, mặt bằng lát gạch theo lưới / trần giật cấp, mặt cắt không gian (đường cắt tự do), bảng thống
  kê theo phòng, hình đứng đồ nội thất (`Furniture.Height`), ô "Cấu tạo mặc định" trên tab ⚙ Tiêu chuẩn.
- Rủi ro cần xem khi thử: tốc độ ⟳ / tự vẽ lại trên file lớn (mỗi lệnh có đổi block → đọc lại nguồn của mọi bộ); hai bước Ctrl+Z sau khi sửa cấu kiện.
