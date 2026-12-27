# Bảng nhỏ "Khung nhìn" (27/12 — AGENTS mục 11, 19, 31, 32)

Bấm **đường cắt**, **mặt cắt**, **mặt đứng**, **vùng trích** hay **trích đoạn** đều ra một bảng nhỏ. Ký hiệu trên mặt bằng và hình của nó là **một cặp**: bấm nửa nào cũng
sửa được cả hai. Ký hiệu, hình tự theo nhau thế nào: `sections.md` mục "Ký hiệu là tay cầm của hình".

## Người dùng thấy

| Chỗ trên bảng | Làm gì |
| --- | --- |
| Đầu bảng | Tên ("Mặt cắt A-A", "Mặt đứng MĐ1", "Trích đoạn TĐ1", "3 mặt cắt") và tỷ lệ. Ba nút: **đến hình / đến đường cắt**, **lật hướng nhìn**, **xóa cả cặp** |
| **Hình** | Đường cắt đang nằm hướng nào, gãy ở đâu, nhìn về đâu thì trong hình y vậy. **Gõ thẳng vào chữ hai đầu, vào số trên dim**. Đường gãy: chiều dài chỉ để đọc. Vùng trích: rộng, cao, tên |
| Tỷ lệ | Năm ô bấm sẵn (mặt cắt 20 · 25 · 50 · 100 · 200, trích đoạn 5 · 10 · 20 · 25 · 50), hoặc gõ `1/75` |
| Hiện | Bốn hình bật tắt: cấu kiện, trục, vạch cos, dim (trích đoạn: trục, dim) |
| Áp cho N … khác | Hiện sau khi đổi tỷ lệ hay bật tắt lớp, khi còn hình khác khác thông số đó. Rê lên thì các hình sắp đổi viền vàng |
| Vẽ mặt cắt / Vẽ lại đường cắt | Chỉ hiện khi cặp đang thiếu một nửa. Thiếu hình: bấm chỗ đặt. Thiếu ký hiệu: vẽ lại đúng chỗ hình đang cắt, không hỏi |
| ▸ Nâng cao | **Tên** riêng dưới hình (trống = tên tự đặt, hiện mờ). **Tầng**: mặt bằng đã quét nào có trong hình (tắt hết = mọi tầng). **Vẽ lại từ đầu**: bỏ nét sửa tay trong khối. **Chữ của tool**: bỏ chữ gõ tay, chỉ hiện khi có |

- Vẽ xong mặt cắt, mặt đứng, trích đoạn thì hình vừa vẽ được chọn sẵn và bảng mở luôn. Vì vậy lệnh **không hỏi tên**: tên tự ra (A, B… · MĐ1, MĐ2… · TĐ1, TĐ2…), muốn khác thì gõ ngay trên hình.
- Hình mới lấy tỷ lệ của hình cùng loại vẽ gần nhất.
- Chọn nhiều hình cùng họ (mặt cắt với mặt đứng là một họ, trích đoạn là một họ): bảng còn tỷ lệ và bốn nút bật tắt, đổi là đổi hết các hình đang chọn. Lẫn hai họ, lẫn thứ khác: không
  mở bảng.
- Bảng không chiếm bàn phím, đứng yên chỗ người dùng kéo tới, Esc hay bấm ra ngoài thì đóng. Đang gõ dở trong ô mà bấm Esc thì ô về chữ cũ, bảng ở lại.

## Quy tắc

- Mỗi lần đổi = một lệnh `TPA_VIEW_EDIT` = một Ctrl+Z, chỉ vẽ lại đúng những hình đang chọn. Trước khi áp, tool nhận mọi thứ người dùng vừa sửa tay ở cặp đó (chữ, chỗ, hình trong khối).
- **Chữ**: gõ trên hình như gõ trên bản vẽ (`SymbolObjects.ApplyCutName`): một đầu đổi thì cả hai đầu đổi; `A` với `A'` giữ dấu.
- **Số trên hình là mm trên bản vẽ**, kể cả khi ký hiệu đang phóng. Dài đường cắt: đầu đứng yên, cuối đi. Rộng, cao vùng trích: tâm đứng yên.
- **Lật**: đổi phía mũi tên tại chỗ. Khối của công ty không có tham số lật thì lật cả bản chèn như MIRROR.
- **Xóa**: xóa ký hiệu thì mọi hình của nó đi theo. Chọn một hình mà ký hiệu còn hình khác đang dùng (hình chép thêm) thì chỉ hình đó đi.
- **Vẽ lại từ đầu**: hình đang đứng ở chỗ không có gì của nhà thì vẫn giữ, không để trống.
- Lan sang hình khác chỉ gồm tỷ lệ và bật tắt lớp. Chữ, kích thước, tên, tầng là của riêng từng hình.

## Code

- Core: `Project/ViewFigures.cs` (hình trong bảng), `ViewPanelInfo.cs` (bảng hiện gì), `ViewFrameEdits.cs` (`ViewFramePatch` + áp vào dữ liệu), `ViewHalves.cs` (dựng nửa đã xóa từ nửa còn lại),
  `PlanScans.PlansFor` (hình mới của đường cắt chép: dùng cùng những tầng như hình đang cắt qua mặt bằng đó). Chữ trên hình: `Figures/Figure.cs` `FigureLabel`, vẽ bởi `DimFigure`. Test cùng tên.
- Module Project: `ViewPanelHost` (đọc lựa chọn, gửi lệnh), `ViewPairs` (ghép cặp), `ViewFrameSet.Edit.cs` (sửa, xóa, vẽ nửa thiếu trên cùng bộ `ViewFrameSet` với ⟳),
  `ProjectCommands.ViewPanel.cs` (`TPA_VIEW_EDIT`, `TPA_VIEW_GOTO`, `TPA_VIEW_DRAW`). `DimRegionWatcher` gọi mọi `ISelectionPanel` khi lựa chọn đổi.
- Tìm đường cắt, hình theo tên khối (`ViewReader.FrameIds`), không quét cả bản vẽ mỗi lần bấm chọn (người dùng 16/12: quét thì lag).

## Chưa làm

- Trích đoạn lấy từ mặt cắt, mặt đứng.
- Giới hạn tầm nhìn sâu của mặt cắt.
