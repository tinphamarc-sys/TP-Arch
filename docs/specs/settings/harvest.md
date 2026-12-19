# Hút trên bản vẽ để thêm ô layer / vật liệu

Người dùng chốt 19/12 (ảnh tab ⚙ Tiêu chuẩn, mũi tên chỉ icon ống hút cạnh LAYER / VẬT LIỆU): "điều chỉnh chức năng này dùng để hút trên bản vẽ để thêm nhanh nút
layer / vật liệu". Demo đã duyệt: https://claude.ai/artifact/VQswLjM35HYGre6Ahx2GC2

## Hành vi

- Icon hút cạnh **LAYER** (`TPA_LAYER_PICK`): dòng lệnh `Chọn đối tượng để thêm layer [Enter = xong]:` — bấm liên tiếp, Enter / Esc = xong.
  - Layer của đối tượng CHƯA có ô (so tên, không phân biệt hoa thường, cả layer hệ thống) → thêm ô mới mang **tên, màu (cả màu RGB), kiểu nét, độ dày, trong suốt** của layer
    trong bản vẽ (`LayerDefinition.StyleSet = true` — Áp chuẩn đặt đúng các giá trị này). "Continuous" lưu là rỗng (mặc định).
  - Đã có → thông báo nhỏ "Layer X đã có", không thêm trùng.
- Icon hút cạnh **VẬT LIỆU** (`TPA_MATERIAL_PICK`): `Chọn hatch để thêm vật liệu [Enter = xong]:` — chỉ nhận hatch.
  - Mẫu hatch CHƯA có vật liệu nào dùng → thêm ô: tên tạm = tên mẫu (đổi bằng chuột phải › Tên), mẫu, góc, màu (ByLayer giữ ByLayer), **mật độ** tính ngược từ tỉ lệ hatch
    theo tỷ lệ bản vẽ đang chọn trên tab (ADR-0018: mật độ mm giấy = tỉ lệ × khoảng nét gốc ÷ tỷ lệ; làm tròn 2 chữ số có nghĩa), layer riêng = ô layer thường cùng tên với layer
    của hatch (không có → theo layer hatch).
  - Mẫu đã có vật liệu → "Mẫu X đã có vật liệu". Hatch User-defined (U, nét song song tự đặt) → báo, bỏ qua (chưa có mẫu để lưu).
- **Chờ bấm Lưu** (người dùng chốt 19/12): ô mới vào bản nháp, icon Lưu chuyển cam như mọi thay đổi khác; hút nhầm thì xóa trước khi Lưu.
- **Thư viện hatch lưu vào thư mục TP Arch chung** (người dùng chốt 19/12, lượt 2 sau ảnh thử: mẫu YQ13_600_300 hút vào vẫn "chưa cài" — "những thư viện hatch chưa có
  sẽ được tool tự sao chép đưa vào bộ thư viện của TP Arch khi được bấm lưu để máy khác vẫn có thể sử dụng được"):
  - hút hatch mà máy chưa có mẫu → dựng lại mẫu từ nét của hatch (MỌI kiểu trừ User-defined — lượt 1 chỉ dựng kiểu Custom nên hatch đối tác kiểu PreDefined, mẫu chép
    thêm vào acadiso.pat máy đối tác, bị bỏ sót) → giữ tạm, ô vật liệu vẽ được hình mẫu, icon Lưu sáng. Mẫu đã có vật liệu mà máy thiếu → hút lại = đưa vào hàng chờ;
  - **bấm Lưu** → mọi mẫu vật liệu dùng mà thư viện TP Arch chưa có `<TÊN>.pat` và KHÔNG phải mẫu AutoCAD gốc (Core `StockHatchPatterns`) được chép vào
    **TP Arch › Thư viện › Hatch** — nguồn: mẫu hút đang chờ → mẫu có trên máy (acadiso.pat chép thêm, thư mục Support) → hatch trong bản vẽ đang mở. File đã có → giữ nguyên.
    Không tìm được nguồn → cảnh báo "Chưa chép được mẫu …";
  - máy khác dùng cùng thư mục TP Arch (copy / Google Drive) là có mẫu (thư mục tự vào Support của AutoCAD).
- Không hiệu ứng nổi trên ô mới (người dùng 18/12 bỏ sáng xanh) — chỉ thông báo nhỏ; ô xếp A–Z như các ô khác.

## Code

- Core: `Settings/StandardsHarvest` (`NewLayer`, `NewMaterial`, `PaperSpacing`), `Hatching/PatWriter` (`FromDrawnLines`, `Write`, `FileName`), `LayerStyles.TransparencyPercent`.
- Lệnh: `Commands/StandardsAssignCommands` (`LayerPick` / `ReadLayer`, `MaterialPick` / `ReadHatch`) — chỉ đọc bản vẽ (`doc.ReadOnly`), báo tab qua `StandardsPick.LayerPicked`
  (`PickedLayer`) / `MaterialPicked` (`PickedHatch`); mẫu chờ `StandardsPick.AddPendingPattern`. Dựng / tìm mẫu: Cad `HatchPatternCatalog.FromHatch` / `FindInDrawing` / `InUserFolder`.
- Lưu: `SettingsCommands.CopyHatchPatterns` (Core `StockHatchPatterns.ToCopy`, `PatWriter.Write`, Cad `HatchPatternCatalog.SaveUserPattern`).
- Tab: `SettingsViewModel.OnLayerPicked` / `OnMaterialPicked`.
