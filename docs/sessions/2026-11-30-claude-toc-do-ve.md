# 2026-11-30 — Claude Code: tốc độ vẽ + 4 ảnh thử (nhánh `claude/ve-net-tran`)

## Người dùng yêu cầu

4 ảnh: khe LED thành dạng như ảnh (máng hắt có gờ); layer trần cùng màu giật cấp; "lỗi nét" trong mặt cắt; cửa chưa gán model chỉ để biên dạng + chọn block cửa trên bản vẽ
để gán, lưu thư viện cửa JSON; dim chuẩn theo trần. Và: "lưu vào quy chuẩn" tối ưu tốc độ, chỉ vẽ lại chỗ đổi, không giật lag.

## Đã làm

- AGENTS.md mục 33 (tốc độ). `Services/RedrawTimer` ghi thời gian từng bước vào log.
- Gốc lag: `RoomDeployWatcher.OnLayer` đọc thiết lập trong sự kiện nét → nay chỉ ghi `LayerId`, `ClassifyCurveLayers` sau lệnh; `CeilingDrawSession.LayerId`.
- Chỉ vẽ lại chỗ đổi: Core `DeployItemSignature`, `DeployTag.Sig`, `Services/DeployReuse` (thay `DeployDimReuse`).
- Mép sau mặt trần không vẽ; dim trên theo trần; cửa mặt đứng chỉ biên dạng, `doorCodes` mặc định tắt; layer khe rèm / LED màu 150.

## Kiểm tra

- 1626 test; build Release 2021 / 2025 / 2026.
- AI thử AutoCAD 2021 (bản chép file đối tác): ✓ 14,5 s → 0,75 s; vẽ lại giữ ~310 / 327; MOVE một nét thấy rồi cập nhật → giữ chỗ mới; nút ✓ sáng / mờ / sáng khi vẽ, cập
  nhật, ERASE; tạo 2000 nét 0,06 s, MOVE 4273 nét 0,1 s; in mặt cắt B kiểm cửa, nét trần, dim.
- CHƯA thử: bản vẽ lớn thật của người dùng, AutoCAD 2025 / 2026, U sau ✓, mini panel ghi chú / cos sau khi giữ đối tượng cũ.
- Trong phiên người dùng chạy THU-NHANH lúc đang sửa dở → bản sửa vào stash, đã lấy lại đủ (`git stash apply`).
- Script thử `c2a.scr` gõ từ khóa B làm ĐẢO thiết lập `deploy.quick.dialog` của máy — đã trả về "1"; lần sau trả lại ngay sau khi thử.

## Còn dở / việc tiếp theo

- Grill-me gán block cửa + thư viện cửa JSON.
- Còn tối ưu được: `RoomDeployRules.Build` ~95 ms / bộ (phần tính hình), đọc nguồn lặp 3 lần trong ✓.

## Lượt sau: Khe LED = máng hắt

Hỏi "đường vẽ nằm ở đâu" (A tấm đứng / B giữa máng / C mép gờ) → "đường vẽ là tự do … trên mb sẽ là rectange từ C tới tường". Làm theo spec deploy-components
"Khe LED = máng hắt". Test 1628, build Release 3 bản. AI thử AutoCAD 2021: vẽ chữ nhật sát tường phải → mặt cắt A ra máng + gờ + dây LED, ✓ 0,99 s (file có 2 bộ).
Lỗi bắt được khi thử trên file người dùng: nét khe LED cũ nằm trên mặt tường từng nâng trần CẢ phòng (chọn nhầm phía lớn) — đã sửa + test; khe hẹp giữa hai tấm đứng
in ra vệt ty treo đặc — đã bỏ hatch hẹp < 100. Sửa lại trên máy: OSNAPCOORD (1 → 2) và LOGFILEPATH của AutoCAD 2021 bị script thử các phiên trước để lại.
CHƯA thử: nút "+" khe LED của panel Trần, nét hở / chữ L trong AutoCAD (mới có test Core), AutoCAD 2025 / 2026.

## Lượt sau: grill-me cửa 3 mặt

Người dùng mô tả quy trình cửa (mỗi kiểu cửa có hình mặt bằng / mặt đứng / mặt cắt, mặc định polyline kín, mini panel 3 ảnh + nút chọn mẫu quét trên màn hình,
tool chuẩn hóa + stretch, Lưu thư viện). Hỏi 9 câu, chọn: 1 mọi cửa cùng kiểu + Đồng bộ | Riêng; 2 giãn như STRETCH; 3 khung bao (MB thêm 1 điểm), NHẬN hatch đưa về
quy chuẩn; 4 theo vật liệu ⚙ Tiêu chuẩn; 5 giữ chiều sâu mẫu, sát mặt phía mở; 6 một mẫu mặt đứng, phía kia lật gương; 7 cửa đối tác: tool quét tạo block mới; 8 không
đụng mặt bằng gốc đối tác; 9 tên `<Mã>_CUA_D1_MB/MD/MC`. Spec `docs/specs/walls/door-views.md` (chặng DV1–DV4), chờ duyệt.

## Lượt sau: DV1 (Core mẫu cửa 3 mặt)

