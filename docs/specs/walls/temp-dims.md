# Dim tạm + bước nhảy kiểu Revit (R2f)

Trạng thái: **đã viết code, chờ build**. Yêu cầu người dùng 20/10: chọn tường / cửa hiện dim ảo tới tường lân cận; Tab / bấm vào dim để gõ
số xác định vị trí; ô bước nhảy (5 / 10 / 15…) để kéo chuột thì tường / cửa dời theo bước.

## Hiển thị

- Chọn MỘT tường thẳng (một đoạn) → dim tạm mỗi phía: khoảng THÔNG THỦY giữa mặt tường chọn và mặt đối diện của tường SONG SONG gần nhất (có phần chồng theo chiều
  dài) — góp ý 20/10 (trước đó đo tim – tim). **Mặt = mặt LỚP VỮA khi phía đó có trát** (người dùng chốt 01/12: "dim ảo giữa các tường sẽ chỉnh thành khoảng cách giữa các
  lớp vữa nếu là tường có lớp vữa"), không trát = mặt lõi; cả lúc vẽ (dim tạm đoạn đang vẽ). Gõ số = thông thủy giữa hai mặt vữa.
  Tường gấp khúc / kín (29/10, ảnh "chọn vào tường không hiện dim ảo"): mỗi ĐOẠN thẳng có dim riêng hai phía (kể cả tới đoạn khác của chính tường — phòng kín,
  chữ U); gõ số → chỉ đoạn đó dời song song, hai đỉnh của nó trượt dọc đoạn kề (giữ hướng đoạn kề), đầu tường hở dời thẳng; đầu tường khác nối vào đoạn đó kéo
  theo (`TempDim.Segment`, `TempDimRules.MoveWall(…, segment)`). Tường có cung: chưa có dim.
- Hai dim của một đoạn nằm trên CÙNG một đường (29/10, ảnh "các dim ảo không thẳng hàng"): ở giữa đoạn, dời vào phần chồng chung của hai phía nếu giữa đoạn
  nằm ngoài; không có phần chung → mỗi phía ở chỗ gần giữa đoạn nhất trong phần chồng của nó.
- **Tự xếp chỗ** (07/11, ảnh "dim đè tường" + "dính chữ", người dùng thêm "ưu tiên thẳng hàng") — Core `TempDimLayout`:
  - dim KHÔNG đặt chỗ thân tường khác (mọi phương, kể cả đoạn kề của chính tường) cắt ngang khoảng đo; chừa 1,5 × cao chữ hai bên cho số;
  - thứ tự thử: thẳng hàng với dim cùng phương đã đặt → giữa đoạn → lan ra hai bên; số thử giữa nét rồi trượt dọc nét; nhận chỗ đầu tiên số không chạm số / nét
    dim khác (nét cắt nhau được, như CAD);
  - tường kín / chữ U: dim đoạn A → B và B → A cùng khoảng chỉ hiện một;
  - không chỗ sạch → vẫn hiện (giữa phần chồng) để Tab / gõ số vẫn dùng được. Áp cho chọn tường, kéo grip và đang vẽ (cùng hàm).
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

## Khi vẽ tường (29/10, góp ý ảnh: "khi nét ảo tường hiện lên thì Tab giúp nhập số dim ảo cho nét tường ảo so với các tường bên cạnh")

- Từ điểm thứ hai, đoạn tường tạm theo con trỏ có dim tạm (cùng kiểu nét đứt cam như khi chọn tường, vẽ trong PointMonitor — tự xóa ở lần rê sau):
  - thông thủy tới tường SONG SONG gần nhất mỗi bên (kể cả các đoạn đã bấm của chính tường đang vẽ, trừ đoạn liền trước) — `TempDimRules.WallDims`;
  - KHÔNG có dim dài (lần 2, ảnh 29/10: dim dài chồng lên số dim bên cạnh, khó nhìn) — ô Dynamic Input của AutoCAD đã hiện + gõ chiều dài.
  - Core `WallDrawDims.Compute` (gần nhất trước), test `WallDrawDimsTests`. Chế độ cung: không có dim.
  - Số dim là MText căn giữa (DBText ngoài bản vẽ có lúc không căn → số lệch sang phải); màu đặt trên chính entity (Geometry.Draw không theo SubEntityTraits →
    dim từng hiện xanh lơ theo layer).
- **Tab** (phím Gõ số trên dim tạm, bảng Phím tắt) → hình tạm + dim đứng yên, ô gõ số đè lên dim gần nhất (dim đang gõ vàng); trong ô Tab = sang dim kế,
  Enter = áp, Esc = thôi. Không lấy được vị trí màn hình → hỏi ở dòng lệnh.
  - Dim tới tường bên cạnh: dời đoạn đang vẽ song song cho đúng số — điểm đầu đoạn trượt dọc đoạn trước (giữ hướng đoạn trước); đoạn đầu → dời thẳng điểm
    đầu (`WallDrawDims.ShiftStart`). Vẽ tiếp từ điểm đầu mới (bật Ortho để đoạn giữ song song).
- Gợi ý phím (mini panel, tab, dòng lệnh) theo thứ tự **Tab Khoảng cách → F Đường vẽ** (góp ý 29/10); ô phím cạnh nhãn "Đường vẽ" theo bảng Phím tắt (trước viết
  cứng "Tab").
- Phím Tab chỉ bị chặn khi chưa gõ dở gì ở dòng lệnh (gõ dở → Tab về AutoCAD như cũ). Lệnh `TPA_WALL_DRAW`, từ khóa ẩn `TempDim` (KeyHook gửi).

## Kéo chuột theo bước

- Tường thẳng có thêm **grip dời** (gần giữa tim): kéo → tường dời VUÔNG GÓC từng bước nhảy, dim tạm vẽ theo ngay trong lúc kéo; thả → như
  gõ số (kéo theo tường nối vào).
- Grip cửa: trượt dọc tường từng bước nhảy (tính từ vị trí cũ → khoảng cách tới nách giữ số tròn nếu trước đó tròn).
- Đặt cửa mới (jig): khoảng cách tới nách làm tròn theo cùng ô Bước.
- Grip đầu / góc tường: theo con trỏ (bắt điểm / gõ khoảng cách của AutoCAD).
