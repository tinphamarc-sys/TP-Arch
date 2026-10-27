# Lưới trục v2 + cấu kiện cong — hướng dẫn dùng

Lưới trục là của CÔNG TRÌNH: mọi tầng dùng chung một lưới, mỗi mặt bằng có một block lưới riêng (gốc + góc riêng). Cột / dầm / tường đặt bằng cách hút
nút / nhịp trục sẽ **gắn vào lưới** — sửa lưới thì chúng đi theo.

## 1. Tạo lưới

**Cách 1 — bảng lưới** (tab Trục & Cos › ⚙ Thiết lập lưới trục…, lệnh `TPA_GRID_FORM`)

1. Chọn một **mẫu nhanh** (Chữ nhật, Bình hành, Chữ L, Chữ V, Quạt 90°, Tròn, Góc bo cung) → **Dùng mẫu**.
   Mẫu cá nhân có dấu ★ (mục 6).
2. Sửa từng dòng ở giữa bảng. Mỗi dòng là một nhóm trục hoặc một trục lẻ. Gõ nhanh:
   - khoảng cách: `3x3600 4200`;
   - bước góc quạt: `6x15`;
   - bán kính cung: `R6000 R8000`;
   - tên: `1..` hoặc `A..`;
   - điểm gắn: `D-5` (nút), `2 + 1200` (cách trục 2 một đoạn 1200).
3. **+ Song song / + Quạt / + Cung / + Trục phụ / + Trục lẻ** để thêm. Bấm vào một trục trên ảnh xem trước để chọn dòng đó.
4. **OK**:
   - bảng tự **Kiểm tra lưới** (trùng tên, trục gần trùng, nút sát nhau…);
   - lần đầu: bấm điểm gốc trên bản vẽ;
   - các lần sau: mọi block lưới tự cập nhật.

**Cách 2 — Nét CAD → trục** (`TPA_GRID_FROM_CURVES`): chọn line / arc / polyline đã vẽ sẵn → bảng lưới mở với các nhóm gợi ý → OK.

**Thêm một hệ trục khác vào lưới đã có** (ví dụ khối xiên 45° vẽ bằng nét CAD cạnh lưới chính):

- Trong bảng lưới bấm **＋ Thêm từ nét CAD…** → bảng tạm đóng → quét chọn các nét → Enter. Bảng mở lại, hệ trục mới nằm ở cuối danh sách, đúng chỗ
  nét, tên đánh tiếp (5, 6… / E, F…). Sửa tên nếu cần rồi bấm **Cập nhật lưới**.
- Hoặc bấm **Nét CAD → trục…** trên tab → chọn nét → Enter (= **Thêm vào lưới**; gõ T = Thay lưới).
- Nét nằm đè lên trục đã có thì tự bỏ qua. Lưu xong tool hỏi có xóa nét CAD gốc không (mặc định Không).

## 2. Sửa lưới ngay trên bản vẽ

- **Bấm chọn một trục**: mini panel của trục đó hiện ra. Trên đó sửa được:
  - tên (tick "đánh lại sau" để đánh lại tên các trục sau);
  - khoảng tới trục trước;
  - bóng tên;
  - thêm trục phụ;
  - xóa trục.
- **Kéo grip**: grip giữa trục để dời trục (làm tròn 10 mm); grip đầu trục để kéo dài.
- **Vẽ trục** (`TPA_GRID_AXIS`, nút Công trình › Vẽ trục), theo các kiểu:
  - song song cách một trục (tên tự gợi ý "2a");
  - vuông góc;
  - xoay quanh một nút;
  - đường thẳng;
  - cung 3 điểm.

  Điểm hút vào nút thì trục mới đi theo lưới.

## 3. Lưới quạt / cung

- Trục quạt chỉ có bóng tên ở đầu ngoài. Bóng tên chồng nhau thì tự đẩy ra, có đường gãy ngắn nối về đầu trục.
- **Dim tự động** (tab Chú thích › ⊢):
  - quạt có dim góc từng bước và dim tổng góc;
  - cung có dim bán kính;
  - đoạn thò trục tự chỉnh để bóng tên nằm ngoài dim.
- Mặt cắt, mặt đứng và trích đoạn đều cắt đúng qua cung.

## 4. Cấu kiện gắn lưới và đi theo lưới

- **Gắn lưới** khi đặt theo các cách sau:
  - Cột › hút giao trục, hoặc T (mọi giao trục);
  - Dầm › Trục (mọi nhịp), hoặc vẽ dầm từ nút tới nút;
  - Tường › Áp tường lên lưới.

  Vẽ tự do (không hút nút) thì **không gắn** và không bao giờ bị dời.