Người dùng "duyet" spec. Core `Walls/DoorSamples.cs` + `OpeningStyle.Samples / DepthPlacement` (chỉ ghi khi có — JSON cửa cũ không đổi). Test 1646 xanh (+18).
Chưa có phần AutoCAD (DV2 block + chèn, DV3 mini panel) → chưa có gì để người dùng thử.

## Lượt sau: DV2 + DV3 (cửa nền đối tác)

Người dùng "tiep". Mặt đứng / mặt cắt chèn block mẫu (`DeployDoorBlock`, `DoorSampleBlocks`), mẫu lưu ở kiểu cửa đối tác / ô Riêng, mini panel 3 ô mẫu + Trong tường,
lệnh `TPA_DOOR_SAMPLE` (panel hoặc gõ lệnh), đọc nét `DoorSampleReader`. Test 1650, build Release 3 bản. AI thử AutoCAD 2021: mẫu ghi sẵn → block DA_CUA_D1_MD; gõ lệnh
→ quét chữ nhật + hatch lạ → hỏi vật liệu → cửa ra mẫu. Lỗi bắt được: chữ tắt từ khóa vật liệu > 3 chữ (BTCT) → lấy 3 chữ đầu. Script thử: file đối tác có sẵn
TPA_PARTNERBASE → phải dictremove trước dictadd; chữ B của TPA_ROOM_DEPLOY đổi `deploy.quick.dialog` → trả state.json sau thử.
CHƯA: mặt bằng, cửa tool vẽ, thư viện, DV4; panel chưa thử bằng chuột.

## Lượt sau: mẫu mặt bằng + cửa tool vẽ

Người dùng "lam tiep". Core `DoorPlanFrame` / `PlanFrame` / `PlanShapes`, `OpeningSymbolGeometry` dùng mẫu mặt bằng; nền đối tác thay cửa trong bản chép block nền; module Tường
ô mẫu + `TPA_OPENING_SAMPLE`; tách `DoorSamplePicker` (Cad), `DoorBlockDefinitions`, `DoorSamplePreview` sang TPArch.UI. Test 1653, build Release 3 bản. AI thử 2021: mẫu mặt
bằng ra đúng trên mặt bằng phòng; lỗi bắt được: nét đối tác lệch 0,37 mm sinh block thừa → làm tròn rộng 10 mm khi lệch ≤ 2 mm. Script thử: cắt đầu script tại `(entmake`
trúng `(entmakex` → lỗi ngoặc LISP. CHƯA thử cửa tool vẽ trong AutoCAD.

## Lượt sau: ảnh thử mẫu cửa

Người dùng gửi 3 ảnh + 3 ý (khung giữa 80 → 100, hatch kính dày / sai góc, khác cỡ phải khác mã, không bấm được cửa trên mặt bằng, bỏ nét sáng cam vì lag). Gốc + cách sửa ở
spec door-views "Ghi chú ảnh thử 30/11". Test 1658, build Release 3 bản. AI thử 2021: D1/D2/D3_MB tách theo cỡ, 86 nét cửa trong block nền có mã, hatch kính giữ mẫu.
Đã sửa AGENTS.md mục 32 (bỏ sáng nổi). Còn: thư viện, DV4; bấm cửa trên mặt bằng chưa thử bằng chuột.

## Lượt sau: kính, xoay / lật, thư viện

Người dùng: thêm vật liệu kính AR-RROOF 45°, tiêu đề panel = mã cam, icon xoay / mirror từng mặt, sửa mặt bằng cửa sổ phóng to / lệch, chữ nhắc theo con trỏ, rồi làm bước
tiếp (thư viện). Gốc lỗi cửa sổ: phía mở = phía nhiều nét → thân bị coi là cánh. Test 1662, build Release 3 bản. AI thử 2021: mẫu không cung nằm gọn trong tường; lệnh
mẫu cửa chạy lại đủ. Lỗi bắt được bằng test: lật mẫu dời theo khung bao (nét không phủ hết bề rộng) → lật giữ khung mẫu. CHƯA thử bằng chuột: panel (xoay / lật, thư viện).

## Lượt sau: DV4 (block động + đọc lại BEDIT)

Người dùng: "làm tiếp" → DV4. AI tự quyết: block động chỉ mặt đứng / mặt cắt, đo tham số rộng / cao bằng thử tăng rồi hủy giao dịch; đọc lại BEDIT qua vân tay nội dung ghi
trong định nghĩa + lệnh tự gửi sau BCLOSE / REFCLOSE. AI thử 2021: block động D1a_elevation → D2 / D3 đúng cỡ; BEDIT thêm nét → lệnh tự chạy, mọi cửa cùng mã đổi. Lỗi bắt được khi
thử: block MC / MB cũ không được dựng lại nên không có thông tin → thêm dấu "dv4" dựng lại một lần. Test 1668, build Release 3 bản. CHƯA thử: cửa tool vẽ, Ctrl+Z.

## Ảnh thử DV4

Chữ nhắc con trỏ "?ng" = kiểu chữ SHX của file đối tác + nằm dưới ô nhắc Dynamic Input → kiểu chữ đọc được tiếng Việt, đặt phía trên con trỏ. Người dùng: mặc định quét nét
thường, block động chọn bằng từ khóa dưới command → "D Block động". Chưa chạy lại AutoCAD thử (AutoCAD của người dùng đang mở).
