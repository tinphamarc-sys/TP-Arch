# Mô hình 3D (R5c)

Code: Core `TPArch.Core.Project/Model3D.cs` (Prism, Model3dView `tpa.model3d` v1, Model3dRules, Model3dStorage) — test `Model3DTests`;
module `TPArch.Module.Project` `Services/Model3dRenderer.cs` (partial ViewRenderer: CreateModel3d, UpdateModel3d, Extrude, LocalSolids dùng
chung với mặt cắt), `Commands/ProjectCommands.Model3d.cs` (`TPA_3D_BUILD`, `TPA_3D_VIEW`). Dùng lại khối đứng của R5b (`SectionSolids`).

## Ý tưởng

Một mô hình 3D cho cả công trình, dựng từ dữ liệu cấu kiện (không vẽ tay, không lưu hình): tường, cột, dầm, sàn của MỌI tầng ghép
theo toạ độ lưới (mỗi tầng vẽ trên một mặt bằng riêng) + cos thật. Sửa mô hình trên mặt bằng → ⟳ → 3D dựng lại.

## Dựng khối (`Model3dRules.Prisms`) — không Boolean

- Mỗi khối đứng (R5b) → khối lăng trụ: đường bao mặt bằng × [đáy, đỉnh], kéo bằng `Solid3d.Extrude` từ Region của polyline kín đặt ở
  cos đáy.
- Tường có lỗ mở: cắt đường bao đoạn tường thành các khúc dọc tim tại mép lỗ mở (Sutherland–Hodgman với hai nửa mặt phẳng ⊥ tim);
  khúc chứa lỗ mở chỉ giữ phần dưới bậu + phần trên đầu cửa ([đáy, đỉnh] trừ khoảng lỗ mở). Không dùng trừ khối → không lỗi Boolean,
  thể tích đúng bằng tường trừ lỗ.
- Cột tròn = 24 cạnh; dầm = thân có lệch; sàn = biên sàn (tự cắt → bỏ + cảnh báo).
- Layer: tường → mép tường, cột → cột, dầm → dầm, sàn → sàn (TPA_SAN dự phòng). Màu theo layer.

## Đối tượng trên Model

- BlockReference trên layer 0, gốc = giao trục đầu của các mặt bằng (toạ độ lưới), góc 0, dữ liệu `tpa.model3d` { id, kinds (rỗng = tất
  cả) }. Không bao giờ được chép vào trích đoạn / bản vẽ kịch bản (`ViewCategories.ForDataType` = ""). Mặt cắt không đọc khối 3D.
- Người dùng MOVE / ROTATE block → ⟳ giữ chỗ. COPY → bản chép tách block riêng khi ⟳.

## Lệnh

- `TPA_3D_BUILD` (nút ◈ Dựng 3D, ribbon "Dựng 3D"): chưa có mô hình → bấm điểm đặt; đã có → dựng lại mọi mô hình tại chỗ. Dòng lệnh:
  "tường n khối, cột n, dầm n, sàn n". Cảnh báo: cấu kiện ngoài mọi lưới, khối không dựng được. Hỏi "Xem 3D ngay? [Có / Không]".
- `TPA_3D_VIEW` (nút ⟲ Xem 3D / mặt bằng, ribbon "Xem 3D"): đang nhìn mặt bằng (hướng nhìn = Z) → lưu góc nhìn 2D, nhìn ISO Tây Nam
  (−1, −1, 1) vào giữa khung bao mô hình, cao khung nhìn = 0,75 × đường chéo, `VSCURRENT Conceptual`; đang nhìn 3D → trả góc nhìn 2D
  đã lưu (hoặc nhìn từ trên) + `VSCURRENT 2dwireframe`.
- ⟳ (`TPA_VIEW_UPDATE`, sau WallRegen / ComponentRegen): dựng lại mọi mô hình 3D (sau mặt cắt, bản vẽ kịch bản).

## Ca kiểm thử (Core, `Model3DTests`)

| Ca | Đầu vào | Kết quả |
| --- | --- | --- |
| Tường trơn | (0,0) → (6000,0), dày 200, chân 3600, cao 3000 | 1 khối 3600 → 6600, 3,6 m³ |
| Cửa sổ | station 3000, rộng 1200, bậu 900, cao 1500 | 4 khối; khúc dưới bậu 2400–3600 × 3600–4500; khúc trên 6000–6600; 3,24 m³ |
| Cửa đi | station 1000, rộng 900, bậu 0, cao 2100 | 3 khối; khúc trên đầu cửa 5700–6600; 3,6 − 0,378 m³ |
| Cắt dải | tứ giác vát (0,0)(4000,0)(4200,200)(−200,200), dải x 1000–2000 | 4 đỉnh, diện tích 200000 |
| Dầm | dài 5000, 220 × 400, đỉnh 3600 | 1 khối đáy 3200, 0,44 m³; `tpa.model3d` không được chép |

## Chưa làm

- Cửa / cửa sổ dạng khối (khung, kính), lớp trát, mái, cầu thang, lan can, đồ nội thất 3D, móng.
- Chọn loại cấu kiện / tầng cần dựng (dữ liệu `kinds` đã có, chưa có ô chọn).
- Xuất IFC / chia khối theo tầng.
