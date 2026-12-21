# 21/12 — Claude — Chỉ trần lượt 4 (đủ nét, nhớ cách vẽ)

**Yêu cầu** (ảnh thử sau PR #149): "fix thiếu nét" — chỉ chữ Z trên mặt bằng có nét vát thò ra ngoài nét trên cùng; chỉ nhiều điểm trên mặt cắt hở phía trên. Và: "các thao tác
vẽ phải ghi nhớ các thiết lập trước đó, ví dụ đang vẽ chọn vẽ chỉ mặt cắt thì khi bấm lệnh vẽ chỉ trần lại thì vẫn nhớ là đang vẽ ở chế độ mặt cắt, lưu quy luật này vào quy chuẩn code
luôn".

**Tìm gốc** (phóng to ảnh, đo điểm ảnh): nét vát góc / đầu chỉ dừng ở mặt tường (x = 0) nhưng tool không vẽ nét ở đó (spec lượt 1: "đã có nét tường — không nét trùng"); mặt cắt
nhiều điểm: `Drops` = các bậc ngang của biên dạng, bỏ độ hạ 0 (nét trần) → vẽ ở chỗ trống thì hở cả hai.

**Đã làm**:
- Core `MoldingRules.PlanLines(…, back)` — nét lưng ở mặt tường cho chỉ tự do (bộ ghi + hình tạm); triển khai phòng vẫn không vẽ (đã có nét tường). `MoldingRunRules.Build` thêm nét đỉnh
  dán trần giữa hai đầu (dừng ở biên dạng đầu cắt / thấy, tới nét đứng ở đầu cụt). Test mới / sửa: `Plan_Lines_Back_Line_Closes_Free_Molding_To_Cap_And_Miter_Ends`, hai test Build.
- Lệnh `TPA_CEILING_MOLDING`: vòng cách vẽ (mặt bằng / N / P / C) nhớ ở `interior.molding.mode`; lời nhắc đầu mỗi cách có từ khóa đổi cách (`MoldingModeKeys`, trừ cách đang dùng),
  Enter / Esc = xong lệnh; N Từ nét / P Phòng lặp (`FromLine`, `AroundRoom` một lần bấm). Đầu chỉ phím C nhớ ở `interior.molding.runEnd`. Dòng phím trên panel theo cách vẽ.
- AGENTS mục 22: thêm "cách vẽ / nhánh lệnh đang dùng cũng nhớ" (mẫu Chỉ trần).

**Kiểm**: Core test 2764 xanh; build 2021 + 2025 xanh. CHƯA thử trong AutoCAD: F 2016–2019.

**Để sau**: soát các lệnh vẽ khác có nhiều cách ở lời nhắc đầu (theo AGENTS mục 22 mới).
