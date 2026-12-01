# 01/12 — Claude — sửa chuẩn hóa xref theo ảnh thử + nét tim ẩn

Người dùng gửi 5 ảnh thử (file ABC_MB_T1_XREF): tường biên dạng lạ chưa chuẩn hóa, cửa sót, hatch cũ còn, tường lệch chồng nét; + yêu cầu "xóa nét tim tường ra khỏi tool, tim
chỉ hiện nét mảnh cam đứt khi chọn tường". Hỏi 1 câu (nét tim là vật mang dữ liệu) → người dùng chọn **ẩn + bấm vùng**.

Tìm gốc: dựng lại trên bản chép (AutoCAD thử riêng) + viết test mô phỏng cả đường Core trên dữ liệu thật (dò → tường + vùng tự do → nối góc → vùng gộp) và vẽ PNG so hatch
đối tác (PowerShell System.Drawing). Gốc: (1) hatch tường bị GIỮ vì sinh vùng tự do (mặt tiền vát) mà hatch đó bao cả nhiều tường → hatch đôi; (2) nét gốc chỉ xóa khi nằm trọn
trong MỘT tường → nét mặt ngoài liền cả dãy còn lại; (3) hai nét hơi xiên → hai tường chồng; (4) bộ nối góc: tường ngắn nối đầu xa, chữ T sát đầu tường thành góc L, đầu tường
đã qua tim bị coi là chân T; (5) dải nửa ngoài hatch; (6) cửa sổ giữa tường 200 và vách 100 không nối được.

Làm: tường vùng tự do (Core `WallFree` + `Wall.Outline`, mặt cắt / khối lượng / dời / chép, chặn lệnh theo đường vẽ), `WallTrace` (Covered theo hợp, gộp dải trùng ±2,5 %,
InAreas 4/6 điểm, SnapToStrips, vùng ≥ 0,01 m²), `WallJoiner` (FartherEnd, MeetAtCorner, chân T không vượt tim), `XrefDoors` (BridgeGap kéo tường khác dày, InsideOpening),
nét tim layer `A_Wall_Center` tắt + `WallAxisGlow` + Delete xóa đúng tường. Test: 1709 Core (thêm WallFreeTests, trace / join / doors); Release 2021 / 2025 / 2026 build.

AI thử AutoCAD 2021: 29 tường + 3 tường vùng tự do, xóa 74 nét / hatch gốc; 9 cửa (gồm cửa sổ góc trên phải + 2 D2b_acd), xóa 3 nét khung rời; layer tim tắt; bấm vùng + ERASE
→ xóa đúng 1 tường. Lỗi khi thử: so `ReferenceEquals` trên Database / Document của AutoCAD (wrapper mới mỗi lần gọi) → so `UnmanagedObject`.

Còn: 2 mẩu hở 50 × 100 chỗ tường đối tác gãy khúc (tường 200 lệch tâm 100 ngay chỗ vách chạm vào — bộ nối coi là nối thẳng), cửa trên tường vùng tự do, sửa hình tường vùng tự
do (kéo cạnh vùng → báo, giữ hình), cửa sổ vẽ bằng nét rời không block, X4 cột + trục. Chờ người dùng thử F 1237–1244.
