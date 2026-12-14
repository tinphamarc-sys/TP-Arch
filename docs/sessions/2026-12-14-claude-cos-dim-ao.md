# 2026-12-14 — Claude — Trục cos như lưới trục: nét, điểm kéo, dim ảo

**Nhánh:** `claude/cos-dim-ao` (nền main 0.4.1)

## Yêu cầu

Người dùng gửi ảnh panel trục cos "Tầng 2" (nét trục cos hiện liền, grip ở đầu nét, ký hiệu thò ra ngoài):
"đồng bộ quy chuẩn nét của cote giống hệ trục, dời nét đứt cam cũng như điểm kéo của 2 đầu trục ra bằng mép ngoài của kí hiệu, thêm dim ảo nhập số giữa các cao độ".
Sửa theo ảnh, theo cách lưới trục đã duyệt (không hỏi thêm).

## Gốc

- Nét trục cos đã nằm trên layer lưới `A_Grid` (ACAD_ISO04W100), nhưng tool không đặt LinetypeScale (= 1) → ở 1/100 gạch quá nhỏ, nhìn như nét liền. Nét lưới đặt
  `tỷ lệ / LTSCALE`.
- Nét trục cos dùng grip đỉnh Polyline của AutoCAD → grip và nét gióng ở đầu nét (trong ký hiệu).
- Panel trục cos chưa có dim ảo (lưới có `GridAxisDims` + `ITempDimEditor`).

## Đã làm

- Core: `GridScales.LinetypeScale` (dùng chung, GridRenderer dùng lại); `LevelAxisRules.LayerVersion = 2` + `LayerFixVersion = 1` + `NeedsLinetypeFix`;
  `LevelAxisEnds` thêm `StartReach` / `EndReach` / `Grip(end)`, `LevelAxisAlignment.Guide` đặt ở `Grip`; mới `LevelAxisDims` (`For`, `NewCos`, `Reach`). Test
  `LevelAxisDimsTests` (7).
- Module Project: `LevelAxes.ApplyLinetypeScale` (lúc vẽ, đổi tỷ lệ — kể cả ô Tỷ lệ, trục cũ một lần qua `FixLayer`; ⟳ mở trục cần sửa qua `WrongLayer`), `Reach` (khung bao bản
  chèn, ký hiệu bị dời khỏi đầu nét → 0), `EndsOf`, `UpOf` public; `LevelGripOverrule` (XData filter, grip Start / End / Body — MoveGripPointsAt đặt đỉnh = đỉnh lúc lấy grip +
  khoảng kéo); `ReadLevelAxisInfo` thêm `Dims`, `CosValue`; `LevelAxisPanelHost.ShowDims` (Tab = "Sửa khoảng") → patch `CosValue` → `TPA_LEVEL_AXIS_EDIT` qua
  `EditSync.SendFollowUp`; lệnh sửa nhận `CosValue` như ô Cos.

## Đã thử

- `dotnet test` 2233 xanh; build 2021 + 2025.
- AutoCAD 2021 thử riêng (AutoCAD người dùng đang mở — không đụng): DLL thử `TPArch.Module.ZzLv2` + Cos đơn 4 trục (0 / 3600 / 6900 / 10200):
  tỷ lệ nét 100 (layer A_Grid, ISO04W100); grip trái ở x = −1205 (ký hiệu thò 1205; trục +10.200 thò 1342 do chữ dài); kéo grip đầu −2000 → đỉnh −2000; grip giữa +500 → cả nét
  lên 500; U lùi; panel thật hiện 2 dim 3600 / 3300, gõ 3900 trên dim dưới → cos +3.900 (ký hiệu theo), dim sau đó 3900 / 3000; trục giả "cũ" (v1, tỷ lệ nét 1) → ⟳ → 100.
  Ảnh in PNG: nét gạch chấm như lưới.
- Ghi chú khi thử: gọi `Entity.GetGripPoints` từ .NET hai lần trên cùng nét (có overrule managed) → AutoCAD ném "same key" trong bộ bọc — chỉ xảy ra với code thử, AutoCAD tự
  gọi thì không.

## Chưa kiểm / để sau

- Rê grip thật bằng chuột, Tab trên dim ảo bằng phím → F 1692–1697.
- Nét gióng khi các đầu thẳng hàng có ký hiệu rộng khác nhau chỉ đi qua điểm kéo của trục đang chọn; chưa có hình tạm gióng trong lúc rê grip trục cos.
