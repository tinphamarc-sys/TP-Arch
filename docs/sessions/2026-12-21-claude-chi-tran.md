# 20–21/12 — Claude — Chỉ trần (nút mới nhóm Trần)

**Yêu cầu** (ảnh đoạn chỉ thạch cao): "Tạo nút chức năng thuộc công cụ vẽ trần … vẽ chỉ trần thạch cao nhanh trên mặt bằng / mặt cắt, có minitab pick chọn model biên dạng
chỉ, … lưu thư viện phào chỉ để chọn nhanh, … thiết lập nhanh thông số, … cho tôi xem trước demo".

**Demo 5 lượt** (`docs/reference/chi-tran/demo-chi-tran.html`), người dùng chốt (chi tiết spec `interior/ceiling-molding.md`):
- chỉ trần không cắt ở cửa; dòng kích thước Cao · Rộng · 🔒 · Cos một hàng, nhãn sát ô ("Đổ ra" → Rộng); 🔒 bật mặc định; mặt bằng mặc định đủ gân;
- [Tự do | Phòng], Tự do mặc định; gạt Phòng + ⌖ Nét trần → cos theo trần, vẫn sửa tự do; Phòng thay "Phào" ở triển khai phòng (lượt 2);
- chuột phải biên dạng: Dùng, Mặc định, Đổi tên, Thông tin, Lấy lại hình, Lật, Chèn ra bản vẽ, Nhân bản, Xóa;
- hình tạm cam nét đứt; Mã NCC + Giá không bắt buộc, trong ▸ Nâng cao một hàng với [Gân | Viền]; bảng gọn, chữ ngắn.

**Đã làm (lượt 1)**:
- Core `Interior/CeilingMoldings.cs` (dữ liệu `tpa.molding`, 4 biên dạng tool, `MoldingRules`: gân, mép ↔ đường tường, đầu vát / vuông, khung mặt cắt 3 đỉnh — chịu MOVE / ROTATE /
  MIRROR / SCALE, chuẩn hóa polyline người dùng thành biên dạng, cos phòng + vùng giật cấp), `MoldingLibraryStore` (JSON trong TP Arch › Thư viện › Chỉ trần, `TpaFolder.MoldingsFolder`),
  `BimKinds.Molding`; 44 test (`CeilingMoldingTests`).
- Cad `Interior/MoldingEntities` (dấu XData `TPA_CT` / `TPA_CT_NET`).
- Module Interior: `MoldingWriter`, `MoldingJig` (hình tạm), `MoldingPanelHost` + `MoldingQuickViewModel` + `MoldingQuickPanel.xaml`, `MoldingCommands` (6 lệnh), nối `InteriorModule`
  (EditSync theo dõi hai dấu XData), `RoomWatchers` (bấm mép hoặc gân → panel). Nút ở bảng `CommandPlacements` (nhóm Trần, icon `Tpa.Icon.Molding`), icon `Tpa.Icon.Lock`.
- Dựng thử XAML ngoài AutoCAD (chương trình WPF tạm, `XamlReader` + VM thật) → sửa: icon khóa không hiện (style `Tpa.Icon` lấy màu từ Button cha — ToggleButton phải tự đặt
  Stroke), ô Cos cắt chữ, khung lưu lệch hàng; bỏ `Separator` trong menu chuột phải (ItemContainerStyle MenuItem áp cho Separator → lỗi lúc mở menu).

**Kiểm**: Core test 2734 xanh; build 2021 + 2025 xanh. CHƯA thử trong AutoCAD: F 1979–1994.

**Để sau** (plan CT3–CT4): triển khai phòng vẽ chỉ Phòng thay Phào; nét thấy của chỉ khi trần giật cấp; ⌖ Nét trần bấm trên mặt cắt; phím một chạm F (KeyHook); thống kê chỉ;
sửa nhiều chỉ một lúc.

## Lượt 2 (21/12) — người dùng "làm tiếp" 6 việc còn lại

**Đã làm**:
- **Triển khai phòng (CT3)**: Core `Project/DeployMoldings.cs` (`DeployMolding`, `DeployMoldingRules`: nét mặt bằng, độ hạ nét thấy = bậc ngang biên dạng, khoảng nhìn thấy trước
  đường cắt, chỗ cắt + hệ số giãn tường xiên, biên dạng cắt); `RoomDeployLayout`: `RoomDeployInput.Moldings`, `AddMoldingLines` (mặt bằng, theo mắt Nét trần), khối mặt cắt (theo mắt
  Phào), phòng có chỉ → không vẽ phào. Module Dự án: `ReadMoldings` (nhớ `ModelCache`), mã nguồn bộ có `|ct:`, `RoomDeployWatcher` coi polyline chỉ như hốc, `FinishRunReader` bỏ đọc
  nét phào khi có chỉ. Bấm nét `molding` trên hình → panel chỉ (`RoomWatchers`).
- **⌖ Nét trần trên mặt cắt**: `MoldingCeilingPick` (GetNestedEntity không tương tác tại điểm bấm, thẻ `part.ceiling` → phòng; cao = mặt dưới tấm − nét sàn hoàn thiện cùng hình);
  `MoldingRules.SnapCeilingElevation`. Đọc thẻ chung `TPArch.Cad.AutoCAD.Interop.DeployTags` (Dự án trỏ về).
- **Phím một chạm F**: lõi `KeyHook` → `TPArch.Cad.AutoCAD.Shortcuts.OneTouchKeys` + `CursorNudge` (bỏ hai bản chép); `KeyHook` của Tường thành vỏ mỏng (cùng phím / hành vi).
  Lệnh Chỉ trần bật hook quanh vòng vẽ, tắt khi hỏi phía (N / P). Thao tác "Lật" trên bảng Phím tắt ghi thêm "Chỉ trần".
- **Thống kê (CT4)**: Core `Interior/MoldingSchedules.cs` (dài theo mặt tường, gộp mã + cỡ + Mã NCC + giá, bảng có TỔNG), `MoldingScheduleRenderer` + `MoldingTableSource`, lệnh
  `TPA_CEILING_MOLDING_SCHEDULE` (nút tab Thống kê), tự cập nhật sau vẽ / sửa / ⌖ / đồng bộ.
- **Chọn nhiều chỉ**: `MoldingPanelHost.ShowEdit(items)` + `Handles`; `Edit` / `Bind` áp cả nhóm một bước UNDO; đồng bộ sau lệnh giữ nhóm.

**Kiểm**: Core test 2749 xanh (+15: `DeployMoldingTests`, `MoldingScheduleTests`); build 2021 + 2025 xanh. CHƯA thử trong AutoCAD: F 1995–2004.

**Lưu ý cho AI sau**: tiền trong bảng cách nhóm bằng dấu cách (cột dài dùng dấu chấm thập phân như bảng tường); panel vẫn hiện "85.000". Chọn nhiều chỉ: ô hiện số của chỉ đầu.