- **Sửa lưới** (bảng, mini panel, grip, vẽ trục): dòng lệnh hỏi "Cấu kiện gắn lưới sẽ đi theo: 12 cột, 8 dầm, 6 tường [Dời theo/Bỏ qua lần này]".
  - **Enter**: dời theo. Cột giữ độ lệch tâm (cột biên vẫn sát mép) và xoay theo trục; tường tự nối lại; dầm tự trim.
  - **B**: lưới đổi, cấu kiện đứng yên lần này.
  - **U một lần** trả lại cả lưới lẫn cấu kiện.
- **Xóa trục**: cấu kiện trên trục đó đứng yên, được bỏ gắn, dòng lệnh liệt kê.
- **Cột đã dời tay bằng MOVE**:
  - còn sát nút (dưới 600 mm): vẫn đi theo;
  - xa hơn: bỏ gắn.
- **Tắt hẳn**: bỏ tick ô "Cột / dầm / tường gắn lưới đi theo khi sửa lưới" trong bảng lưới.
- **Sàn / phòng chưa đi theo lưới**: sửa lưới xong, chọn lại vùng sàn / phòng.

## 5. Tường cong, dầm cong

- **Tường cong**, tạo bằng một trong các cách:
  - Line → Tường với polyline có cung, ARC hoặc CIRCLE;
  - Áp tường lên lưới (trục cung thành tường cong);
  - Vẽ tường, gõ **C** (cung tiếp tuyến), **Q** (cung qua 3 điểm), **T** (về đoạn thẳng).

  Grip giữa cung để đổi độ cong. Cửa đặt được trên cung.
- **Dầm cong**, tạo bằng một trong các cách:
  - Dầm › Trục trên lưới quạt / tròn;
  - Vẽ dầm, gõ **Cung**, bấm điểm cuối rồi bấm một điểm trên cung.

  Ô Dài trên bảng nhỏ dầm là **dài cung**.
- **Khối lượng theo cung thật**, khớp tính tay:
  - tường: dài cung tại tim, trát mặt trong / mặt ngoài tính riêng;
  - dầm: dài cung;
  - sàn / phòng: diện tích hình quạt.

## 6. Mẫu lưới cá nhân

Trong bảng lưới, gõ tên vào ô dưới "Mẫu nhanh" → **Lưu mẫu**. Mẫu được lưu ở `%AppData%\TPArch\Grids\grid-templates.json`, dùng lại được ở mọi bản vẽ trên
máy này (cùng tài khoản Windows). Mẫu hiện trong danh sách với dấu ★; chọn rồi **Xóa mẫu** để xóa. Lưu lại cùng tên thì mẫu cũ bị thay.

## 7. Mặt cắt dọc một trục

Khung nhìn › ⊟ Mặt cắt → gõ **T** (Trục) → bấm sát trục, ví dụ trục B → bấm về phía nhìn → Enter (ký hiệu mặc định "B") → bấm điểm đặt.
Đường cắt chạy hết trục B, và khung có tên "MẶT CẮT DỌC TRỤC B". Dùng cho mặt cắt khung theo trục; chỉ cắt dọc được trục thẳng.

## 8. Mỗi trục là một block riêng (sửa được bằng AutoCAD thường)

Mỗi trục trên bản vẽ là một block `TPA_TRUC_…` riêng. Bạn hoặc đối tác (không cần TP-Arch) sửa bằng lệnh AutoCAD quen thuộc, tool tự đọc lại vào lưới chung:

| Làm gì trên bản vẽ | Tool hiểu là |
| --- | --- |
| Bấm đúp bóng trục, sửa chữ | Đổi tên trục (mọi tầng, mọi khung nhìn) |
| MOVE một trục | Đổi khoảng tới trục trước — các trục sau dịch theo, cột / dầm / tường đi theo |
| Chọn cửa sổ cả lưới → MOVE / ROTATE | Dời / xoay cả lưới |
| ERASE một trục | Xóa trục khỏi lưới chung |
| COPY một trục | Thêm trục song song (tên tự đặt "2a", sửa được ở bóng) |
| Chọn cửa sổ cả lưới → COPY | Thêm một chỗ đặt lưới (dùng chung tên + khoảng) |
| ROTATE riêng một trục, MIRROR, SCALE, MOVE trục cung | Không nhận — trục về như cũ, dòng lệnh báo |

Gõ U là lùi được cả lưới lẫn cấu kiện. File đối tác gửi lại: tab Đối tác › Quét → **Áp hết** (áp từng dòng thì không nhận ra "dời cả lưới").
Bản vẽ cũ: bấm OK bảng lưới một lần là lưới tách thành từng trục.

## Thử trong AutoCAD

Mục F 398–475 của `test-autocad-2021.md` (lưới v2 từ G1b tới G6), F 476–481 (G7) và F 482–494 (mỗi trục một block), F 495–500 (thêm hệ trục từ nét CAD).
