# 02/12 — Claude — chuẩn hóa xref lượt 4: phạm vi + 5 ảnh thử X4

Người dùng gửi 8 ảnh thử nhánh X4 + yêu cầu: chỉ chuẩn hóa trong phạm vi quét qua, ngoài phạm vi xóa (layer rác). Hỏi 1 câu (khi nào quét) → "Nút riêng Phạm vi".

Tìm gốc (dump đường X2 bằng test `Real_Partner_Plan_Becomes…` + `TPA_TRACE_PIPE`, vẽ PNG từng chỗ):
- hộp lồi dưới tường sau = hatch đặc đen che nét chồng ra ngoài tường, không nét bao (test cũ còn đếm nó là "hộp trong tường sau" — sai);
- hốc cạnh cột bị lấp = ô nét khép nhờ nét cột trong block, 63 % hatch vẫn nhận (ngưỡng 60 %);
- vách không hợp khối + dời cửa còn hatch = vùng tự do theo nét ôm đoạn dưới vách (ô vách hở đáy thông ô mặt tiền), chồng tường thường;
- cửa sổ không dời được = mẫu tính cả khoảng trống mặt tường vào bề sâu.

Làm: `WallTrace` (LinedBoundary, ngưỡng 90 %, trừ dải khỏi vùng theo nét, SplitHoles, OnGrid), `DoorSamples.FromPlanFrame(…, out placement)` + `XrefDoors.TypeFor(…, placement)`,
Core `Project/XrefScope` + lệnh `TPA_XREF_SCOPE` + nút Phạm vi. Test 1744 (+6: XrefScopeTests 3, hatch không nét bao, SplitHoles, cửa sổ giữa tường; Real_Partner thêm 3 khẳng định
theo ảnh).

AI thử AutoCAD 2021 (bản chép xref gốc, 2 nét rác ở 200000,200000): Phạm vi xóa đúng 2 nét; Tường 28 + 2 vùng tự do; ảnh in: hết hộp lồi, hốc trống, vách liền gờ + mặt tiền;
Cửa → MOVE D4 −250 → TPA_OPENING_SYNC → ô cửa đi theo; Cột 10. Chưa kiểm: nút Trong tường trên mini panel (đọc kiểu cửa qua accoreconsole không ra) — F 1276; đồng bộ tự động
sau MOVE (script không chạy lúc rảnh) — F 1275.
