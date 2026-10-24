# Dim tạm + bước nhảy kiểu Revit (R2f)

Trạng thái: **đã viết code, chờ build**. Yêu cầu người dùng 20/10: chọn tường / cửa hiện dim ảo tới tường lân cận; Tab / bấm vào dim để gõ
số xác định vị trí; ô bước nhảy (5 / 10 / 15…) để kéo chuột thì tường / cửa dời theo bước.

## Hiển thị

- Chọn MỘT tường thẳng (một đoạn) → dim tạm mỗi phía: khoảng THÔNG THỦY giữa mặt lõi tường chọn và mặt lõi đối diện của tường SONG SONG
  gần nhất (có phần chồng theo chiều dài; không tính lớp trát) — góp ý 20/10 (trước đó đo tim – tim).
  Tường gấp khúc: không có dim (dùng grip đỉnh).
- Chọn MỘT cửa (bấm lên ô / cánh cửa) → 2 dim dọc tường: nách / cửa khác / tường cắt qua gần nhất phía đầu → mép cửa, mép cửa → phía cuối.
- Dim là hình tạm (TransientPreview, không vào bản vẽ / UNDO): **nét đứt màu cam** (ACI 30), số cam sáng (ACI 31), số luôn ở cùng một phía
  của nét (trên; dim đứng: bên trái); xóa khi bỏ chọn hoặc bắt đầu lệnh, vẽ lại khi lệnh xong. Dim đang gõ số: nét liền vàng (góp ý 20/10).
- Ô gõ số đặt đúng chỗ số: Editor.PointToScreen (toạ độ trong khung nhìn) → ClientToScreen theo cửa sổ khung nhìn chuột vừa rê.
- Mini panel chỉ có thêm ô **Bước nhảy khi kéo** (tắt / 1 / 5 / 10 / 15 / 20 / 25 / 50 / 100 mm, mặc định 10, dùng chung tường + cửa, nhớ
  trong phiên). KHÔNG đặt ô khoảng cách trên mini panel (góp ý 20/10: gây rối) — số gõ thẳng trên dim.

## Nhập số

- **Bấm trúng số dim trên bản vẽ** (không có lệnh) → không chọn lại đối tượng; dim tô cam + **ô gõ số hiện đè lên chỗ số**
  (`Services/DimInputBox`, vị trí = Editor.PointToScreen) (`Services/TempDimInput`, PreTranslateMessage WM_LBUTTONDOWN trong cửa sổ bản vẽ
  + vị trí con trỏ từ PointMonitor).
- **Tab** khi phím đang ở vùng vẽ → mở ô số của dim kế tiếp; trong ô số: Tab = sang dim kế, Esc / bấm ra ngoài = thôi.
- Gõ số + Enter → tường dời song song (`TempDimRules.WallMoveFor`) + đầu các tường nối vào (góc L, chữ T) kéo theo
  (`TempDimRules.MoveWall` / `AttachedEnds`); cửa → station theo `DoorStationFor`. Lệnh `TPA_WALL_QUICKEDIT` / `TPA_OPENING_QUICKEDIT`
  (một bước UNDO, giữ lựa chọn, tự trim + cập nhật bảng thống kê).

## Kéo chuột theo bước

- Tường thẳng có thêm **grip dời** (gần giữa tim): kéo → tường dời VUÔNG GÓC từng bước nhảy, dim tạm vẽ theo ngay trong lúc kéo; thả → như
  gõ số (kéo theo tường nối vào).
- Grip cửa: trượt dọc tường từng bước nhảy (tính từ vị trí cũ → khoảng cách tới nách giữ số tròn nếu trước đó tròn).
- Đặt cửa mới (jig): khoảng cách tới nách làm tròn theo cùng ô Bước.
- Grip đầu / góc tường: theo con trỏ (bắt điểm / gõ khoảng cách của AutoCAD).
