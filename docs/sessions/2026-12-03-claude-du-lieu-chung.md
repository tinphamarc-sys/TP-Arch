# 03/12 — Claude — Spec bộ dữ liệu chung file tổng + xref

Người dùng muốn file tổng và mọi xref luôn cùng một bộ thông tin dự án (tầng, lưới, thiết lập), mang qua máy khác mở là đủ. Hỏi 6 câu (grill-me), ghi spec
`docs/specs/project/project-share.md` + chặng DS1–DS6 trong plan. Chưa code — chờ duyệt.

Lượt 2 (người dùng: "Làm hết cả 6 chặng… bạn không cần test"; thêm mục BẮT BUỘC file CAD bình thường): code DS1–DS6 — Core `ProjectShare`, Project `ProjectShareStore`,
`ProjectShareWatcher`, icon `ShareChip`, lệnh `TPA_SHARE_ASSIGN / _APPLY / _SYNC`, Walls `TPA_WALL_TYPES_SYNC`, chuẩn hóa xref gán bộ. Test Core 1817, build 2021 + 2025. Không chạy AutoCAD — chờ F 1330–1338.
Gặp: ổ C còn ~1 GB → xóa thư mục thử cũ của AI trong scratchpad (acadtest, nugetfresh).


Lượt 3 (ảnh KIMTON_T3_MB: lưới đã chuẩn hóa không được nhận, không cập nhật hai chiều; người dùng nhắc lại: không can thiệp, đồng bộ chỉ lưu thông số, báo → bấm mới ghi, không vẽ
lại): đọc bản chép hai file bằng accoreconsole — MB có 9 trục tool đã vẽ nhưng TPA_PROJECT lưới = mặc định 1–4 × A–C (chép một chiều từ file tổng chưa dựng lưới khi mở tab
chuẩn hóa); file tổng trên ổ đĩa chưa có TPA_PROJECT / TPA_SHARE. Gốc thứ hai: giờ sửa của file đang xem = "bây giờ" khi bản vẽ có sửa → luôn thắng. Sửa: xem spec mục "Người
dùng chốt lại … lượt 3" + "Ghi chú khi sửa". Test Core 1822, build 2021 + 2025. Không chạy AutoCAD — F 1330–1338 viết lại.