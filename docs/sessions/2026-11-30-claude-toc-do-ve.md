# 2026-11-30 — Claude Code: tốc độ vẽ + 4 ảnh thử (nhánh `claude/ve-net-tran`)

## Người dùng yêu cầu

4 ảnh: khe LED thành dạng như ảnh (máng hắt có gờ); layer trần cùng màu giật cấp; "lỗi nét" trong mặt cắt; cửa chưa gán model chỉ để biên dạng + chọn block cửa trên bản vẽ
để gán, lưu thư viện cửa JSON; dim chuẩn theo trần. Và: "lưu vào quy chuẩn" tối ưu tốc độ, chỉ vẽ lại chỗ đổi, không giật lag.

## Đã làm

- AGENTS.md mục 33 (tốc độ). `Services/RedrawTimer` ghi thời gian từng bước vào log.
- Gốc lag: `RoomDeployWatcher.OnLayer` đọc thiết lập trong sự kiện nét → nay chỉ ghi `LayerId`, `ClassifyCurveLayers` sau lệnh; `CeilingDrawSession.LayerId`.
- Chỉ vẽ lại chỗ đổi: Core `DeployItemSignature`, `DeployTag.Sig`, `Services/DeployReuse` (thay `DeployDimReuse`).
- Mép sau mặt trần không vẽ; dim trên theo trần; cửa mặt đứng chỉ biên dạng, `doorCodes` mặc định tắt; layer khe rèm / LED màu 150.

## Kiểm tra

- 1626 test; build Release 2021 / 2025 / 2026.
- AI thử AutoCAD 2021 (bản chép file đối tác): ✓ 14,5 s → 0,75 s; vẽ lại giữ ~310 / 327; MOVE một nét thấy rồi cập nhật → giữ chỗ mới; nút ✓ sáng / mờ / sáng khi vẽ, cập
  nhật, ERASE; tạo 2000 nét 0,06 s, MOVE 4273 nét 0,1 s; in mặt cắt B kiểm cửa, nét trần, dim.
- CHƯA thử: bản vẽ lớn thật của người dùng, AutoCAD 2025 / 2026, U sau ✓, mini panel ghi chú / cos sau khi giữ đối tượng cũ.
- Trong phiên người dùng chạy THU-NHANH lúc đang sửa dở → bản sửa vào stash, đã lấy lại đủ (`git stash apply`).
- Script thử `c2a.scr` gõ từ khóa B làm ĐẢO thiết lập `deploy.quick.dialog` của máy — đã trả về "1"; lần sau trả lại ngay sau khi thử.

## Còn dở / việc tiếp theo

- Hỏi hình mặt cắt Khe LED; grill-me gán block cửa + thư viện cửa JSON.
- Còn tối ưu được: `RoomDeployRules.Build` ~95 ms / bộ (phần tính hình), đọc nguồn lặp 3 lần trong ✓.
