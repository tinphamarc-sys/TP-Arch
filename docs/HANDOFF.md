# Bàn giao — trạng thái hiện tại

> AI nào mở phiên mới: đọc `AGENTS.md` rồi file này. Cuối phiên: cập nhật file này (ghi đè, giữ ngắn ~1 trang) +
> viết nhật ký trong `docs/sessions/`. Lịch sử chi tiết ở `docs/sessions/`, kế hoạch đầy đủ ở `docs/plan.md`.
## CHỜ người dùng
- Nút gạt ở **Lưới trục** + "Cùng phía | Riêng": đề xuất bỏ. Panel **Cửa**: đề xuất giữ.
- Gộp `thu-nghiem` vào `main` (PR #158).

## Người dùng chốt 24/12 (chiều) — hướng làm từ nay
- **Vào vai người dùng tool**, đi từ tab đầu tới tab cuối để ra một bộ hồ sơ; thiết kế lại tab + bảng nhỏ: trực quan, tinh tế, gọn, **nhiều hình, icon, ít chữ**, nhìn vào là vẽ được ngay.
- **Được tùy chỉnh tool tùy ý**, miễn là triển khai bản vẽ nhanh nhất và dễ dùng nhất. Hồ sơ mẫu chỉ để tham khảo (AGENTS mục 35).
- **In PDF và file đối tác: làm SAU**, khi các phần khác đã hoàn thiện. In cả bộ PDF đang dở ở nhánh `claude1/in-pdf` (chưa thử trong AutoCAD).
- **Mọi công cụ vẽ được tự do ở mọi hình**: mặt bằng, mặt cắt, mặt đứng (vd. dầm, sàn trên mặt cắt) — AGENTS mục 36.
- **Mọi đối tượng tool vẽ ra sửa tự do bằng mọi cách**, tool không chặn, không hoàn lại; rà cả công cụ cũ — AGENTS mục 37.

## Claude 1 (trên máy người dùng)
**Mới nhất (24/12, lượt 7 — nhánh `claude1/tuong-khep-goc` rồi `claude1/tab-bang-hinh` → `thu-nghiem`, nền PR #168): TAB BẰNG HÌNH + TƯỜNG KHÉP GÓC.** Mười tab theo thứ tự làm hồ sơ, mỗi nút một hình, hàng
"vẽ ngay" (bấm T200 là vẽ), thẻ mẫu, khung tên dự án gõ thẳng; vẽ tường về điểm đầu là tường kín. ADR-0035, spec `ui/picture-tabs.md`; nhật ký `2026-12-24-claude-tab-bang-hinh.md`. F 2178–2190.
**Việc tiếp:** (1) vẽ ở mọi hình: dầm, sàn, tường, cột trên mặt cắt / mặt đứng; (2) bảng nhỏ bằng hình (số gõ ngay trên hình); (3) robot rà "tự do" mọi loại đối tượng; (4) khung tên cho bộ triển khai
(ô "Đặt vào khung bản vẽ" đang luôn mờ, bộ mới không có khung); (5) công cụ còn thiếu theo `docs/de-xuat`. In PDF, file đối tác: sau cùng.

**(24/12, lượt 6 — nhánh `claude1/bang-thiet-lap-bo` → `thu-nghiem`): BẢNG THIẾT LẬP BỘ.** Đổi nhiều ô liên tiếp không mất hình (chỉ ghi ô vừa đổi: Core `DeployPanelEdits`); đổi tên mặt cắt giữ chỗ, khung,
nét sửa tay, block (Core `DeployRenames`, module `DeployRenameAdopter`); "Vẽ lại cả nét sửa tay" thành nút chạy một lần. Spec room-deploy "Panel Thiết lập bộ". Test Core 3061; thử thật `thiet-lap-bo` 16/16,
`thiet-lap-bo-2` 21/21, chạy lại 3 kịch bản cũ đều đạt (F 2172–2177).

**(24/12, lượt 5 — nhánh `claude1/keo-cua` → `thu-nghiem`, nền PR #165): KÉO CỬA BẰNG TAY NẮM.** Trượt dọc tường thì dừng sát cửa bên cạnh / nách (trước: chồng là trả về); kéo xa tường hơn nửa bề rộng cửa
thì cửa rời tường: gần tường khác hút vào như Đặt cửa, không thì đứng riêng theo con trỏ. Kết quả như MOVE, Ctrl+Z một lần, bảng Cửa giữ nguyên. Core `DoorGripDrag`, `WallGripRules.NearestFit`; module
`WallCommands.DropDoors`. Spec wall-grips. Thử thật: `keo-cua` 17/17, 5 kịch bản cửa cũ chạy lại đều đạt (F 2167–2171).

**(24/12, lượt 4 — nhánh `claude1/cua-roi-tuong` → `thu-nghiem`, nền PR #164): CỬA RỜI TƯỜNG VẪN LÀ CỬA.** Dời cửa sang tường khác giữ mã ô cửa, bản lề, phía mở (tường vuông góc thì cửa quay theo); đè cửa khác /
quá đầu tường / xoay lệch / SCALE quá chỗ / chép ra chỗ trống → cửa đứng riêng, có chỗ trên tường là tự gắn; kéo hẳn ra ngoài thì để yên. Cửa vừa xóa vẫn nhớ trong phiên: OOPS, cắt dán ra đúng cửa cũ. Core `StandingDoors.Loosen` / `Attach(turn, inside)`, `RawDoorMark.Pulled`; module
`MakeStanding`. Spec door-free-place phần 4. Thử thật: `cua-roi-tuong` 23/23, `cua-roi-tuong-2` 28/28, chạy lại 9 kịch bản liên quan đều đạt (F 2159–2166; chưa thử cửa có mẫu block động, Ctrl+X / Ctrl+V bằng clipboard thật).

**(24/12, lượt 3 — nhánh `claude1/len-theo-cua-doi` → `thu-nghiem`, nền PR #163): LEN THEO CỬA.** Sửa lỗi 4 dưới đây: cửa đi dời / đổi rộng / xóa / thêm → len liền chỗ cũ, hở chỗ mới, Ctrl+Z một lần, triển khai
phòng vẽ lại một lần (0,17 giây). Core `SkirtingDoors`, module `SkirtingDoorWatcher` + `TPA_SKIRTING_DOORS_AUTO`; không thêm dữ liệu vào bản vẽ. Spec skirting.md "Len theo cửa". Thử thật: `len-theo-cua` 18/18,
`len-theo-cua-2` 23/23, `len-theo-cua-3` 21/21 (F 2153–2158).
Biết trước, chưa làm: dời cả bức tường thì len không theo.

**(24/12, lượt 2 — nhánh `claude1/phong-len-theo-cua`, PR #163, nền PR #162): PHÒNG TRÊN NÉT CAD + LEN / CHỈ TRẦN VẼ TRƯỚC TAG.** Đã sửa lỗi 1–3 dưới đây, thử thật bằng kịch bản mới
`phong-net-cad` (23/23) và chạy lại 9 kịch bản cũ. Làm: Core `DoorSwings` (khép ô cửa vẽ bằng nét), `MoldingRooms` (gắn / chờ tag), `LayerIds.SkippedForRooms`; Cad `LayerMute`; module `MoldingRoomBinder`, `RoomTables`, `DrawWalls`.
Spec rooms.md, ceiling-molding.md, skirting.md. F 2147–2152 (2152 chưa kiểm).
Biết trước, chưa làm: triển khai phòng nét CAD chưa vẽ tường / cửa trên mặt cắt; COPY tag phòng giữ nguyên số (P1) như trước.

**(24/12, lượt 1 — nhánh `claude1/kich-ban-2` → `thu-nghiem`, nền PR #161): THÊM 6 KỊCH BẢN, 9 KỊCH BẢN ĐẠT HẾT 98/98 MỤC TRONG AUTOCAD 2021.** Bảng kịch bản ↔ mục F: `tools/robot/README.md`.
Đo: triển khai một phòng (mặt bằng + 4 mặt cắt) = 2 lần bấm, 1,5 giây; dời cửa → cả bộ vẽ lại 0,19 giây. Hai lỗi của robot đã sửa: bấm bị bỏ qua khi AutoCAD thử nằm trước, và sau khi gõ vào ô của bảng nhỏ.
Robot tìm ra 4 lỗi của tool (1–3 đã sửa ở lượt 2, 4 ở lượt 3):
1. P Phòng (len, chỉ trần) ở phòng chưa có tag → nét chạy vòng theo cánh cửa + cung cửa.
2. Đặt tag phòng trên nét CAD có cửa → diện tích trừ mất cung cửa (12,00 m² ghi 11,36 m²).
3. Len / chỉ trần vẽ bằng P trước khi phòng có tag → triển khai phòng không thấy.
4. Dời cửa → len vẫn hở ở chỗ cũ, chạy xuyên cửa mới.
Ghi để xét sau: đổi màu tường bằng Properties rồi sửa cửa → tường về ByLayer (AGENTS mục 29).

**(23/12, lượt 10 — nhánh `claude1/robot-nua-trai` → `thu-nghiem`): ROBOT CHẠY THẬT TRONG AUTOCAD 2021, Ở NỬA PHẢI MÀN HÌNH, KHÔNG CHIẾM CHUỘT.** #155 + #156 + #157 đã vào `main`. Ba kịch bản đạt hết: `dat-do` 11/11,
`dat-do-hut` 5/5, `dat-cua` 7/7 → đã kiểm đường chính (chưa đủ từng ý) của F 2051, 2052, 2055, 2061–2063, 2071, 2074–2076, 2125, 2141, 2143. Sửa một lỗi thật: tên block mẫu đồ có dấu → không dấu. Đã sửa theo nhận xét
của Claude 2 (acad.pgp, Support Path, ui-state). Việc tiếp: kịch bản cho các mục F còn lại (1979–2146, trừ các mục vừa kể), rồi phần Cad của "in cả bộ PDF" khi Claude 2 xong Core.

## Claude 2 (web)
Xem `docs/de-xuat/` (PR #160): ba đề xuất đã được ĐỒNG Ý kèm điểm đổi. Đề xuất 1 (in cả bộ PDF) Claude 1 làm trọn (đã có code trên máy).
**Việc tiếp: soát bù #161–#167, rồi soát #168 và hai PR sau nó (tường khép góc, tab bằng hình)** — người dùng bảo gộp ngày 24/12 nên đã vào `thu-nghiem` trước khi soát; thấy lỗi thì mở PR sửa hoặc ghi vào PR #158.

## Trước đó
**(23/12, lượt 8 — nhánh `claude/dat-do-dot-2`, nền PR #156 → #155, cả hai chưa gộp): ĐẶT ĐỒ — PHẦN 2a ĐỢT 2 ĐÃ CODE.** Người dùng: "lam tiep". S lấy mẫu từ bản vẽ thành .dwg ba mặt (Core `FurnitureModel`, Cad
`SampleDwg` dùng chung với thư viện cửa), Giãn | Cố định, sửa từng mặt, kéo xếp ô, Hoàn tác thư viện, hình thật cho block, tay nắm giữa có hút (`FurnitureGripOverrule` → `TPA_FURNITURE_MOVE`). Test 2893, build 2021 + 2025, ghi / đọc
file + dựng block + đổi cỡ kiểm bằng accoreconsole 2021. CHƯA thử trong AutoCAD: F 2125–2146 (và 2071–2124). CHỜ người dùng: panel **Cửa**, **Lưới trục**, "Cùng phía | Riêng" có bỏ nút gạt không. Việc tiếp: sửa theo ảnh thử →
gộp lần lượt #155 → #156 → PR này khi được đồng ý → phần 2b.

**(23/12, lượt 7 — nhánh `claude/bo-nut-gat`, nền PR #155 chưa gộp): BỎ NÚT GẠT ĐỒNG BỘ | RIÊNG — ĐÃ CODE.** Người dùng: "làm tiếp, và có bỏ nút gạt". ADR-0033, AGENTS mục 31 viết lại: sửa chỉ đổi món đang
chọn, lan bằng nút "Áp cho N … khác" (`SpreadOffer` / `SpreadButton` / `SpreadControl<T>`). Đã đổi: ký hiệu cửa, cos phòng, trục cos, ghi chú vật liệu, hướng nhìn / trích đoạn / nét đứt, bộ dim; đồ nội thất dùng chung
nút mới. Test 2866, build 2021 + 2025, soát bảng bằng ảnh dựng ngoài AutoCAD. CHƯA thử trong AutoCAD: F 2107–2124. CHỜ người dùng: panel **Cửa**, **Lưới trục** và "Cùng phía | Riêng" có bỏ luôn không.
Việc tiếp: Đặt đồ 2a đợt 2 (spec furniture "Để đợt 2").

**(23/12, lượt 6 — cùng nhánh `claude/dat-do-noi-that`, PR #155): ĐẶT ĐỒ — PHẦN 2a ĐỢT 1 ĐÃ CODE.** Người dùng: "làm tiếp". Core `FurnitureCatalog` (40 món có mã, phòng, chủ đề), `FurnitureFigures` (ba mặt),
`FurnitureLibraryRules` (`FurnitureChoice`, ★ / mẫu `thu-vien.json`, lọc / tìm, `FurnitureQueue`), `tpa.furniture` v2 + migration, hút theo độ cao + vùng trống. Module: `FurnitureDisk`, panel viết lại (phòng + chủ đề · 5 ô ·
số đo · nút phạm vi · ▸ Nâng cao ba mặt `FurnitureViewsPreview` · ▸ Thư viện), phím T / N. Lớp chung thêm: `PanelMore.Group` (mỗi lúc mở một khối), `QuickPanelWindow.EscapePressed`. Test 2862, build 2021 + 2025; 40 block tạo thật
trong accoreconsole 2021. CHƯA thử trong AutoCAD: F 2087–2106 (và 2071–2086). **Dữ liệu v2: mọi máy phải cập nhật cùng lúc.** Việc tiếp: người dùng thử → sửa theo ảnh → gộp PR #155 khi được đồng ý → 2a đợt 2 (danh sách ở
spec "Để đợt 2"). (Câu bỏ gạt Đồng bộ | Riêng: đã trả lời CÓ — lượt 7.)

**(23/12, lượt 5 — nhánh `claude/dat-do-noi-that`, nền main 349c0de sau PR #154): ĐẶT ĐỒ NỘI THẤT TỰ DO — PHẦN 1 ĐÃ CODE.** Người dùng duyệt demo: "bắt đầu code". Spec `interior/furniture-free-place.md`
(12 câu + quy trình gọn + "Ghi chú phần 1"), demo `docs/reference/dat-do-noi-that/demo-day-du.html`. Làm: Core `FurniturePlacement` (dùng chung `OpeningPlacementSolver.SnapInGap` với cửa) + `FurnitureDims`;
`FurniturePlaceJig`, `FurnitureSceneReader`, `FurnitureDimsHost`, panel 304 px; chuyển xuống lớp chung: `RawLines`, `ScreenPoints`, `JigSketch` (Cad), `DimInputBox` (UI) — Đặt cửa dùng lại, cách chạy như cũ.
Test 2842, build 2021 + 2025. CHƯA thử AutoCAD: F 2071–2086 (nhớ thử lại nhanh Đặt cửa F 2040–2070 vì đổi chỗ code dùng chung). Việc tiếp: người dùng thử → sửa theo ảnh → phần 2a (mã đồ + dữ liệu v2, thư viện theo
phòng, đồ vệ sinh đủ 3 mặt, tay nắm giữa có hút). 

**(23/12, lượt 2 — PR #154): ĐẶT CỬA TỰ DO — PHẦN 3 ĐÃ CODE, ĐỦ 3 PHẦN** (cùng nhánh). Người dùng: "tiếp". Chỗ trống → cửa đứng riêng theo con trỏ (jig `StandingThickness`, phím R
`ToolActions.Rotate`, W hai điểm), đặt = `FreeDoor` + `RawDoorMark` rỗng; tường tool vẽ / sửa đi qua hoặc MOVE / COPY cửa lên tường → `AttachStandingDoors` (gọi trong `AutoJoin` + `RunSync`; Core
`StandingDoors.Attach`, giữ mã ô cửa / bản lề / phía mở). Bỏ câu chặn "chưa có tường". Test 2822, build 2021 + 2025. CHƯA thử AutoCAD: F 2040–2070. Việc tiếp: chờ người dùng thử cả 3 phần rồi sửa theo ảnh.

**(23/12, lượt 1 — PR #154): ĐẶT CỬA TỰ DO — PHẦN 2 ĐÃ CODE** (cùng nhánh). Người dùng: "tiep". Cặp nét CAD song song 40–600 (cả xref) = tường tạm cho jig (Core `RawWallIndex`,
`RawWalls.ToWall`; module `RawLines`, `WallCandidate.FromRaw`, jig `RawLookup`); đặt = block cửa tự do + cắt nét thật / má cửa (`RawDoorCutter`, dấu XData `TPA_CUA_CAT` = Core
`RawDoorMark`); xóa / MOVE / COPY / đổi rộng → trả nét theo hình rồi cắt lại (hook `TPA_OPENING_SYNC`, mini panel). Xref / layer khóa → chỉ block. Bỏ chặn "chưa có tường TP-Arch".
Test 2810, build 2021 + 2025. CHƯA thử AutoCAD: F 2051–2060 (+ F 2040–2050). Việc tiếp: phần 3 (cửa đứng riêng ở chỗ trống, tự gắn vào tường tool vẽ qua sau).

**(22/12, lượt 2 — PR #154): ĐẶT CỬA TỰ DO — PHẦN 1 ĐÃ CODE** (cùng nhánh). Người dùng: "code". Chia 3 phần; làm phần 1: Core `OpeningPlacementSolver` thêm `OpeningSnapOptions`
(EQ → thẳng tâm cửa tường song song ≤ 80 → mép cách nách 100 → bước), `AlignStations`, `NearHinge`; `RecentList` chung (chỉ trần dùng lại); `ToolActions.Edges` (W) + `Code1…5`.
Jig: bản lề sát nách (`HingeNear`, F đảo), dim tạm 3 ô (`DimCell`) phía không cánh, nét dóng xanh; lệnh: Tab vòng 3 ô (ô rộng = đổi rộng, Riêng), W hai mép (`PlaceByEdges`, thả phím
một chạm khi hỏi điểm — `OneTouchKeys.Paused`), 1–5 đổi mã, bỏ mũi tên. Panel lúc đặt: `DoorPlaceTiles` + `DoorPlaceOptions` quanh `DoorPanel` (QuickPanelWindow tìm nút đầu bảng trong
khối con). Test 2793, build 2021 + 2025. CHƯA thử AutoCAD: F 2040–2050. Việc tiếp: phần 2 (đặt trên cặp nét CAD — cắt nét thật kiểu `MoldingTrims`; xref → block đè; bỏ chặn "chưa có tường"),
phần 3 (cửa đứng riêng ở chỗ trống, tự gắn vào tường vẽ sau — xem `WallCommands.FreeDoors.cs` / `FreeDoors` đã có).

**(22/12, lượt 1): ĐẶT CỬA TỰ DO — SPEC + DEMO** (nhánh `claude/dat-cua-tu-do`, nền main 6f32c53 sau PR #152). Người dùng: "lên demo nghiên cứu nâng cấp nút đặt cửa tự do hơn,
dễ dùng hơn". Demo `docs/reference/dat-cua-tu-do/demo-dat-cua-tu-do.html` + 7 câu chốt (spec `walls/door-free-place.md`): nét CAD → cắt nét thật (ghi bản gốc), xref → block đè; chỗ trống → cửa
đứng riêng tự gắn vào tường vẽ sau; bản lề sát nách gần; 5 ô mã + phím 1–5 (GIỮ ô Kiểu); hút cách nách đổi được trong ▸; dời / đổi rộng GIỮ như cũ (không grip); bỏ phím mũi tên.
Kèm (demo, không phản đối): Tab 3 ô (nách · rộng · nách), W hai mép, hút thẳng hàng + bước 10/50/100.

**Mới nhất (21/12, lượt 5 — PR #151): LEN CHÂN TƯỜNG — ĐÃ CODE** (nhánh `claude/len-chan-tuong`, nền main f9a08ff sau PR #150). Người dùng: "tận dụng lại
công cụ vẽ chỉ trần để làm nút vẽ len chân tường, nằm trong mục Sàn trong tab công cụ vẽ" → demo + 7 câu (spec `interior/skirting.md`) → "bat dau code". Làm: len = `CeilingMolding`
`Place = "floor"` (Core `MoldingPlaces`, `SkirtingProfiles` L1–L5, `MoldingCover` theo hướng `Away`, `SkirtingRules` cắt / nối ở cửa đi, `MoldingScheduleRules` lọc theo chỗ);
module Interior `MoldingTool.Ceiling / Floor` + `MoldingDrawState.For(place)` (nhớ riêng `interior.skirting.*`), hai `MoldingPanelHost` cùng XAML (len: ô Dày, gạt Cắt cửa / Liền,
chip Gỗ / Gạch / Nhựa / Nhôm, không Vát / Vuông, Gân / Viền); nút Len tường (nhóm Sàn mới) + Bảng len; triển khai phòng vẽ len từ đối tượng len (mặt cắt), bỏ len cũ (ô Cao len,
nét len C1d, mắt "Nét len"). Test 2779, build 2021 + 2025. CHƯA thử trong AutoCAD: F 2020–2031. Lệch đã biết: hình tạm lúc vẽ chưa hiện chỗ hở cửa (cắt khi ghi). 22/12 ảnh thử "len tường bị ngược": ô hình len trong panel vẽ theo hướng chỉ trần (chúc xuống) → đã lật theo hướng sàn (`MoldingTile(…, up)`), F 2032. Người dùng: "điều chỉnh gán nút layer mặc định là màu by layer" → nét len / chỉ trần ByLayer (trước lấy màu hiện hành CECOLOR qua SetDatabaseDefaults), F 2033. Ý thật của người dùng: bấm ô layer ở ⚙ Tiêu chuẩn → màu ByLayer (gán cho đối tượng chọn: Màu = ByLayer; chưa chọn: CECOLOR = BYLAYER) — `StandardsAssignCommands`, spec `settings/material-tiles.md`, F 2034.

**(21/12, lượt 4 — PR #150): CHỈ TRẦN — ĐỦ NÉT + NHỚ CÁCH VẼ** (nhánh `claude/chi-tran-4`, nền main 99bc353 sau PR #149). Ảnh thử người dùng "fix thiếu nét": vẽ ở chỗ trống thì
mặt bằng thiếu nét lưng chỉ (nét vát thò ra) và mặt cắt nhiều điểm thiếu nét đỉnh dán trần — gốc: tool cố ý bỏ hai nét đó vì "đã có nét tường / trần". Sửa: `MoldingRules.PlanLines(…, back: true)`
(chỉ tự do; triển khai phòng giữ không nét lưng), `MoldingRunRules.Build` thêm nét đỉnh. Người dùng: "các thao tác vẽ phải ghi nhớ các thiết lập trước đó … lưu quy luật này vào quy chuẩn
code" → AGENTS mục 22 thêm "cách vẽ / nhánh lệnh cũng nhớ"; lệnh Chỉ trần nhớ cách vẽ (`MoldingDrawState.Mode`, từ khóa `MoldingModeKeys` M / N / P / C ở lời nhắc đầu mỗi cách,
Enter / Esc = xong lệnh; N / P giờ lặp) + đầu chỉ (`RunEnd`). Test 2764, build 2021 + 2025. CHƯA thử trong AutoCAD: F 2016–2019 (+ F 1979–2015). Việc sau: soát các lệnh vẽ khác
có nhiều cách (từ khóa ở lời nhắc đầu) xem đã nhớ cách lần trước chưa.

**(21/12, lượt 3 — PR #149 đã gộp): CHỈ TRẦN — VẼ NHIỀU ĐIỂM TRÊN MẶT CẮT, CHE NÉT THẤY, CUNG TRƠN, THƯ VIỆN TRONG PANEL** (nhánh `claude/chi-tran-3`, nền main 00c4def sau PR #148;
demo đã duyệt `docs/reference/chi-tran/demo-chi-tran-mat-cat.html` + `demo-thu-vien-chi.html`, spec `interior/ceiling-molding.md` mục "Lượt 3"). (1) C Mặt cắt: góc trần → các góc gấp →
điểm cuối, cùng cos điểm đầu; đầu Cắt / Thấy / Cụt (C), góc gấp hiện hình phào trụ lồi xen kẽ, F lật góc cuối, U lùi — Core `MoldingRuns.cs` (`MoldingRun`, `MoldingRunRules`), kiểu
`MoldingKinds.Run`, jig `MoldingRunJig`, `MoldingWriter.CreateRun`. (2) Chỉ che nét thấy cạnh tường sau nó: triển khai phòng `DeployMoldingRules.HideBehind`; nét CAD thường bị cắt +
ghi bản gốc trong dấu `TPA_CT` ("t:", `MoldingTrims`) — xóa / sửa chỉ trả nét, nét người dùng tự sửa thì giữ + báo. (3) Cung trơn: `MoldingRules.Dense / Smooth / Corners`
(polyline có bulge, vát chỉ ở góc thật, CT1 cung thật). (4) Panel 304 px theo demo: 5 ô gần đây, ▸ Thư viện (tìm, bộ = thư mục con, chip ★ / vật liệu, ＋ Từ bản vẽ tự lưu "Của tôi",
Tên / V.liệu sửa tại chỗ, ☆ ⧉ ⤓ ⟲ 🗑 📁); bỏ menu chuột phải. Test 2763, build 2021 + 2025. CHƯA thử trong AutoCAD: F 2005–2015 (+ F 1979–2004 lượt 1–2). Lệch demo (đã báo):
ô Tên không tự lấy focus (giữ phím AutoCAD); chỉ nhiều điểm trên hình triển khai của tool không cắt nét tool (hình tự vẽ lại che); chỉ nhiều điểm theo trục X của WCS.

**(21/12, lượt 2 — PR #148 đã gộp): CHỈ TRẦN — 6 VIỆC CÒN LẠI** (cùng nhánh `claude/chi-tran`, PR #147). Người dùng "làm tiếp": (1) ⌖ Nét trần bấm trên nét trần mặt cắt triển khai
(`MoldingCeilingPick` — chọn lồng không tương tác tại điểm bấm, thẻ nguồn trần → phòng, cao tấm trần − nét sàn hoàn thiện cùng hình → `MoldingRules.SnapCeilingElevation`);
(2)(3) chỉ Phòng thay Phào trên triển khai phòng: Core `DeployMoldingRules` + `RoomDeployInput.Moldings` (mặt bằng mép + gân; mặt cắt biên dạng cắt giãn theo tường xiên + nét thấy
mỗi bậc, cos riêng từng chỉ), module Dự án đọc chỉ (`MoldingEntities.AllPlan`, nhớ trong `ModelCache`), mã nguồn bộ đổi khi chỉ đổi, bộ theo dõi coi polyline chỉ như hốc, nét phào
không đọc ngược khi có chỉ; (4) bảng thống kê `TPA_CEILING_MOLDING_SCHEDULE` (Core `MoldingScheduleRules`, `MoldingScheduleRenderer`, tự cập nhật sau lệnh chỉ / đồng bộ);
(5) chọn nhiều chỉ → `MoldingPanelHost.Handles`, lệnh sửa / ⌖ áp cả nhóm; (6) phím một chạm F: lõi `KeyHook` chuyển về lớp CAD `OneTouchKeys` + `CursorNudge` (Tường dùng
chung, hành vi giữ nguyên). Test 2749, build 2021 + 2025. CHƯA thử trong AutoCAD: F 1995–2004 (+ F 1979–1994 lượt 1).

**(21/12, lượt 1): CHỈ TRẦN — NÚT MỚI NHÓM TRẦN** (nhánh `claude/chi-tran`, nền main 4cb7d82 sau PR #146; spec `interior/ceiling-molding.md`, demo 5 lượt đã duyệt
`docs/reference/chi-tran/demo-chi-tran.html`). Người dùng (ảnh đoạn chỉ thạch cao): nút vẽ nhanh chỉ trần trên mặt bằng / mặt cắt, minitab chọn biên dạng bằng hình + ô pick + thư viện.
Chốt qua demo: không cắt cửa; Cao · Rộng (không "Đổ ra") · 🔒 (bật) · Cos một hàng; [Tự do | Phòng] Tự do mặc định, gạt Phòng + ⌖ Nét trần → cos theo trần; chuột phải biên dạng 9 việc;
hình tạm cam nét đứt đủ gân; Mã NCC + Giá trong ▸ Nâng cao cùng [Gân | Viền]. Làm lượt 1: Core `CeilingMoldings` / `MoldingLibraryStore` (+44 test), chỉ = polyline thường (như hốc),
module Interior `MoldingCommands` (vẽ PLINE / N / P / C, sửa, gắn phòng, ⌖ lấy biên dạng, chèn, đồng bộ sau lệnh), `MoldingPanelHost` + XAML (đã dựng thử ngoài AutoCAD, chụp hình bảng).
Test 2734, build 2021 + 2025. CHƯA thử trong AutoCAD: F 1979–1994. (CT3–CT4 làm ở lượt 2 ngay trên.)

**(19/12, lượt 8 — PR #146 đã gộp): LÀM GỌN KHỐI KIỂU DIM THEO DEMO** (nhánh `claude/kieu-dim-gon`, nền main sau PR #144). Ảnh palette thật chật / lệch so với demo → sửa XAML
khối Kiểu dim (`SettingsView.xaml`): cột nhãn 92, ô số một dòng (style `DimField` / `DimHint`), mũi tên `DimArrowList` một hàng nút nhỏ, dòng riêng "Vị trí chữ", màu = ô nhỏ
`DimSwatch`, Tạo cho = chip nhỏ + ô thêm cuối hàng (`DimScaleChip.IsAdd`), Nâng cao có tên biến mờ (`DimSysvar`). Test 2710, build 2021 + 2025. CHƯA thử trong AutoCAD: F 1977–1978
(+ F 1963–1976 của các PR trước).

**(19/12, lượt 7 — PR #144 đã gộp): MỤC KIỂU DIM TRONG ⚙ TIÊU CHUẨN** (nhánh `claude/kieu-dim`, nền main 19831ce = 0.5.7; spec `settings/dim-style.md`, demo 4 lượt đã duyệt
https://claude.ai/artifact/MtnchkNbumBxdMF497eV2j). Người dùng: hút một dim làm mẫu (lưu thư mục TP Arch), Áp chuẩn tạo kiểu cho các tỷ lệ thông dụng (thêm / bớt), thay M-Dim cho
mọi dim tool vẽ, khối riêng dưới Tỷ lệ & chữ, gióng cố định luôn bật, Áp chuẩn ghi đè kiểu trùng tên, thiết lập thường dùng + ▸ Nâng cao, "Áp dim chọn" (đổi ô → icon áp → quét dim,
ô tự về như chuẩn). Core `DimStyleRules` / `DimRows` / `DimSampleLibrary` (+ test), Cad `DimStyles.Write / Read / ApplyOverrides`, `DrawingSettingsStore.ApplyDimStyles`, module Settings
`DimStyleViewModel` + `DimStyleCommands` (`TPA_DIM_SAMPLE_PICK`, `TPA_DIM_APPLY`). Test 2696, build 2021 + 2025. CHƯA thử trong AutoCAD: F 1970–1976.
Hai câu người dùng không trả lời — làm theo đề xuất, đã báo: tên kiểu theo ô "Tên kiểu" (M-Dim); Áp chuẩn giữ thiết lập riêng trên dim. PR #143 (hốc lệch tường, F 1966–1969) đã gộp, chờ thử.

**(19/12, lượt 6 — PR #143 đã gộp): HỐC TƯỜNG BÁM MẶT VỮA** (nhánh `claude/hoc-lech-tuong`, nền main 19831ce = 0.5.7; PR #142 hatch chưa gộp — F 1963–1965 thuộc PR đó). Người dùng
(ảnh hốc 600 × 2800 xuyên "tường 100", polyline hốc lệch vào trong so với nét tường): "hốc tường tool tạo ra lệch với tường". Gốc: tường TP-Arch có vữa — hốc rê / gắn theo MẶT LÕI.
Sửa (spec `walls/niche.md` "lượt 7"): Core `NicheRules.FaceOffset / FinishedThickness / FinishedFaces / ShiftMouth`, gắn theo mặt hoàn thiện, xuyên theo bề dày cả vữa; hốc cũ ở mặt
lõi → `WallNicheHost.Realigned` → `WallRenderer.RealignNiches` ghi lại polyline. Test 2658, build Walls 2021 + 2025, Project 2025. CHƯA thử trong AutoCAD: F 1966–1969.

**(19/12, lượt 8 — PR #145 đã gộp): GIẢM PHÚT GITHUB ACTIONS** (nhánh `claude/giam-phut-actions`). Từ 14:03 mọi workflow bị từ chối: "recent account payments have failed or your spending
limit needs to be increased" — repo riêng tư, gói Free, chưa gắn thanh toán → hết phút miễn phí của tháng. Mỗi lần đẩy lên PR tốn ≈ 2 (ci push) + 2 (ci PR) + 5 × 2 (release Windows)
phút. Sửa: ci push chỉ cho main; PR chỉ sửa docs / *.md không chạy ci lẫn release; concurrency hủy lần chạy cũ của cùng PR; release PR bỏ Test Core (ci Linux đã chạy); cache NuGet.
Chưa đo được (Actions đang bị chặn) — chạy lại khi có phút. PR #143, #144 đã gỡ xung đột với main, chờ phút để chạy kiểm tra.

**(19/12, lượt 5 — PR #142 đã gộp): LƯU CHÉP MẪU HATCH VÀO THƯ VIỆN TP ARCH** (nhánh `claude/hatch-chep-khi-luu`, nền main 19831ce = 0.5.7; spec `settings/harvest.md`). Người dùng
(ảnh: hút hatch YQ13_600_300, ô vẫn "chưa cài"): "những thư viện hatch chưa có sẽ được tool tự sao chép đưa vào bộ thư viện của TP Arch khi được bấm lưu để máy khác vẫn có thể sử dụng được".
Gốc lỗi lượt 1: chỉ dựng mẫu từ hatch kiểu Custom — hatch đối tác kiểu PreDefined (mẫu chép thêm vào acadiso.pat máy họ) bị bỏ. Sửa: Cad `HatchPatternCatalog.FromHatch` (mọi
kiểu trừ U) / `FindInDrawing` / `InUserFolder`; hút → `StandardsPick.AddPendingPattern` (ô vẽ được hình, icon Lưu sáng); `SettingsCommands.CopyHatchPatterns` lúc Lưu chép mẫu
không phải AutoCAD gốc (Core `StockHatchPatterns`) chưa có .pat trong thư viện — nguồn: chờ → máy → bản vẽ. Test 2660, build 2021 + 2025. CHƯA thử trong AutoCAD: F 1960, 1963–1965.

**(19/12, lượt 4): ICON LƯU CHỈ SÁNG KHI CÓ THAY ĐỔI THẬT** (nhánh `claude/luu-chi-khi-doi`, nền main 8f7bd3a — PR #140 đã gộp). Người dùng (ảnh icon Lưu sáng):
"nếu chưa có sự thay đổi thì không sáng, vd: bấm vào tạo ô vật liệu, nhưng người dùng đã xóa bỏ rồi … mà nút vẫn sáng". Gốc: `SettingsViewModel.MarkDirty` đặt `IsDirty = true`
ở MỌI lần đổi. Sửa: Core `SettingsStorage.Snapshot` (JSON) — lúc nạp ghi dấu bộ đã lưu, mỗi lần đổi so `BuildSettings()` với dấu → khác mới sáng. Test 2652, build 2021 + 2025.
CHƯA thử trong AutoCAD: F 1962.

**(19/12, lượt 3): HÚT ĐỂ THÊM Ô LAYER / VẬT LIỆU** (nhánh `claude/hut-them-nut`, nền main 4311623 = 0.5.6; spec `settings/harvest.md`). Người dùng (ảnh icon hút cạnh
LAYER / VẬT LIỆU): "điều chỉnh chức năng này dùng để hút trên bản vẽ để thêm nhanh nút layer / vật liệu" → demo duyệt → "chờ bấm Lưu, và thư viện vd: hatch sẽ lưu vào thư mục
TP Arch chung". Làm: `TPA_LAYER_PICK` / `TPA_MATERIAL_PICK` bấm liên tiếp (Enter = xong), đọc kiểu layer / thông số hatch → tab thêm ô chưa có vào bản nháp (Core
`StandardsHarvest`); mẫu Custom chưa có trên máy → Core `PatWriter` dựng .pat từ nét hatch, ghi vào TP Arch › Thư viện › Hatch lúc hút. Test 2639, build 2021 + 2025.
CHƯA thử trong AutoCAD: F 1957–1961. PR #139 (Số lẻ / LUPREC, F 1952–1956) đã gộp, chờ thử.

**(19/12, lượt 2): SỐ LẺ ĐƠN VỊ TRONG ⚙ TIÊU CHUẨN** (nhánh `claude/do-chinh-xac-don-vi`, nền main 4311623 = 0.5.6; spec `settings/drawing-units.md`, demo đã duyệt
https://claude.ai/artifact/RqXw6duhw3nxqkhKwSxvk2). Người dùng: dòng thiết lập UNITS › Precision dưới Tỷ lệ & chữ, nút gạt bật = theo tool, tắt = không theo, nhớ lần lưu trước.
Hỏi "khi nào đặt" → người dùng chỉ "duyệt" demo → làm theo đề xuất (mở / tạo bản vẽ + Lưu / Áp chuẩn; mặc định TẮT). Core `UnitsSettings` / `UnitRules` (+7 test), `ProjectSettings.Units`,
module Settings `UnitsFollower` + `ApplyUnits`, style `Tpa.Switch`. Test 2639, build 2021 + 2025. CHƯA thử trong AutoCAD: F 1952–1956 (rủi ro: khóa + ghi `Database.Luprec` lúc rảnh sau mở file).

**(19/12, lượt 1 — đã phát hành 0.5.6): PALETTE GIỮ CỠ KHI VÀO / RA BEDIT, REFEDIT** (nhánh `claude/giu-co-palette`, nền main d8f3a50 = 0.5.5). Người dùng (3 ảnh: palette dock phải đã kéo hẹp → vào
vùng làm việc block / xref thì bị đẩy xuống dưới bảng Block Authoring + nới rộng → thoát ra vẫn to): "tool luôn giữ đúng kích thước và vị trí mà người dùng đã chỉnh trước đó".
Gốc lỗi: `PaletteHost.OnSizeChanged` coi MỌI đổi cỡ là người dùng kéo → AutoCAD nới cột dock lúc BEDIT thì bề rộng to bị GHI vào ui.json, thoát ra không có gì đặt lại.
Sửa: Core `PaletteResizeGuard` (giữ chuột = người dùng; không giữ chuột mà có lệnh / ≤ 2,5 s sau đổi BLOCKEDITOR · REFEDITNAME · WSCURRENT = AutoCAD → không ghi); Host nghe
`SystemVariableChanged` (chỉ ghi nhớ + hẹn 300 ms) rồi `RestoreSize` về cỡ đã nhớ (tối đa 3 lần mỗi đợt). Test 2628, build 2021 + 2025. CHƯA thử trong AutoCAD: F 1948–1951
(rủi ro: lúc BEDIT palette đang chung cột, đặt lại bề rộng phải thả nổi rồi dock lại → có thể tách thành cột riêng; ui.json máy người dùng đã lỡ ghi bề rộng to → kéo lại một lần).

**(18/12, lượt 8): HỐC TRONG XREF LÊN TRIỂN KHAI** (cùng nhánh `claude/bo-sang-xanh-gan`, PR #137). Người dùng: "hốc tường vẫn chưa thấy xuất hiện trong mặt cắt triển khai".
Gốc lỗi (đọc bản sao file KIMTON bằng accoreconsole): 8 hốc nằm TRONG file xref `KIMTON_MB_TANG 3.dwg` (tường TP-Arch), bộ triển khai ở file tổng chỉ đọc hốc của chính file tổng.
Sửa: `XrefModels` đọc polyline hốc của xref (`NicheEntities.Outlines`), dời đỉnh theo bản chèn → `XrefModel.Niches` (mã + hậu tố bản chèn); `RoomDeployRenderer.ReadNiches` + `SectionRenderer`
(gắn vào BẢN CHÉP tường xref) dùng thêm hốc xref. CHƯA thử trong AutoCAD: F 1946–1947. Còn: hốc trong block nhóm tầng có bản chèn dời khỏi gốc chưa tính phép dời.

**(18/12, lượt 7): BỎ SÁNG XANH KHI GÁN** (nhánh `claude/bo-sang-xanh-gan`, nền main 7cd5f8a — PR #136 hốc tường đã gộp). Người dùng (ảnh ô A_Seen viền xanh sau khi gán):
"bỏ cái hiệu ứng xanh khi gán đi". Gỡ hẳn: lớp `Flash` trong `LayerCard`, `Flash` / `Blink()` của ô layer / vật liệu, sự kiện `StandardsPick.LayerAssigned` / `MaterialAssigned`,
`Motion.FlashWhen` / `Motion.Flash`. Gán xong chỉ còn thông báo nhỏ. Spec design-system mục 9 + F 1914–1916 sửa theo. Build 2021 + 2025, test 2614. CHƯA thử trong AutoCAD (F 1914–1915).


**(18/12, lượt 6): HỐC TƯỜNG = POLYLINE THƯỜNG + làm hết các lượt sau** (nhánh `claude/hoc-tuong-spec`, PR #136; spec `walls/niche.md` mục "lượt 6",
ADR-0032 viết lại). Người dùng thử bản block (hốc lòi ra ~20 mm): "hốc tường tool vẽ ra là nét polyline thường, không phải là block … làm hết các lượt sau trong 1 lần … chưa cần
thống kê khối lượng, hatch gỗ mặt cắt tôi tự sửa"; tường nét CAD: "cắt nét mặt tường, nhưng tool tự trim hatch tường luôn". Làm: Cad `NicheEntities` đọc polyline hốc + dấu XData
`TPA_HOC` (`NicheMark`); module Tường `NicheWriter` (ghi polyline, tìm chỗ gắn: tường TP-Arch → `WallRenderer` gắn hốc lúc tính nên tường tự khoét; nét CAD → cắt nét mặt tường
+ nét cắt dấu `TPA_HOC_CAT` + vòng khoét hatch; nét xref / block → wipeout vừa khít; dời / xóa → trả lại như cũ), `TPA_NICHE_SYNC_AUTO` (EditSync sau MOVE / COPY / ERASE / grip),
jig dim tạm hai bên + Tab (`KeyHook.ForNiche`, `DimInputBox`), bắt mặt trong xref / block, gõ tắt HT (`ShortcutSet` v10); Dự án: `RoomDeployWatcher` đánh dấu khi polyline hốc
đổi, `SectionRenderer` gắn hốc cho mặt cắt / mặt đứng công trình (`FromWallWithNiches`). Bỏ `NicheBlocks`, `TPA_HOC_` khỏi `ToolBlockNames`. Test 2614, build 2021 + 2025.
**CHƯA thử trong AutoCAD**: F 1922–1945 (rủi ro: tách / nối nét PLINE kín, hatch liên kết, hốc trong block nhóm tầng). **Việc tiếp theo**: chờ ảnh thử; còn khối lượng (để sau).

(Lượt 5 — bản block, đã thay:) HỐC TƯỜNG — ĐÃ CODE LƯỢT ĐẦU (cùng nhánh `claude/hoc-tuong-spec`, PR #136; spec `walls/niche.md` mục "Bản đã code").
Người dùng: "mắt cắt qua hốc phải có polyline kín nét thấy của mặt bên của hốc, sau code 1 lượt cho xong luôn". Làm: Core `WallNiche` / `NicheRules` (hình, đặt, gắn tường,
chuỗi nét, tên block, thuộc tính), `Wall.Niches` CHỈ trong bộ nhớ (gắn lúc dựng hình triển khai), `WallGeometry` khoét mép / hatch / vữa, `RoomDeployLayout` mặt cắt lõm + mặt bên
polyline kín nét thấy + lanh tô / đà, mặt đứng khung hốc (`RoomOpening.Niche`), mặt bằng nền đối tác có vùng che (`RoomViewDrawing.Masks`); Cad `NicheEntities`; module Tường
`TPA_NICHE_ADD` (jig bám mặt tường tool + mọi LINE / PLINE, K panel / F lật / V khung / N từ nét), `TPA_NICHE_EDIT` + mini panel hốc; nút "Hốc tường" + `Tpa.Icon.Niche`.
Test 2604 (23 test hốc), build 2021 + 2025. **CHƯA thử trong AutoCAD**: F 1922–1933 (rủi ro: khung wipeout khi WIPEOUTFRAME = 1, jig trên bản vẽ nhiều nét, nhập số trên panel lúc
đang rê). **Việc tiếp theo**: chờ ảnh thử; còn dim tạm + Tab, gõ tắt HT, khối lượng, mặt cắt công trình, bắt mặt tường trong xref / block lồng.

**(18/12, lượt 4): KẾ HOẠCH HỐC TƯỜNG — CHỈ SPEC, CHƯA CODE** (nhánh `claude/hoc-tuong-spec`, nền main 3360d51 = 0.5.4; spec `walls/niche.md`, plan chặng HT).
Người dùng (ảnh mặt bằng WC, 2 hốc nét tím trong tường nét CAD): "nút vẽ hốc tường … cạnh nút vẽ tường, lấy chức năng như vẽ cửa … trên mặt cắt sẽ có dầm lanh tô, bấm vào nét
hốc … chỉnh được bậu, cao, rộng, đỉnh hốc … vẽ một cách tự do nhất". Hỏi 7 câu, chốt: đặt như cửa + phím V vẽ khung 2 điểm; mặt bằng LUÔN nét liền (khoét tường); sâu ≥ dày =
xuyên (vẫn là hốc); lanh tô trên có / dưới không; (lượt 2 sau demo) kích thước gom MỘT minitab (lần đầu, đổi = phím K), N Từ nét cho hốc hình bất kỳ, hốc = polyline kín nét thấy + mép tường cắt, hốc xuyên mất nét tường mặt kia; lượt đầu làm CẢ tường tool lẫn nét CAD / nền đối tác; kệ / LED trong hốc để sau.
(Lượt 5 đổi cách lưu: mọi hốc là block riêng, không thêm trường vào `WallOpening`.) PR #135 (số ô một hàng) đã gộp, có trong 0.5.4.

**(18/12, lượt 3): GIAO DIỆN KIỂU D CHO MỌI TAB** (PR #134 đã gộp, nhánh `claude/giao-dien-kieu-d`; lượt 2 "số ô một hàng" ở nhánh `claude/so-o-mot-hang`, nền main 189bbac; spec `ui/design-system.md` mục 9, demo đã duyệt
`docs/reference/kieu-d/`). Người dùng xem 4 demo A–D: chọn D (tên nhóm cột trái, nút icon trên / chữ dưới xếp ngang), hàng Sửa theo A (chỉ icon, chú thích "Tên · gõ tắt"), icon
trung tính — cam chỉ khi rê chuột / lệnh đang chạy, giữ ▾ thu mở, áp cho mọi tab; ô layer: "đang vẽ" nền cam nhạt + vạch cam, "vừa gán" sáng xanh rồi mờ; ô vật liệu chữ mờ tên
mẫu hatch, KHÔNG hiện mã / số đối tượng đang chọn; "làm hết toàn bộ 1 lần". Làm: Dark.xaml `Tpa.Section` / `Tpa.Section.Row` / `Tpa.GroupToggle`, `Tpa.CommandTile` mới; `CommandBar`
dựng hàng D (Sửa = `Compact`, khóa nhớ mới `palette.group.draw.edit.d.open` để Sửa mở lần đầu); tab Trục & Cos / Dự án / Xuất bản / Đối tác chuyển sang Section.Row; ⚙ ô layer 3 cột +
`Motion.FlashWhen` (tắt theo Windows) + sự kiện `StandardsPick.LayerAssigned` / `MaterialAssigned`. Lượt 2 (người dùng xem ảnh palette thật: "bấm vào ô số lượng layer, vật liệu … chọn bố cục 2, 3, 4, 5 nút"): số lượng trên đầu khối Layer / Vật liệu = nút mở bảng nhỏ chọn số ô một hàng (`MenuWindow` + `ColumnsMenu`, Core `TileColumns`, nhớ `settings.*.columns`), ô vật liệu đổi kiểu theo số (F 1918–1921). Test 2581, build 2021 + 2025, ảnh dựng ngoài AutoCAD đã soát (tab Vẽ, Thống kê,
Triển khai, ⚙). **CHƯA thử trong AutoCAD**: F 1908–1921. Chờ người dùng: tên thật của mẫu hatch "Gỗ mặt cắt 2" (hiện chữ rác "Ã¾²Â2" — chưa rõ gốc). Lưu ý: tên nhóm giờ chữ MỜ (thay chữ trắng 15/12 lượt 6), `Tpa.Section` đổi nên mini panel Thiết lập bộ / bảng Ô cửa /
trang Home cũng đổi tiêu đề khối theo (F 1917).

**(18/12, lượt 2): ĐỘ GIÃN NÉT THEO Ô CHO NÉT NGƯỜI DÙNG** (nhánh `claude/gian-net-theo-o`, nền main 718dfab; spec `settings/system-layers.md` mục "Độ giãn nét —
theo ô"). Người dùng (ảnh ô A_Hidden Line ×5 mà Properties Linetype scale 1): "đồng bộ thông số trên nút đúng với thực tế"; hỏi 1 câu → "chọn vào nét, hoặc chọn nút layer đó vẽ
mới thì thông số phải theo nút". Làm: `TPA_LAYER_ASSIGN` đặt Linetype scale nét người dùng = hệ số ô (nét tool giữ phần tự tính; hai layer đều ×1 → giữ); CELTSCALE theo ô của
layer hiện hành (Core `LinetypeFollow.Next`, module `Services/LinetypeFollower.Sync` trong sự kiện CLAYER + `TPA_LAYER_CURRENT`), trả về số người dùng khi sang layer ×1; gõ số mới
trên ô hiện hành → gửi `TPA_LAYER_CURRENT`. Test 2571, build 2021 + 2025. **CHƯA thử trong AutoCAD**: F 1903–1907 (rủi ro chính: đặt CELTSCALE ngay trong sự kiện CLAYER khi đổi
bằng hộp layer AutoCAD — không được thì chỉ ghi log; cần xem Ctrl+Z sau đổi hộp layer).

**(18/12): HÌNH HATCH Ô VẬT LIỆU THEO MÀU** (PR #132 đã gộp; nhánh `claude/mau-o-vat-lieu`, nền main e3fe5b0 = 0.5.2; spec `settings/material-tiles.md` mục "Sửa 18/12").
Người dùng (ảnh tab ⚙ Tiêu chuẩn bản 0.5.1): "bỏ không gian thừa này" — đã bỏ ở 0.5.2 (lượt 5), không sửa thêm; "mặc định theo by layer, người dùng chỉnh màu thì theo màu" →
hình hatch trên ô vật liệu + ô Mẫu hatch trong menu vẽ bằng `SwatchColor` (ByLayer → màu layer hatch sẽ vào; màu riêng → màu đó) qua `Views/MaterialHatchConverter`,
`HatchPreviewCache.GetBrush(name, ink)`; đổi màu ô layer → `RefreshMaterialLayers`. Test 2562, build 2021 + 2025, ảnh dựng ngoài AutoCAD đã soát (ô màu riêng đỏ, ô ByLayer xám 251,
đổi màu layer hatch 251 → 3 thì ô theo). **CHƯA thử trong AutoCAD**: F 1900–1902.

**(17/12): TƯỜNG TỪ NÉT / THEO LƯỚI THÀNH TÙY CHỌN CỦA VẼ TƯỜNG** (PR #131 đã gộp; nhánh `claude/ve-tuong-tuy-chon`, nền main d1f5f53; spec `walls/wall-draw.md` bước 1,
`ui/free-drawing.md`). Người dùng (ảnh tab Vẽ): "chuyển 2 nút này thành lựa chọn phụ dưới command lúc bấm vẽ tường". Làm: bỏ 2 nút `TPA_WALL_FROMCURVE` / `TPA_WALL_ASSIGN`
khỏi `CommandPlacements.Buttons` (→ `Elsewhere`); lượt "Điểm đầu tường" có `[N Từ nét/L Theo lưới]` → gọi thẳng `FromCurve()` / `AssignToPlan()` sau khi thoát phần vẽ (một
lệnh). Tên lệnh, gõ tắt, ribbon giữ. Test 2529, build 2021 + 2025. **CHƯA thử trong AutoCAD**: F 1896–1899. PR #130 (độ giãn nét layer, F 1892–1895) đã gộp.

**(17/12, lượt 8): ĐỘ GIÃN NÉT CỦA LAYER** (PR #130 đã gộp; nhánh `claude/gian-net-layer`, nền main d1f5f53; spec `settings/system-layers.md` mục "Độ giãn nét"). Người dùng (ảnh menu
ô A_Hidden Line): "thêm phần điền độ giãn nét — linetype scale". Layer AutoCAD không có độ giãn nét → hỏi 1 câu, người dùng chọn **Hệ số nhân**: ô Độ giãn nét [×] dưới Kiểu nét;
nét tool vẽ trên layer = độ giãn tool tự tính theo tỷ lệ × hệ số; hệ số vào bản vẽ khi tạo layer / Áp chuẩn (XData `TPA_LTF` của layer); Áp chuẩn đổi hệ số → nét tool đã vẽ
(XData TPA… hoặc trong block tool) đổi theo, nét người dùng tự vẽ giữ. Core `LayerDefinition.LinetypeScale` (JSON `ltScale`), `LayerStyles.LinetypeFactor` / `RescaleLinetype`,
`TileFieldInput.TryLinetypeFactor`; Cad `LayerLinetypeScales` (hook trong `AppendTo` / `AppendToCurrentSpace`, 11 chỗ tự đặt độ giãn đổi sang `Set`). Test 2561, build 2021 + 2025,
harness: gõ 0,5 → 0.5, gõ 0 → giữ, ảnh đã soát. **CHƯA thử trong AutoCAD**: F 1892–1895 (rủi ro: nét tool nào không mang XData TPA… thì Áp chuẩn không đổi — vẽ lại ⟳ là đúng).

**(17/12, lượt 7): GÕ NGAY TRONG MENU CHUỘT PHẢI + MŨI TÊN › + Ô LAYER A–Z** (PR #129 đã gộp; nhánh `claude/go-trong-menu`, nền main 111d618; spec `settings/material-tiles.md` mục
"lượt 7"). Người dùng xem ảnh thử lượt 6: "tôi muốn nhập trực tiếp trong bảng luôn được không", "lỗi giao diện" (› cắt nửa), "sắp xếp các nút theo thứ tự từ a-z". Làm: menu chuột
phải = `TPArch.UI.Controls.MenuWindow` (cửa sổ tự `Activate()` như ô đổi tên mini panel — ContextMenu không nhận phím), ô gõ Tên / Mã / Mật độ / Góc (vật liệu), Tên / Trong suốt
(layer) ngay trong menu; style `Tpa.MenuRow` / `Tpa.MenuField`; menu con › = ContextMenu mở bên phải (cuộn); Core `LayerGroups.SortByName` + `NaturalOrder` (chung với bảng cửa).
Test 2528, build 2021 + 2025; chạy thử ngoài AutoCAD (harness): Enter / Esc / rời ô / số sai / menu con / đổi tên xếp lại — đúng; ảnh đã soát.
**CHƯA thử trong AutoCAD**: F 1885–1891 (rủi ro chính: menu cửa sổ riêng có lấy được focus trong AutoCAD — cùng cách ô đổi tên mini panel đã chạy). Chờ thử F 1867–1880.

**(17/12, lượt 6): SỬA Ô NHẬP SỐ Ở MENU CHUỘT PHẢI** (PR #128 đã gộp; nhánh `claude/sua-o-nhap-menu`, nền main 4a7e4d7; spec `settings/material-tiles.md` mục "lượt 6").
Người dùng: ô nhập trong menu chuột phải (nút vật liệu) không gõ được số. Gốc: menu là cửa sổ nổi riêng — trong AutoCAD phím không vào ô (SetFocus lượt 4 không đủ). Rà mọi
tab: chỉ tab ⚙ Tiêu chuẩn có ô nhập trong menu / popup. Sửa: menu chỉ còn dòng bấm (Tên… / Mã… / Mật độ… / Góc… / Trong suốt…, giá trị chữ mờ), ô gõ hiện TRÊN ô layer /
vật liệu trong palette (như Đổi tên layer); Core `TileFieldInput` (nhận "2,5", đơn vị, kẹp). Test 2525, build 2021 + 2025, ảnh dựng từ XAML thật đã soát.
Ô gõ trên ô đã thay bằng ô gõ trong menu ở lượt 7 (F 1881–1884 bỏ).

**(17/12, lượt 5): Ô LAYER HAI TẦNG + BỎ KHOẢNG TRỐNG ĐẦU TAB + MÀU VẬT LIỆU** (PR #127 đã gộp; nhánh `claude/o-layer-2-tang`, nền main 5e78cd0 = 0.5.1; spec
`settings/material-tiles.md` mục "Sửa 17/12 lượt 5"). Người dùng xem 4 lượt demo (ảnh dựng từ giao diện thật) rồi chốt "duyet 35": ô layer 4 cột cao 26 — tên trên, nét mẫu dài
dưới; ô hiện hành nền cam mờ 35 % + viền cam, nét trên dải tối; bỏ ô mô tả / ngữ cảnh 22 px dưới tên tab (chip ngữ cảnh cạnh tên, mô tả tab → chú thích rê chuột); chuột phải
ô vật liệu thêm **Màu…** (ByLayer mặc định, hộp màu AutoCAD có ByLayer / ByBlock) → `MaterialDefinition.Color` (JSON `color` chỉ ghi khi khác ByLayer), HPCOLOR tạm trong
`TPA_MATERIAL_HATCH` (`HatchLayerRestore` trả nhiều biến; chỉ đổi khi cần — Core `MaterialColors`), `hatch.ColorIndex` trong `TPA_MATERIAL_ASSIGN`. Test 2498, build 2021 + 2025.
**CHƯA thử trong AutoCAD**: F 1874–1880 (rủi ro chính: AutoCAD nhận HPCOLOR "BYLAYER" / số và trả lại "."). PR #126 (bảng cửa tự xếp) đã gộp, vẫn chờ thử F 1867–1873.

**(17/12): BẢNG CỬA TỰ XẾP CỬA / TỜ + NÉT SÀN CÂN + DỜI TAY VẪN TỰ THEO** (PR #126 đã gộp; nhánh `claude/bang-cua-tu-xep`, nền main 5e78cd0 = 0.5.1; spec
`project/door-board.md` câu B10–B11). Ảnh người dùng: cửa trượt ~4 m / cửa xếp ~4,8 m đè sang cột bên, mặt bằng thừa chỗ; xem demo 2 lượt rồi duyệt ("dời mặt đứng lên chút"); thêm:
"move sắp xếp lại tự do, thì đổi nội dung cấu tạo cửa thì chưa thấy cập nhật vào bảng". Làm: Core `DoorBoardRules.Pack` / `NeedWidth` / `Levels` / `PlanSwing` (cột rộng theo cửa, 1–3 cửa /
tờ, giãn kín; nét sàn: vùng mặt bằng vừa đủ + vùng mặt đứng theo cửa cao nhất, dư chia đôi, làm tròn 5 mm giấy), `DoorBoardItem.At` / `Offset` (JSON tùy chọn); Cad `DoorBoardService`
`UserMove` → mục chỉ bị DỜI thì vẽ nội dung mới ở chỗ dời (gốc lỗi: mọi mục lệch chỗ bị coi là sửa tay nên giữ nội dung cũ). Test 2496, build 2021 + 2025; hình dựng từ Core thật khớp
demo. **CHƯA thử trong AutoCAD**: F 1867–1873 (nhất là 1870–1871 dời tay rồi đổi cấu tạo).

**(17/12, lượt 4): Ô VẬT LIỆU 2 CỘT + CHỈNH NHANH TRONG MENU CHUỘT PHẢI** (PR #125 đã gộp, phát hành 0.5.1; nhánh `claude/chinh-nhanh-menu`, nền main ec16f24 = 0.5.0; spec
`settings/system-layers.md` + `material-tiles.md` mục "Sửa 17/12 lượt 4"). Người dùng xem 3 lượt demo rồi duyệt: ô vật liệu 2 cột cao 30 (tên + mẫu hatch chữ nhỏ), không bảng sửa
riêng — chuột phải ô vật liệu: Tên / Mã / Mẫu hatch… / Mật độ / Góc / Layer ▸ / Nhân bản / Xóa (ô nhập ngay trong dòng); ô layer thêm Kiểu nét ▸ / Độ dày ▸ / Trong suốt.
`LayerDefinition.StyleSet` → Áp chuẩn đặt cả Continuous / Mặc định / 0 % cho layer đã chỉnh ở tab. CHƯA thử trong AutoCAD: F 1861–1866 (gõ phím trong menu là rủi ro chính).

**(17/12, lượt 3): Ô VẬT LIỆU — BẤM = HATCH AUTOCAD, CHUỘT PHẢI = SỬA** (nhánh `claude/o-vat-lieu`, nền main 967b1b3 = 0.4.8; spec `settings/material-tiles.md`).
Người dùng: "khi bấm vào nút sẽ bật chức năng hatch mặc định của cad, vật liệu chưa gán layer mặc định là layer trong hplayer, các chức năng chỉnh chuyên sâu … chuột phải, chỉnh kích
thước nút … demo vật liệu lớn hơn, cho tôi xem trước"; xem ảnh dựng từ giao diện thật (A / B / B2 / B3) → **B2**: 2 cột, ô cao 44, hình 52 rộng + tên + chữ mờ mẫu; đang chọn hatch →
đổi hatch đã chọn; menu 5 mục Sửa · Mẫu hatch · Layer ▸ · Nhân bản · Xóa. Làm: Core `MaterialDefinition.LayerId` (rỗng không ghi — dấu bộ cũ không đổi), `MaterialRules`
(`CopyName`, `Copy`), `LayerGroups.Find`; lệnh `TPA_MATERIAL_HATCH` (HPNAME / HPSCALE / HPANG rồi `_.HATCH`; layer riêng → HPLAYER tạm, `Services/HatchLayerRestore` trả lại khi
HATCH xong / hủy); `TPA_MATERIAL_ASSIGN` đưa hatch vào layer riêng; `Tpa.MenuItem` có menu con. Test 2477, build 2021 + 2025; ảnh tab + menu dựng ngoài AutoCAD đã soát.
**CHƯA thử trong AutoCAD**: F 1849–1854 (nhất là HATCH nhận HPNAME mẫu riêng của công ty, Ctrl+Z sau hatch, HPLAYER trả lại).
**Lượt 2** (PR #123 đã gộp + phát hành 0.4.9 với lượt 1; lượt 2 ở nhánh `claude/o-layer-icon`, nền main 57f7d58 — người dùng ghi chú trên ảnh tab, xem trước rồi chốt): ô layer 4 cột, bỏ 2 ô Dim / Hatch → chữ cam D / H trên ô (bỏ nét cam), bỏ khung sửa layer →
chuột phải Đổi tên (gõ trên ô) · Màu · Làm layer dim / hatch (bấm lại = bỏ), icon Áp chuẩn = mũi tên xuống khay, Hút = ống hút thanh, ô vật liệu cao 38 (`GridCard` có Padding). F 1855–1858;
F 1844–1846 viết lại. Thêm (người dùng: "khi chỉnh kích thước tab của tool thì phải nhớ lại"): palette nhớ cỡ — ui.json `paletteDockedWidth` / `paletteWidth` × `paletteHeight`
(Core `PaletteSizeMemory`, Host `PaletteHost.RestoreSize` / `SizeChanged` gom 400 ms); F 1859–1860, CHƯA kiểm trong AutoCAD (nhất là đặt bề rộng lúc đang dock).

**(17/12, lượt 2): LAYER HỆ THỐNG + Ô LAYER GỘP + LAYER DIM / HATCH** (PR #122 đã gộp, phát hành 0.4.8; spec `settings/system-layers.md`).
Người dùng: "tách riêng 1 hệ … layer hệ thống, thu gọn/mở ra được nhớ … áp chuẩn chỉ đưa hệ layer thường vào bản vẽ, khi chỉ bấm vào các nút layer thì thành layer hiện hành, chọn đối
tượng trước mới bấm thì gán"; hỏi 2 câu + làm rõ → 6 layer hệ thống (Wall_Center, Len, Phào, 3 layer trần), chuột phải MỌI ô thường → Làm layer dim / hatch (DIMLAYER / HPLAYER), 2 ô cuối
hiện layer dim / hatch, layer trùng tên gom một ô ghi đủ tên, `A_illustrator` chữ i thường, Áp chuẩn cập nhật layer hệ thống đã có (không tạo). Làm: Core `LayerIds.SystemIds`,
`LayerGroups`, `ProjectSettings.DimLayer / HatchLayer` (null = mặc định, không đổi dấu bộ cũ), `FixOldDefaultLayerNames`; lệnh `TPA_LAYER_CURRENT`, `TPA_LAYER_ROUTE`; Áp chuẩn
bỏ layer hệ thống chưa có + đặt DIMLAYER / HPLAYER + đổi chữ hoa / thường tên layer; tab ô gộp, ô hiện hành sáng cam (nghe CLAYER), nhóm LAYER HỆ THỐNG, menu `Tpa.ContextMenu`.
Test 2472, build 2021 + 2025; ảnh tab dựng ngoài AutoCAD (tối + sáng) đã soát. **CHƯA thử trong AutoCAD** (AutoCAD người dùng đang mở, thư mục TP Arch trên Google Drive —
AutoCAD thử sẽ ghi vào đó): F 1839–1848.

**(17/12): TAB ⚙ TIÊU CHUẨN — 2 NÚT ÁP CHUẨN · BỘ CHUẨN** (nhánh `claude/tieu-chuan-ap-ban-ve`, nền main a060cf9 = sau PR #120; spec `settings/tp-arch-folder.md`
mục "Sửa 17/12", ADR-0031 bổ sung). Người dùng: "gom chức năng nạp, tiêu chuẩn gốc, tiêu chuẩn khác, lưu vào cùng 1 nút … bên cạnh thêm 1 nút áp bộ chuẩn vào bản vẽ"; chốt:
bản vẽ CHỈ đổi khi bấm Áp chuẩn (bỏ tự đồng bộ `TPA_SETTINGS_SYNC` + `StandardsSyncWatcher`), Áp chuẩn chỉ áp bộ ĐÃ LƯU, còn sửa chưa lưu thì thẻ hỏi Lưu và áp / Áp bản cũ /
Hủy, nút gộp mở thẻ ngay trên tab, tên 2 chữ "Áp chuẩn" · "Bộ chuẩn". Làm: lệnh mới `TPA_SETTINGS_APPLY` (dấu bản vẽ khác → ⟳ vẽ lại; trùng → chỉ layer / chữ dim), Lưu / Nạp chỉ
ghi file, `ApplyAfterSave` cho "Lưu và áp", icon `Tpa.Icon.Stamp`, ribbon "Áp chuẩn". Test 2452, build 2021 + 2025. **CHƯA thử trong AutoCAD**: F 1826–1838 (1830–1835 viết lại).

**(16/12): THƯ MỤC TP ARCH + TAB THIẾT LẬP + BỘ TIÊU CHUẨN CHUNG** (nhánh `claude/thu-muc-tp-arch`, nền main 4d32124; spec `settings/tp-arch-folder.md`, ADR-0031).
Người dùng: "đổi tên nút bánh răng thành tên Thiết lập … đường dẫn chỉ cần chỉ tới tên folder thư mục tổng của TP Arch … lưu trên google drive hoặc copy qua máy khác … bấm
icon lưu thì thông tin tab tiêu chuẩn lưu vào thư mục … thêm nút load"; hỏi 9 câu → thư mục `Documents\TP Arch` (Thư viện / Tiêu chuẩn / Mẫu / Thiết lập, tên có dấu), chép
(không xóa) dữ liệu cũ, thư mục trống thì hỏi chép, MỘT bộ tiêu chuẩn chung cho mọi bản vẽ (không đọc `TPA_SETTINGS` trong bản vẽ nữa), 💾 ghi đè bộ đang dùng, 📂 thẻ danh
sách bộ (dùng / lưu mới / đổi tên / xóa), bản vẽ khác theo bộ ở lần đầu tool vẽ trong đó, mọi thiết lập cá nhân theo thư mục. Làm: Core `TpaFolder` / `TpaFolderLayout` /
`StandardsLibrary`; `SettingsService` đọc bộ chung (đệm, kiểm ngày sửa ≤ 2 s / lần); `DrawingSettingsStore` dấu `TPA_STANDARDS_STAMP`; lệnh `TPA_SETTINGS_LOAD` /
`TPA_SETTINGS_SYNC` (bỏ `TPA_SETTINGS_RESET` — Gốc nạp vào nháp); `StandardsSyncWatcher` (chỉ sau lệnh TP-Arch đã đổi bản vẽ, `EditSync.SendFollowUp`); tab Thiết lập
(Host `HomeView`): Thư mục trên, Phiên bản dưới; `SymbolTables.EnsureLayer` chỉ mở ghi layer khác thật; template / gói có nhóm ⚙ ghi vào bộ chung. Test xanh, build 2021 + 2025.
**CHƯA thử trong AutoCAD** (AutoCAD của người dùng đang mở; chạy thử sẽ chép dữ liệu thật sang `Documents`): F 1826–1838. Lần đầu mở bản này tool CHÉP dữ liệu AppData sang
`Documents\TP Arch`, bản cũ trong AppData giữ nguyên. Còn: Ctrl+Z sau Lưu / Nạp chỉ lùi bản vẽ; theme / chỗ palette theo thư mục mới sau khi mở lại AutoCAD; chép chưa có tiến
trình; gói chia sẻ dự án vẫn mang `TPA_SETTINGS` (thừa).

**(16/12): MẶT CẮT / TRIỂN KHAI CHUẨN ĐÚNG — SAI SỐ 4 MM, KHÓA THEO NỘI DUNG, NHƯỜNG DIM NGƯỜI DÙNG** (nhánh `claude/mat-cat-chuan`, nền main ced0ae5 = 0.4.6;
spec `project/deploy-precision.md`, ADR-0030). Người dùng: "fix tool xử lí triệt để vấn đề tạo các mặt cắt … sai số dưới 3–4 mm coi như nét trùng … tường 200 chứ không phải
199 … tool cứ vẽ đúng phần của mình … gộp dim thủ công thì tool ngầm nhớ không dim lại"; chốt P1 4 mm, P2 số tròn, P3 giữ mặt thẳng hàng, P4 chuẩn hóa lại, P5 A–D ("Không
tự dim" nét người dùng). Làm: Core `DeployItemKeys` (khóa nội dung, sổ `itemKeys` / `removedKeys`), `Tolerance.Draft` dùng ở `SectionModel.Merge`, `RemoveDuplicateLines`,
`MergeCollinear`, mốc dim, trục trích đoạn, `LineSnap`; `WallTrace.KeptFaceCenter`, `LineSnap.Round` (bội 10 lệch ≤ 3 / bội 5), `XrefDoors` mép khít đầu tường, cửa mặt cắt theo bề
dày tường (`DoorSamples.Fit(sectionDepth)`); `DeployDimCover` + Module `DeployItemBook` (bỏ sửa tay lỗi thời, nhớ xóa, dọn bản trùng, nhường dim người dùng); `WallTidy` + bấm lại
`TPA_XREF_WALLS` = "Chuẩn hóa lại". Test 2412, build 2021 + 2025. AI thử AutoCAD 2021 riêng trên bản chép T3 (13 bộ): hết dim trùng ở hành lang / WC / mặt cắt D (giữ hàng dim
người dùng tự tách), gộp dim bằng grip → dim bên cạnh không vẽ lại, xóa dim nhớ qua 2 lần đồng bộ, đồng bộ 13 bộ 3,0 s (mỗi bộ 110–470 ms); chuẩn hóa lại xref tầng 3 bản chép:
khít 1 cửa lệch, bấm lần hai không đổi gì (các tường 174 / 176,2 / 100,1 ở đó là tường vùng tự do — đúng là không đổi). **Chờ người dùng thử**: F 1813–1822.
Xung đột khi gộp với PR #116 (cùng sửa `RoomDeployRenderer`, `RoomDeployMarkupRenderer`, `WallTrace`) và tài liệu với #116 / #117 — PR gộp sau phải sửa. Còn: dời món tool rồi
nguồn đổi → giữ độ lệch (P5-D phần dời); bước Cửa chưa có "chuẩn hóa lại" riêng; đỉnh đường bao tường vùng tự do chưa nắn 4 mm.

**(15/12, phiên web, lượt 2): GIAO DIỆN KIỂU C — giai đoạn 2 (palette + mini panel + bảng mở rộng giống demo)** (cùng nhánh `claude/jolly-feynman-2xr104`, PR #115).

**(16/12): MINI PANEL TƯỜNG — soát giao diện theo ảnh người dùng** (nhánh `claude/panel-tuong`). Chữ bị cắt ("Mép phải", ô Kiểu, "Bỏ ở tường này",
số cao "320"): panel 268 → 292, cột nhãn 84 → 72 (ô 194 px); số căn phải sát "mm" như demo kiểu C; đầu panel "Tường" + dòng phụ "mã · dài" (`EditSubtitle`). Gốc số bị cắt:
`Tpa.Panel.Num` cao 26 nhưng đệm dọc 3 + viền còn 18 px < một dòng → đệm dọc 0 (sửa chung mọi mini panel). Ảnh dựng ngoài AutoCAD (WPF RenderTargetBitmap) đã soát;
chờ thử F 1823–1825.

**(16/12): BẢNG CỬA TỶ LỆ 1/50 A4** (nhánh `claude/bang-cua-ty-le`, nền main ced0ae5 = 0.4.6). Người dùng: "thêm lựa chọn tỷ lệ 1/50 đặt trong khung a4, 1/50 mặc định,
1/100 là lựa chọn dưới thanh command … chỉ giảm những thứ xung quanh, model cửa vẫn đúng kích thước". Hỏi 3 câu → A4 ngang, lề 15 mm giấy, mỗi lần mặc định 1/50 (cố ý không
nhớ), gõ T → 1/100 A3 (spec door-board câu B9). Core `DoorBoardRules` (`PaperSize`, `ToggleScale`, `Layout(…, paper)`), `DoorBoard.Paper` (JSON `paper` tùy chọn, bảng cũ → A3);
`DoorBoardJig` từ khóa T kéo lại tại chỗ. Test 2376, build 2021 + 2025. **CHƯA thử trong AutoCAD** (AutoCAD của người dùng đang mở): F 1808–1812. Còn BC2 (đổi tỷ lệ bảng đã vẽ).
Song song: PR #116 (`claude/toi-uu-toc-do`, tối ưu tốc độ, F 1800–1807) — PR nào gộp sau cần sửa xung đột CHANGELOG / HANDOFF.

**(16/12, PC): THỬ TOÀN BỘ TOOL + TỐI ƯU TỐC ĐỘ (kế hoạch A–E)** (nhánh `claude/toi-uu-toc-do`, nền main ced0ae5 = 0.4.6; nhật ký
`docs/sessions/2026-12-16-claude-toi-uu-toc-do.md`, ADR-0029). Người dùng: "test thử 1 lượt hết các chức năng … tối ưu … không giật lag" → duyệt "làm 1 lượt xong hết a-e,
file thử dùng bản sao chép riêng, nghiêm cấm làm trên file gốc". Làm: tìm bộ triển khai qua block neo (`ViewReader.RoomDeploys`), đọc mô hình MỘT lần cho mọi bộ
(`ViewRenderer.CacheModel`, `Services/ModelCache.cs`), lệnh đồng bộ xét trước bằng giao dịch chỉ đọc, Áp trần dùng chung; sửa bảng thống kê không tạo được trên bản vẽ mới,
lỗi đóng AutoCAD, eWasErased, `WallTrace` hợp vùng hỏng, dim tạm vector 0; lệnh đo `TPA_PERF`; bỏ 19 hằng lệnh chết. Đo trên BẢN SAO Kim Ton (12 bộ): xét 1060 → 223 ms, đồng
bộ không đổi 1198 → 591 ms, vẽ lại 6 bộ 3967 → 2759 ms. Test 2375, build 2021 + 2025. Chờ thử F 1800–1807 (bộ theo dõi sau lệnh + bấm chuột thật chưa thử tự động được).

**(15/12, phiên web, lượt 2): GIAO DIỆN KIỂU C — giai đoạn 2 (palette + mini panel + bảng mở rộng giống demo)** (cùng nhánh `claude/jolly-feynman-2xr104`, PR #115).
Người dùng: "điều chỉnh toàn bộ tool … giống y như đã thiết kế … làm một lượt xong hết" — demo PDF lưu ở `docs/reference/kieu-c/`; ADR-0028 mục "Giai đoạn 2", design-system mục 9.
Làm: ⚙ Tiêu chuẩn viết lại (chip tỷ lệ, chữ dim, ô layer / vật liệu 2 cột bấm = gán vùng chọn sẵn, hút; lệnh `TPA_LAYER_ASSIGN / _PICK`, `TPA_MATERIAL_ASSIGN / _PICK`; ô chèn tên);
Khung tên → tab Dự án (`ProjectInfo.Lead / Checker / Phase / Date`, khung tên thêm hàng CHỦ TRÌ | KIỂM TRA | GIAI ĐOẠN + NGÀY, template mang qua `TitleBlockSettings`); ghim lưới / cao
độ; Ký hiệu tag + Khung tên vào Chú thích, Mẫu cắt chỉ gõ lệnh; Xuất bản / Đối tác / Mẫu phòng / kịch bản / template dạng thẻ; mini panel thao tác trên đầu (`PanelHeader.Actions`), mắt
`Tpa.EyeToggle`, `FieldUnit`, khổ giấy `Tpa.SegmentList`; bảng giữa màn hình khung chung `Tpa.Dialog.Template`. Test 2341, build 2021 + 2025. **CHƯA thử trong AutoCAD**: F 1764–1785.
Chưa: ô "Dãn", bộ mẫu tên đầy đủ, In / PDF (mờ). Khối Ký hiệu cos (thư viện) vẫn ở Triển khai dù demo không vẽ.
**Lượt 3 (theo ảnh người dùng)**: mọi nút một tông cam (`PaletteTones.Color` = màu nhấn), không nút nổi bật sẵn — sáng cam khi lệnh đang chạy (`TileLight` + Host
`RunningCommandWatcher`); logo đo lại từ PDF; ⚙ Tiêu chuẩn chặng Bản vẽ sau Thống kê; Tỷ lệ & chữ xuống dưới Vật liệu, ô layer / vật liệu 3 cột; Bộ dữ liệu dự án + Ghi xref
thành nút thanh dọc dưới Đối tác (`ITpaHost.AddRailItem`, `Tpa.RailAction`). Chờ thử F 1786–1792.
**Lượt 4 (3 ảnh)**: chữ "TP Arch" luôn hiện cạnh logo (trigger `HasHeaderItems` từng ẩn chữ), thứ module gắn đầu khung sang phải; thẻ lưới / cao độ đã lưu vẽ như thiết kế
(`GridPreview.RenderCard`, `ElevationPreview.RenderCard`, tóm tắt Core `CardSummary`); ⚙ Tiêu chuẩn bỏ mô tả / trạng thái / gợi ý, nét mẫu layer 2 px. Chờ thử F 1793–1796.
**Lượt 5**: icon Tiêu chuẩn = chồng layer, ô đáy = bánh răng, Bộ dữ liệu dự án + Ghi xref xuống đáy thanh dọc. Chờ thử F 1797.
**Lượt 6**: theme Tối bớt ám nâu (xám nghiêng lạnh, ô icon cam 10 %). Tên nhóm chữ trắng (`Tpa.Text`). Chờ thử F 1798–1799.

**(15/12, phiên web): GIAO DIỆN KIỂU C — giai đoạn 1 (diện mạo)** (nhánh `claude/jolly-feynman-2xr104`, nền main 670f135 = 0.4.5). Người dùng duyệt demo "kiểu C, mini
panel, bảng mở rộng" (ADR-0028, spec design-system mục 9): nút lệnh chữ nhật 3 cột có ô icon màu nhóm + chữ ngắn (`CommandButton.Label`), màu nhóm tab Vẽ = token Core `PaletteTones`
→ `TpaPalette.Tone`, tên nhóm màu + vạch + ▾ (`Collapse.Header`, `Tpa.Section`), Sửa cuối tab Vẽ (nhỏ 4 cột), Triển khai: Bản vẽ → Chú thích → khối → 3D, ⚙ Tiêu chuẩn ngay sau
Dự án, logo compa + "TP Arch", icon trước tên tab, mini panel ô icon cam; nút XAML các tab khác dùng `Tpa.TabTile`. Chờ thử F 1756–1763 (chưa thử trong AutoCAD). Giai đoạn 2
đã làm ở lượt 2 (mục trên).

**(15/12, phiên web): THEME THỨ BA ĐỔI SANG TÔNG GITHUB** (nhánh `claude/jolly-feynman-2xr104`, nền main 2340425 = 0.4.4). Người dùng: "tôi thích tone của trang web
github, hãy điều chỉnh bộ theme vừa rồi giống web github" → `ThemeColors.GitHub` (Primer dark: nền #0D1117, thanh #010409, khung #161B22, viền #30363D), nhấn giữ cam #F2603D;
mã `github`, mã cũ `autocad` (0.4.4) đọc thành `github`. Chờ thử F 1754–1755 (chưa thử trong AutoCAD).

**(15/12, phiên web): THEME "AUTOCAD"** (nhánh `claude/jolly-feynman-2xr104`, nền main ee31938 = 0.4.3). Người dùng gửi ảnh ribbon AutoCAD: "thêm 1 setting theme cho
tp arch với tone màu như mặc định của autocad"; hỏi 1 câu → giữ màu nhấn cam. Core `ThemeColors.AutoCad` + `ThemeIds` (dark / autocad / light, vòng `Next`), `TpaPalette.Apply(string)`,
nút theme đầu palette đổi vòng Tối → AutoCAD → Sáng, nhớ `ShellPreferences.Theme`. Spec design-system mục 1 "Ba theme". Chờ thử F 1751–1753 (chưa thử trong AutoCAD).

**(15/12): THƯ VIỆN CỬA TP_DOORS** (nhánh `claude/thu-vien-cua`, nền main 11c7598). Người dùng: "nâng cấp thư viện cửa với giao diện tương đồng như mã cửa … 4 phần
chính của cửa là mặt bằng, mặt đứng, mặt cắt, và bộ cửa … lưu thành thư mục block autocad … TP_Doors do người dùng chọn đường dẫn (google drive) … mặc định là chọn trong thư
viện này để áp vào minitab cửa / bảng mã cửa, còn pick / quét chọn là chức năng phụ dưới thanh command". Hỏi 9 câu (spec `walls/door-folder-library.md`). Làm: Core
`DoorFolderLibrary` (+ Section, Record, Cache — 29 test); Walls `DoorLibraryDwg` (.dwg mẫu: XRecord + hình + block, database phụ), `DoorLibraryStore` viết lại (thư mục, quét có
bộ nhớ đệm, nhóm, chuyển thư viện cũ một lần), cửa sổ Thư viện viết lại (4 thẻ, nhóm, danh sách, hình demo, ghép Bộ cửa từ mẫu rời / quét, đổi đường dẫn); UI ô chọn nhanh
`DoorLibraryPicker` dùng chung mini panel cửa tool / cửa đối tác (hook `DoorSamplePicker.Library` — dòng lệnh bấm / quét chạy cùng lúc, bấm hình gửi Ctrl+C hủy lời nhắc) và
bảng Mã cửa (bấm ô mẫu / nút Bộ cửa); panel cửa: ô "Mẫu thư viện" → nút Bộ cửa, Lưu vào thư viện hỏi tên + nhóm. Test 2295, build 2021 + 2025. AI thử AutoCAD 2021 riêng
(DLL thử ZzDoor): tạo thư mục + chuyển 2 model cũ, ghi / đọc 4 mẫu rời (đọc lại khớp), trùng tên → "(2)", ghép Bộ cửa từ 3 mẫu rời qua VM, nhóm thêm / đổi tên / xóa, chuyển /
chép / đổi tên / xóa mẫu, quét lại 2–6 ms nhờ bộ nhớ đệm, bảng Mã cửa áp Bộ cửa + mẫu rời → Lưu → cửa đổi, Ctrl+C hủy lời nhắc chọn nét → Pick trả mẫu thư viện; ảnh cửa sổ /
ô chọn nhanh / bảng Mã cửa. Thử thấy + sửa: icon cửa ngoài nút không có nét (model cũ không hình), ô mẫu rời của Bộ cửa trống chữ. **CHƯA kiểm bằng chuột**: F 1738–1750.
Còn: TL5 (nhận .dwg chép tay vào thư mục).

**(14/12, khuya, lượt 3): BẢNG MÃ CỬA** (nhánh `claude/quan-ly-ma-cua`, nối tiếp `claude/keo-cua-o-mau` — PR #110 chưa gộp). Người dùng: "tạo nút bên cạnh nút đặt cửa … danh sách
quản lí các mã cửa đang được sử dụng … biết cửa nào đang sử dụng với số lượng bao nhiêu, có thể xóa, đổi tên … xóa được cửa đang không dùng". Hỏi 5 câu (spec `walls/door-codes.md`):
nâng cấp bảng Kiểu cửa cũ (nút tab "Mã cửa" + ⚙ panel cùng bảng — ngoại lệ AGENTS 32), đếm File · Block × bản chèn · Xref, xóa mã đang dùng → hỏi chuyển mã / xóa cửa, thêm Nhân
bản + Dọn, danh sách + khung chi tiết. Làm: Core `DoorCodeRules`; Walls `DoorCodeCensus`, VM + bảng viết lại, `SaveDoorCodes` / `ApplyRemovals` / `PurgeDoorBlocks`. Test 2266,
build 2021 + 2025. AI thử AutoCAD 2021 riêng (gọi thẳng VM + Lưu, chụp bảng PNG): đếm, xóa + UNDO, chuyển, đổi tên, nhân bản, Dọn đúng. Soát code 2 agent → đã sửa (layer khóa,
thứ tự Dọn, block nhóm tầng, block động, FieldError…). **CHƯA kiểm bằng chuột**: F 1726–1737.

**(14/12, khuya, lượt sau): KÉO CỬA TỪ MỌI NƠI** (cùng nhánh `claude/keo-cua-o-mau`, PR #110). Người dùng: "nâng cấp phần đặt cửa có thể lấy cửa từ bất cứ chỗ nào".
Hỏi 2 câu (spec door-views "Kéo cửa từ mọi nơi"): nguồn = cửa xref chuẩn hóa, cửa trong block, cửa trong file, cửa trên hình triển khai — cùng mã ra MỘT block; cửa kéo từ xref
thuộc file tổng, nối mã hai chiều. Làm: `NestedDoors` (bấm block chỗ cửa → panel Cửa của cửa trong block, `OpeningPin` giữ panel, Dời tắt; góc theo chuỗi bản chèn); hình triển
khai bấm cửa → Cad `DoorDrags.ShowPanel` → panel cửa nguồn; panel cửa xref kéo được → `XrefDragSource` + Core `XrefDoorLinks.Resolve` (kiểu cùng mã vào file tổng); file tổng → xref:
`DoorTypeStore.Write` → `XrefTypeLinks.Record` ghi chờ "cả kiểu" + thông báo "Cập nhật xref". Test 2259, build 2021 + 2025. AI thử AutoCAD 2021 riêng: block xoay 90° chứa
tường + cửa → bấm thân tường / vùng cánh mở ra panel D1, kéo 2 cửa cùng block, xoay 90°; lật bản lề trên panel sửa cửa trong block; hình mặt đứng kéo ra; file tổng gắn xref → kéo
mặt bằng 2 cửa + mặt đứng 1 hình, kiểu D1 vào file tổng; sửa Cao 2300 ở file tổng → chờ xref h=2300; sửa cửa xref 2450 → cửa file tổng 2450; ảnh in đúng. Thử thấy + sửa: bấm
thân tường ngoài khung block ký hiệu không ra cửa (thêm dò theo tường). Soát code (agent cad-api-reviewer) → sửa: ghi chờ xref chỉ phần đổi, quét mẫu cửa trong block thường, chỉ mục dò block (mục 33), sửa kiểu tới cả cửa trong block thường + bản chèn vẽ lại ngay, góc theo bản chèn đã bấm. **CHƯA kiểm bằng chuột**: F 1716–1725 (và F 1706–1715).

**(14/12, khuya): KÉO CỬA TỪ Ô MẪU + BEDIT BLOCK CỬA MẶT BẰNG** (nhánh `claude/keo-cua-o-mau`, nền main 0.4.2). Người dùng: "nhấn giữ vào hình minh họa cửa trên
minitab có thể kéo được block cửa tự do ra, cửa này vẫn đúng là cửa của mã đó, chọn vào vẫn hiện minitab đồng bộ, khi sửa block cửa này thì các cửa cùng mã sẽ thay đổi theo". Hỏi
3 câu (spec door-views "Kéo cửa từ ô mẫu"): ô nào ra mặt đó; thả rồi bấm chỗ đặt (X xoay, L lật, nhiều chỗ, Space xong); "sửa block" = BEDIT. Làm: `FreeDoor.View` (md / mc chỉ là hình,
không đếm — lọc ở `PlacedWall`, xref, bảng cửa); `TPA_DOOR_DRAG` + `FreeDoorJig`; panel nhấn giữ ô mẫu → `DragOut`; md / mc = block mẫu chung của Project qua Cad `DoorViewBlocks`;
block ký hiệu mặt bằng mang khung mẫu (`DoorBlockInfo.Frame`, Core `DoorSamples.FromPlanBlock`) → BEDIT đọc lại → kiểu + mọi cửa cùng kiểu (tường + tự do) vẽ lại; cửa nguồn đã
xóa → lấy cửa khác còn dùng block; lật hình md / mc trên panel = MIRROR qua mặt phẳng đứng. Test 2248, build 2021 + 2025. AI thử AutoCAD 2021 riêng (DLL thử ZzDoor): kéo mặt bằng 3
cửa (X, L), mặt cắt chưa mẫu → từ chối, mặt đứng 2 hình (L); lật trên panel; BEDIT block mặt bằng → 5 cửa đổi; BEDIT `_MD` → hình đổi; cửa nguồn mất vẫn đọc; U lùi lệnh kéo; ảnh in
đúng. Thử thấy + sửa: lệnh kéo thiếu `UsePickSet | Redraw` (mất chọn cửa vừa đặt), block mẫu ghi mã bản chép tạm (BEDIT báo "không còn cửa nguồn"), lật md úp mặt (Mirroring Line3d).
**CHƯA kiểm bằng chuột**: nhấn giữ / kéo thật trên panel → F 1706–1715.

**(14/12, tối): TRỤC COS TỰ ĐÁNH TÊN + BẢNG CAO ĐỘ CỦA BỘ + COPY / DỜI ĐỔI COS** (cùng nhánh `claude/cos-dim-ao`, PR #109 đã gộp, phát hành 0.4.2). Người dùng (ảnh panel trục cos Riêng):
"bên cạnh ô tên có nút kiểm để tên tầng tự động nhảy lại, ví dụ thêm tầng tự do bằng cách copy … bảng cao độ trong minitab chưa đồng bộ với hệ đang chọn". Hỏi 2 câu: luật tên
"Như Bảng cao độ", bộ mới "Luôn bật sẵn". Làm: `LevelAxis.AutoName` + Core `LevelAutoNames` (Tầng 1, 2… đánh tiếp từ tầng thấp nhất có số, Mái luôn trên cùng nếu bộ có Mái, Hầm dưới
mặt đất, Nền / tên tự đặt giữ); ô "Tự đánh" cạnh ô Tên (chỉ Riêng); `LevelAutoNaming.RenumberAll` sau đồng bộ COPY / ERASE / grip, Cos đơn / Quét / Vẽ cao độ, lưu bảng; đổi tên / cos
trục Riêng → đánh lại bộ. Gốc COPY: bản chép giữ chữ cos của bản gốc và rơi khỏi bộ → `LevelAxisSync.CopyShifts` (Core `LevelSets.CopyShift`; chép cả bộ / ra ngoài cột giữ cos);
thấy thêm F 1695 ghi sai "grip giữa đổi cos" → `MoveShifts` (dời nguyên một trục Riêng trong cột → cos theo). Nút Bảng cao độ trên panel trục Riêng → `EditLevelSet` (LevelsDialog chế
độ bộ: tên + cos, Lưu = đổi / thêm / xóa trục của bộ, bảng dự án giữ). `SetOf` / `FrameLines` dời sang `LevelAxes`. Test 2240, build 2021 + 2025. AI thử AutoCAD 2021 riêng (gọi
thẳng hàm đồng bộ — kịch bản không chạy được lệnh tự gửi theo sau): bật Tự đánh → Tầng 1–4; Mái; gõ tên giữa dãy → trả về + báo; COPY +1650 → +5.250 "Tầng 3", trên đánh tiếp;
ERASE → liền số; bảng của bộ đổi / xóa / thêm đúng, Mái lên trên cùng; Cos đơn trên Mái → Mái lên; dời một trục +8000 → cos 11600, tên đổi chỗ; dời / chép cả bộ giữ cos.
**CHƯA kiểm bằng chuột / bảng thật**: F 1698–1705 (và F 1692–1697 của phần trước).

**(14/12, chiều): TRỤC COS NHƯ LƯỚI — NÉT, ĐIỂM KÉO, DIM ẢO** (nhánh `claude/cos-dim-ao`, nền main 0.4.1). Người dùng (ảnh panel trục cos "Tầng 2"):
"đồng bộ quy chuẩn nét của cote giống hệ trục, dời nét đứt cam cũng như điểm kéo của 2 đầu trục ra bằng mép ngoài của kí hiệu, thêm dim ảo nhập số giữa các cao độ". Gốc nét:
nét trục cos cùng layer `A_Grid` (gạch chấm) nhưng LinetypeScale = 1 → hiện như nét liền; lưới đặt tỷ lệ / LTSCALE. Làm: Core `GridScales.LinetypeScale` dùng chung (lưới + trục cos),
`LevelAxisRules.LayerVersion = 2` (trục cũ đặt tỷ lệ nét MỘT lần, rồi giữ sửa tay); `LevelGripOverrule` (lọc XData `TPA_TRUC_COS`) — grip hai đầu ở mép ngoài ký hiệu (khung bao
thật của bản chèn, Core `LevelAxisDims.Reach`, `LevelAxisEnds.Grip`) + grip giữa, kéo = dời đỉnh đúng khoảng, đồng bộ sau grip giữ nguyên; nét gióng ở điểm kéo; dim ảo tới trục
dưới / trên (Core `LevelAxisDims.For` / `NewCos`, bộ dim ảo dùng chung `ITempDimEditor`) → patch `CosValue` qua `TPA_LEVEL_AXIS_EDIT` (như ô Cos). Spec free-drawing mục "Trục cos như
lưới trục". Test 2233, build 2021 + 2025. AI thử AutoCAD 2021 riêng (DLL thử ZzLv2 + Cos đơn 4 trục): tỷ lệ nét 100, grip trái ở x −1205 (ký hiệu thò 1205), kéo −2000 → đỉnh
−2000; grip giữa +500; U lùi; dim 3600 / 3300 → gõ 3900 → cos +3.900, dim 3900 / 3000; trục cũ v1 ⟳ → tỷ lệ nét 100; ảnh in thấy gạch chấm. **CHƯA kiểm bằng chuột**: rê grip
thật, Tab trên dim ảo → F 1692–1697.

**(14/12): TAG CỬA / BẢNG CỬA QUÉT XUYÊN BLOCK / XREF** (nhánh `claude/tag-cua-xuyen-block`, PR #108 đã gộp, phát hành 0.4.1). Người dùng: "tag cửa đang lỗi không thể
quét xuyên qua xref/block". Gốc: `DoorsIn` chỉ đọc cửa ở Model + xref chèn thẳng ở Model — quét qua block nhóm (mặt bằng đã đóng block) chỉ chọn được bản chèn block; xref trong
block / lồng xref không đọc. Sửa: `DoorsIn` tìm cửa tool trong Model + block nhóm theo khung quét / điểm bấm; Cad `XrefModels.ReadDeep` (xref lồng tới 8 cấp, kể cả bản chèn nằm
trong database xref cha — `PlacementsOf` + `XrefHosts`), mã thêm hậu tố chuỗi handle (Core `NestedSuffix`); `DoorTagService` đọc ReadDeep (chữ ký hiệu / bảng cửa theo cửa lồng);
không ra cửa mà có xref tỷ lệ khác 1 → báo tên + tỷ lệ (`XrefModels.Scaled`, Core `ScaleNote`). Bộ triển khai / mặt cắt KHÔNG đổi (vẫn `Read`). Test 2226, build 2021 + 2025. AI thử
AutoCAD 2021 riêng (DLL thử ZzTag: block nhóm + xref trong block chèn 2 lần + xref lồng xref + xref ở Model): mọi ca đúng chỗ, đúng mã; bảng cửa 2 mã; câu báo tỷ lệ. Thấy khi thử:
xref khác đơn vị (INSUNITS) bị AutoCAD phóng ×25,4 → tool bỏ qua cả xref (luật cũ) — có thể là gốc lỗi trên máy người dùng. Chờ F 1687–1691. Chưa làm: block thường chứa tường tool.

**(13/12, tối): CAO ĐỘ NHƯ LƯỚI TRỤC** (nhánh `claude/cao-do-nhu-luoi`, nền `claude/truc-don-quet-layer` PR #106 — merge #106 trước rồi đổi base PR này về main).
Người dùng: "đồng bộ bố trí giao diện và các nút chức năng vẽ nhanh và quét của cao độ giống như lưới trục" — hỏi 5 câu (spec free-drawing "Cao độ như lưới trục"). Làm: Core
`LevelQuick` (bảng gọn), `LevelSets` (bộ cao độ, tính cos theo bộ gần), `LevelScan` (nét ngang → hàng), `PersonalLevelLibrary`, `LevelAxis.Scale`; lệnh `TPA_LEVEL_AXIS` mở
`LevelQuickDialog`, mới `TPA_LEVEL_SINGLE` / `_SCAN` / `_SAVE` / `_PLACE`; panel trục cos thêm Tỷ lệ + ★; tab Cao độ 3 nút + thẻ đã lưu, bấm hình = Bảng cao độ. Test 2215, build
2021 + 2025. AI thử AutoCAD 2021 riêng (DLL thử dựng nét đối tác + block): Cos đơn hỏi cos lần đầu rồi tự tính +3.300 / −0.450; quét chỉ layer A-LEVEL, xuyên block, 8 hàng,
bỏ phần ngoài khung; tỷ lệ 200 chỉ bộ đó, U một lần về 100; lưu ★ → đặt lại 3 trục; UCS 30°. **CHƯA kiểm bằng chuột**: bảng Vẽ cao độ, panel Tỷ lệ / ★, thẻ trên tab → F 1679–1686.

**(13/12): TRỤC ĐƠN + TỶ LỆ LƯỚI + QUÉT LƯỚI THEO LAYER XUYÊN BLOCK / XREF** (nhánh `claude/truc-don-quet-layer`, nền main 0.4.0; ảnh tab Trục & Cos).
Người dùng: nút vẽ trục đơn cạnh Vẽ lưới (bấm 2 điểm = 1 trục tự do), ô thay tỷ lệ trục trên mini panel (tỷ lệ phổ thông, mặc định 1/100), quét lưới bấm chọn layer trước + nhận
nét xuyên block / xref. Làm: Core `GridSingleAxis` (tên / chiều / lưới nhận), `GridScales`, `GridScan` (layer, vùng quét, bỏ bóng tròn), `GridCurves.InOrder` (nhập nhiều nét theo vị
trí — sửa lỗi tên 6a, 6aa thấy khi thử xref); lệnh `TPA_GRID_SINGLE` (tab + ribbon), hàng Tỷ lệ trên panel lưới (patch `Scale` → `SetGridScale`), lưới mới lấy tỷ lệ nhớ `grid.scale`;
`PickCurves` hỏi layer (`AskScanLayers`, nhớ `grid.scan.layers`) + đọc lồng `ReadNestedCurves`. Spec free-drawing mục "Trục đơn, tỷ lệ lưới, quét lưới theo layer". Test 2197, build
2021 + 2025. AI thử AutoCAD 2021 riêng (bản vẽ trống + block + xref dựng bằng DLL thử): trục đơn 1, 2, A, 3 đúng điểm; quét block chỉ layer A-GRID, bỏ bóng + nét tường; quét xref
`xg|A-GRID` nét ngoài khung bỏ, tên 7 → 11; tỷ lệ 100 → 200 (bóng 200), U trả về. **CHƯA kiểm bằng chuột**: ô Tỷ lệ trên panel thật (chọn / gõ / Enter), bấm trục đơn cạnh bóng,
xref thật của đối tác → F 1671–1678.
**(13/12): BẢN VẼ TRIỂN KHAI HẾT LAG KHI DỜI CHỮ / DỜI CẢ MẶT CẮT** (nhánh `claude/trien-khai-muot`, nền `main` 0.4.0). Người dùng ảnh MẶT CẮT A: "move chữ ghi chú,
hoặc move tự do các ghi chú, quét chọn move cả một mặt cắt, thì bị lag … cả bản vẽ đều vẽ lại, hatch cũng vẽ lại". Đo trên bản sao KIMTON_T3 (AutoCAD 2021 thử riêng, LISP + reactor
để chạy đúng lệnh đồng bộ theo sau): dời chữ ghi chú → đồng bộ 0,4–2,8 s vẽ lại CẢ bộ; dời nguyên mặt cắt → 62/66 nét bị xóa vẽ lại; mỗi lần đồng bộ xét cả 5 bộ (~350 ms). Gốc:
(1) `NotesDisconnected` → vẽ lại cả bộ chỉ để nối leader; (2) `RemoveLoose` không đưa nét của hình đã dời vào kho dùng lại (chữ ký có gốc cũ); (3) watcher / lệnh đồng bộ không biết
đối tượng nào vừa đổi. Sửa: watcher ghi mã block / chữ / leader vừa đổi (chỉ ghi, mục 33) → `DeploysOf` → chỉ xét bộ chứa chúng, bỏ đọc mô hình (`CheckDeploy(modelUnchanged)` →
`DeployDirt.None / NotesOnly / Full`), lệnh đồng bộ nhận `PendingDeploySync` (chỉ các bộ đó); NotesOnly → `ReconnectNotes` nối leader tại chỗ; dời hình → nét vào kho với khóa
`~` + chữ ký gốc cũ, lấy lại + dời thẻ (`DeployReuse.Retag`, `Shift`); block mũi tên `_ArchTick` trong block dim vô danh bị MOVE xóa / thêm → bỏ qua; nét len / phào của mặt cắt
không ép xét mọi bộ (`OnlyDeployCurves`); `ProjectShareWatcher` bỏ "so bộ" sau lệnh đồng bộ. Kết quả: dời chữ 34 + 44 ms (nối ghi chú, không vẽ lại); dời mặt cắt 10 + 41 ms,
51/51 nét giữ nguyên; dời mặt cắt + neo bộ vẽ lại có dùng lại 186/224 (566 ms). Bỏ vùng chọn lớn ~0,7 s là của AutoCAD (đo khi tắt TP-Arch). Còn: lần đầu sau cài bản mới vẽ lại
một lần (BuildStamp); bấm cửa `cua=322 ms` chưa đụng. Chờ thử F 1661–1666.
**Lượt 2 (cùng nhánh)**: ảnh WC P1 + MẶT CẮT C: "tên phòng phải được di chuyển tự do, không giật lag … cột và tường có thể không trùng trên mặt bằng … phán đoán nhầm nét thấy".
Đo bản sao (bản tự lưu 18:52): dời tag WC ~1–1,6 s = đồng bộ phòng 0,4 s (`RefreshBoundary` đọc mọi tường + xref) + so bộ 70 ms + vẽ lại 2 bộ (điểm tag nằm trong `SourceHash`).
Sửa: `RoomPose` dời tag TRONG phòng chỉ đổi điểm tag (Core `RoomRules.MoveTagInside`), `InteriorEditSync` bỏ tìm biên + bảng thống kê khi chỉ dời tag (log `SyncTimer`),
`SourceHash` bỏ LabelX/Y (mọi bộ vẽ lại MỘT lần sau khi cài), watcher map tag phòng / cos phòng → chỉ bộ của phòng đó, `ProjectShareWatcher` bỏ so bộ sau mọi lệnh tự gửi.
Kết quả: đồng bộ phòng 2–31 ms, xét 2 bộ ~96 ms, không vẽ lại. Mặt cắt C: nét thấy thừa ở mép cột C600×200 (cột bằng mặt tường) → Core `RoomDeployRules.SnapToFaces`
(cạnh cột lệch mặt lõi tường ≤ 30 mm dời về mặt tường, chỉ hình cắt) + `FlushEdge` (mép đứng cột / dầm chỉ vẽ khi bậc > `SeenStepSlack` 30 mm; tường thấp không che);
`SeenEdge` của tường cũng 5 → 30 mm. Thử: mặt cắt C còn 3 nét thấy đúng (hộp gen 500, tường 100). Chờ thử F 1667–1670. PR #104 (F 1652–1660) và #103 (F 1650–1651) vẫn chờ thử.
**(11/12): MINI PANEL CỬA DÙNG CHUNG** (nhánh `claude/panel-cua-chung`, nền main 0.4.0). Người dùng 2 ảnh (panel cửa D4 trong file, panel cửa xref D305 ở file
tổng): "2 minitab này từ giờ giống nhau, sửa hoặc nâng cấp thì tự đồng bộ", kích thước gọn "2 ô một hàng", icon xếp ngang một hàng, thiết lập = bánh răng, icon ô mẫu dọc dưới
thùng rác. Làm: MỘT view `TPArch.UI.QuickPanel.DoorPanel` + `DoorPanelModel` cho cả cửa tool (Tường) lẫn cửa xref / nền đối tác (Dự án); Core `DoorPanelEdits` (luật cửa xref)
+ lệnh `WallCommands.DoorShape`: cửa trong file sửa Loại / Rộng / Cao / Bậu, Đồng bộ = sửa kiểu (mọi cửa cùng kiểu), Riêng = chỉ cửa này. Test 2189, build 2021 + 2025.
**CHƯA kiểm** trong AutoCAD → F 1652–1660. Spec `walls/door-types.md` mục cuối. PR #103 (trục Giảm dần + dim ảo trục phụ) vẫn chờ thử F 1650–1651.
**(11/12): MINI PANEL TRỤC — Ô "GIẢM DẦN"** (nhánh `claude/truc-giam-dan`, nền main 0.4.0). Người dùng (ảnh panel Trục A): "bên cạnh tên trục thêm nút kiểm … đánh lại
chữ và số giảm dần, A-Z => Z-A … chỉ đổi nội dung bên trong bóng, không ảnh hưởng kích thước lưới trục". Làm: Core `GridAxisEdits.IsDescending` / `SetDescending` (đảo tên cả
nhóm khi thứ tự khác ô — số so theo giá trị, chữ theo bảng chữ trục; trục phụ "2a" đổi phần đầu theo tên mới của trục gốc; id / khoảng / đầu trục giữ nguyên), `GridAxisInfo.Descending`;
panel: ô Tên ngắn + Giảm dần + Đánh tiếp (trước "Đánh lại sau") MỘT hàng (lượt 2: người dùng "tên và nút kiểm 1 hàng"), cột nhãn 66, panel 274; Giảm dần ẩn khi trục lẻ / nhóm 1 trục. Lượt 3 (ảnh trục phụ Aa không có dim ảo): `GridAxisDims` trục phụ → dim tới trục thẳng song song gần nhất mỗi bên (`Neighbor`), gõ số = `GridAxisEdits.SetDistance` (chỉ trục phụ dời) → F 1651. Test 2189, build 2021 + 2025. **CHƯA kiểm** trong AutoCAD → F 1650–1651.

**(10/12, khuya): MẪU CỬA GIỮ CHỮ / KÝ HIỆU, KHOÉT HATCH THEO ĐỐ + Ô CẤU TẠO** (nhánh `claude/mau-cua-chu-hatch`, nền `claude/bang-cua-doi-khung` PR #101).
Người dùng 2 ảnh cửa lùa ("quét chọn cửa thì giữ lại chữ và ký hiệu của người dùng"; "tự tính toán xóa hatch nằm chồng lên đố cửa khi chọn cửa từ bản vẽ trong minitab") + 1 ảnh
ô Cấu tạo "lỗi hiển thị". Làm: Core `DoorSampleShape.Note` (chữ: tâm / cao / góc, ngoài khung bao, giãn chỉ dời chỗ, lật vẫn đọc xuôi), `DoorSamples.ClipHatches` (dải đố =
hai đoạn song song ≤ 150 có phần chồng + ô góc; hatch trừ dải bằng `PolygonBoolean`), `MirrorAboutY` + `DeployDoorBlock.Texts / MirroredContent` (cửa phía kia có chữ → block
`_L` lật sẵn); Cad `DoorSampleReader.Read(notes:)` đọc TEXT / MTEXT / thuộc tính hiện / leader (bung) / solid / PLINE bề rộng — chỉ lúc quét mẫu + đọc ngược BEDIT; Project
`ViewRenderer.DoorText`; UI ô Cấu tạo: chữ nhắc chỉ hiện khi trống, ô chọn tự trống sau khi chọn; ô xem trước vẽ chữ. Test 2184, build 2021 + 2025. AI thử AutoCAD 2021 riêng
(plugin thử `TPTEST_DSR` vẽ mẫu bằng .NET): đọc đủ 13 hình (chữ, MTEXT, thuộc tính B1, solid, PLINE mũi tên, leader; dim bỏ), hatch kính tách 2 ô, diện tích đúng 4 560 000.
**Lượt 8 (cùng nhánh)**: người dùng "cửa có hatch … xử lý quá nặng, load quá lâu" → gốc: `FrameStrips` tạo một dải cho MỌI cặp nét song song ≤ 150 (khung vẽ nhiều nét = hàng
nghìn dải chồng nhau, `PolygonBoolean` trừ từng dải: khung 10 nét 78 s). Sửa: bỏ cặp có nét giữa phủ suốt, gộp dải thành ít chữ nhật (`MergedRects`), hatch hẹp ≤ 150 giữ
nguyên → 10 nét 2 ms, 40 nét 26 ms. Chờ thử F 1646.
**CHƯA kiểm** (cần chuột): chọn mẫu trên panel, block cửa có chữ trên bảng / mặt đứng, phía kia, ô Cấu tạo → F 1641–1645.
**Lượt 9 (11/12, cùng nhánh)**: ảnh D402 trên MẶT CẮT A + "bấm vào cửa bị khựng lag … model cửa trên bản vẽ không giống cửa trên minitab". (1) Khựng: file 38 bản chèn xref —
mỗi lần bấm đọc lại toàn bộ xref hai lần (~0,5 s mỗi lần, chép JSON cả mẫu cửa). Sửa: `XrefModelRules.CopyKeepingSamples` (mẫu gắn lại, không chép), `XrefModels.ReadShared`
(nhớ qua giao dịch, khóa theo `db.UnmanagedObject` — `doc.Database` mỗi lần là wrapper MỚI; đọc lại khi bản vẽ thêm / sửa / xóa hoặc xref tải lại), dùng ở bấm chọn, mini panel cửa
xref, dựng nguồn bộ triển khai; danh sách thư viện mini panel không dựng lại khi không đổi. Đo AutoCAD thử trên bản sao file KIMTON T4: 1,1–1,8 s → code tool ~15 ms (lần đầu
sau mở 157 ms); phần còn lại là WPF dựng panel. (2) Cửa khác mẫu: gốc = các mặt cắt A–D bị dời nguyên khối nhưng 2 chữ tên hình lệch thêm ~14 mm (khung bao chữ theo font) →
`DeployViewShifts.Uniform` đòi MỌI nét cùng vectơ → cả hình (kể cả block cửa) coi là sửa tay, không bao giờ vẽ lại. Sửa: đa số ≥ 3/4 (AGENTS.md mục 29 sửa câu chữ), dấu
`|door1112` cho bộ có cửa theo mẫu vẽ lại một lần. Thử: sau đồng bộ, mặt cắt A + bảng cửa cùng `DA_CUA_D402_MD` 13 nét như mẫu; đồng bộ lần 2, 3 không vẽ lại. Xét cần vẽ lại
sau lệnh ~400 ms / 6 bộ (đọc tường Model ~150 ms, còn có thể nhớ thêm nếu cần). Chờ thử F 1647–1649.

**(10/12, đêm): CỬA — NÚT VỊ TRÍ, NÚT LẬT MẪU MẶT BẰNG, CUNG MỞ NÉT ĐỨT, GỘP PR #99** (nhánh `claude/bang-cua-cau-tao`, PR #100). Người dùng 3 ảnh: (1) bảng
cửa báo "Vùng quét không có cửa" trên mặt bằng định vị cửa → gộp nhánh `claude/bang-cua-quet-xref` (PR #99: quét trái → phải / qua ký hiệu lấy được cửa xref) vào PR #100;
(2) D301 bấm Giữa "chưa khả dụng" → Phía mở mặc định = NHƯ MẪU, bấm nút = `DoorSamples.Place` bỏ khoảng trống mẫu rồi đặt (`WallCommands.DoorSample`, patch nền đối tác,
panel không sáng nút khi mẫu còn khoảng trống); (3) ⇕ dưới ô Mặt bằng làm cửa văng khỏi tường → `DoorSamples.FlipPlan` lật khuôn quanh giữa chính nó; (4) cung mở cửa nét đứt
như bảng cửa → `OpeningSymbol.HiddenLines / HiddenArcs` → block cửa nét khuất ⚙, lts = tỷ lệ × 0,125. Test 2174, build 2021 + 2025. AI thử AutoCAD 2021 (k10: tường + block
cửa đối tác cung HIDDEN → TPA_XREF_DOORS): cung trong block cửa `ACAD_ISO02W100` lts 6,25 (1/50), khuôn giữ đúng chỗ gốc. **CHƯA kiểm** (cần chuột): nút vị trí, nút lật,
bảng cửa quét trên file thật → F 1635–1638. Chưa làm: cảnh báo "chỗ giao cắt vào cửa" (cần file). Lượt 5 (11/12, ảnh "move bảng xong chọn cấu tạo chữ vẫn nằm chỗ ban đầu"): bảng chỉ tự theo khi dời CẢ bảng; dời riêng khung → mục mới vẽ theo gốc cũ. Sửa: độ dời riêng từng khung (`DoorBoard.SheetShifts`, `DoorBoardService.FollowSheets`); dời cả bảng chỉ khi mọi khung cùng dời. AI thử (k13): dời khung 2 → chữ D104–D106 ở chỗ mới, khung khác đứng yên; dời cả bảng sau đó → mọi chữ theo. F 1639. Lượt 6 (ảnh: đổi mẫu mặt đứng D102 xref trên mini panel, bảng không đổi): cùng gốc — khung đã dời mà bảng không theo → mọi mục của khung coi là sửa tay, không vẽ lại. Thêm `Pin`: mục còn đúng chỗ gốc cũ dời theo khung khi ghim. AI thử k14: dời khung 1 bỏ lại chữ cấu tạo → đổi cấu tạo → ⟳: chữ về khung mới, nội dung mới. F 1640.

**(10/12, tối): BẢNG CỬA — BỐ CỤC THEO ẢNH + CẤU TẠO CỬA** (nhánh `claude/bang-cua-cau-tao`, nền main; PR #99 quét cửa xref độc lập). Người dùng (ảnh bảng 3 ô cửa
trên khung A3): lề đều 3000, chuẩn nét grid, cos ra cột ngoài, nét đứt hướng mở bị thưa, mini panel cửa có mẫu cấu tạo VN → hàng CẤU TẠO, sửa tự do. Chốt 2 câu: cấu tạo **theo mã
cửa**; mẫu = **có sẵn + mẫu của tôi**. Làm: Core `DoorBoardRules` lề 30 / cột nhãn 28 / cos trong cột nhãn; nét sàn layer nét trục (`A_Grid`, lts = tỷ lệ × 0,5); nét đứt hướng
mở trong block mẫu lts = tỷ lệ × 0,125 + Plinegen (dấu block `l2` → block cũ tự dựng lại); Core `DoorBuildSet` / `DoorBuildRules` (NOD `TPA_DOOR_BUILDS`), Cad
`DoorBuildStore`, `standards/door-builds.json` (17 mẫu), UI dùng chung `DoorBuildBox` / `DoorBuildEditor` trong ▸ Cấu tạo của panel cửa tool vẽ (Walls) và panel cửa xref /
nền đối tác (Project); bảng đọc cấu tạo theo mã (thiếu → `DoorType.Construction`), bộ theo dõi NOD tự cập nhật bảng. Test 2164, build 2021 + 2025. AI thử AutoCAD 2021 riêng
(bản sao file KIMTON, xref D5793): khung bảng cách khung A3 3000, nét sàn `A_Grid` lts 50, nét đứt hướng mở lts 12,5, cấu tạo ghi NOD theo mã → lên MText hàng CẤU TẠO.
**CHƯA kiểm** (cần chuột): mini panel ▸ Cấu tạo, ☆ mẫu của tôi, U → F 1620–1627. Sau soát (2 agent): bảng chỉ cửa xref tự cập nhật cấu tạo, gộp cấu tạo + sửa kế tiếp, chặn ghi đè bản ghi của tool mới hơn, đổi mã cửa xref mang cấu tạo theo. Lượt 2 (ảnh Attribute Editor): chữ "SÀN HOÀN THIỆN" trong bảng cao 200 / rộng 0,7 (chỉ bản chèn trong bảng), ký hiệu nâng 1,2 mm giấy khỏi nét sàn — AI thử: chân chữ cách nét sàn 81, ⟳ giữ nguyên cả bảng, ký hiệu cos chỗ khác không đổi; thư viện mẫu cấu tạo 65 mẫu theo nhóm (hệ slim, gỗ cánh phẳng…). F 1628–1629. **Lượt 3 (3 ảnh)**: (1) "chỉnh model ký hiệu tương tự hình 1, không phải move hở lên" → bỏ `LevelLift`, sửa MẪU cos tam giác dùng chung (vạch 4,0, gạch đứng 7,25, cos y 5,0, tên y 0,55 — tên giữa vạch và mũi); (2) nút Phía mở / Giữa / Phía kia không đổi: mẫu quét kèm khoảng trống tính vào bề sâu → Core `DoorSamples.PlanBody` / `PlanShift`, CẢ cửa (cánh theo khuôn) dời; ký hiệu không mẫu → hàng nút ẩn; (3) MOVE cửa bị kéo về / "cấm": Core `OpeningDepth` + `WallOpening.Depth` (giữ chỗ dời ngang, lồi tới nửa bề dày), xa hơn → `OpeningSyncResult.Detached` → module dựng **cửa tự do** đúng chỗ (`RenderFreeDoor`). Mặt cắt theo `Depth`. Test 2171, build 2021 + 2025. AI thử AutoCAD 2021: cửa S1 dời 40 → hình lệch 40 giữ nguyên; dời 300,1500 → cửa tự do đúng chỗ, U trả về; bảng cửa: mũi cos đúng nét sàn, chân chữ TEN trên nét sàn 55, ⟳ giữ nguyên. **CHƯA kiểm** (cần chuột): bấm nút vị trí với cửa có mẫu → F 1631; panel khi dời tay → F 1632. Cảnh báo "Tường T: chỗ giao cắt vào cửa" trong ảnh 4 là luật nối tường (chưa rõ nguyên nhân, cần file) — chưa sửa. **Còn**: đổi mã kiểu cửa tool vẽ (bảng kiểu) chưa mang cấu tạo; BC2.
**(10/12, chiều): BẢNG CỬA / TAG CỬA QUÉT ĐƯỢC CỬA XREF** (nhánh `claude/bang-cua-quet-xref`, đã gộp vào PR #100) — người dùng: "nút bảng thống kê cửa hiện tại không thể quét qua
các đối tượng cửa thuộc mb xref". Gốc: `DoorsIn` chỉ lấy cửa xref khi BẢN CHÈN xref nằm trong vùng chọn; quét trái → phải (Window) không chọn xref (không nằm trọn trong
khung) → "vùng quét không có cửa". Sửa: `AskDoorSelection` giữ khung Window làm vùng (mục ObjectId.Null), `DoorsIn` lấy cửa xref có tâm trong vùng ở mọi bản chèn; ký hiệu cửa
được quét → cửa của nó. Thử AutoCAD 2021 riêng trên bản sao file KIMTON: bản cũ kẹt (không có cửa), bản sửa vẽ 10 mã / 11 cửa. **Chưa kiểm**: Tag cửa quét trái → phải,
quét qua ký hiệu → F 1617–1619.

**(10/12): GỘP LẠI CHUỖI CỬA #92 → #97 VÀO MAIN** (nhánh `claude/gop-chuoi-cua`) — #92 → #97 được merge vào nhánh cha SAU khi nhánh cha đã vào main,
nên 8 commit cửa (V8b tag cửa, BC1 bảng cửa, bấm cửa xref, cửa tự do, xref cùng file, cửa tự do trong xref) dừng ở `claude/cua-dinh-ma` / `claude/bang-cua`, chưa vào
main. Nhánh gộp = `claude/xref-cua-tu-do` + main + #90 (Ctrl+V), chỉ CHANGELOG xung đột (giữ cả hai). Lần sau chuỗi PR chồng: merge từ ĐÁY lên (#91 trước) hoặc
đổi base về main trước khi merge.

**(10/12, cuối ngày): CỬA TỰ DO TRONG XREF Ở FILE TỔNG** (nhánh `claude/xref-cua-tu-do`, XẾP CHỒNG trên `claude/xref-cung-file` PR #96). Người dùng (ảnh panel
Cửa D6 trong file xref): cửa tự do chuẩn hóa trong xref bấm được ở file xref nhưng ở file tổng không ra mini panel, Tag cửa không nhận. Gốc: `XrefModels.ReadXref` chỉ đọc tường
(`WallEntities`) — block cửa tự do (`tpa.freedoor`) bị bỏ. Sửa: đọc thêm cửa tự do (Model + block nhóm) thành tường mang ảo, để RIÊNG ở `XrefModel.FreeDoors` (không lẫn vào
tường → mặt cắt / dò phòng không thấy tường ảo); việc về cửa dùng `DoorWalls` / Core `XrefDoorEdits.Hit(walls, freeDoors, …)`; `WallModelEditor` (Cập nhật xref) ghi sửa vào block
cửa tự do; `FreeDoorEntities.All` đọc cả block nhóm; `TPA_XREF_PICK` tìm cửa tự do theo handle (`FreeDoors.HandleOf`). cad-api-reviewer: sửa Rộng cửa tự do xref (dựng lại tường mang ảo — `FreeDoors.Refit`), thứ tự dò bấm, vẽ lại block nhóm — đã sửa. Test 2154, build 2021 + 2025. AI thử AutoCAD 2021
(xref tự dựng 2 cửa tự do, gắn 2 lần): Tag cửa quét → 4 ký hiệu đúng chỗ / đúng mã, bấm một cửa ở bản chèn thứ hai → đúng cửa đó. **CHƯA kiểm**: mini panel khi bấm (cần chuột),
Cập nhật xref ghi vào file, Sửa vị trí, cửa tự do trong block tầng → F 1611–1615. **Thêm (ảnh toast "Chưa ghi được xref — MB_KT_T1_v2: không còn xref này")**: sửa chờ ghi
của xref đã gỡ — cùng file với xref còn → chuyển sang rồi ghi; gỡ hẳn → không đếm / không ghi / không báo (Core `XrefModelRules.AdoptOrphanEdits` / `Pending`, Cad
`XrefModels.FileKeys` / `EntryKeys` / `PendingEdits`). AI thử AutoCAD 2021: sửa dưới tên `x_v2` (đã gỡ) + `GONE` → Cập nhật xref "đã ghi và tải lại xref x", không cảnh
báo; file xref: cửa tự do D3 cao 2400, đúng chỗ / bản lề / mã. F 1616.

**(10/12, sau): SỬA MẪU CỬA LỆCH CHỖ — HAI BLOCK XREF CÙNG FILE** (nhánh `claude/xref-cung-file`, XẾP CHỒNG trên `claude/cua-tu-do` PR #95). Người dùng
(ảnh mặt cắt: mẫu mặt đứng D3 vẽ lệch ra ngoài hình; người dùng nhận ra "trong 1 file tổng tồn tại cùng lúc 2 xref có cùng đường dẫn"). Gốc: `XrefModels.Collect` đếm bản chèn
theo BLOCK — file T1 có `MB_KT_T1_v2` và `KIMTON_T1_MB` cùng trỏ `KIMTON_T1_MB.dwg` → bản đầu của mỗi block đều giữ mã gốc → hai cửa D3 cùng mã ở hai chỗ, tra theo mã lấy
nhầm. Sửa: đếm theo FILE (Core `XrefModelRules.FileKey`), sửa cửa chờ ghi gộp theo file (`DoorEdits`). Test 2150, build 2021 + 2025. AI thử AutoCAD 2021 (xref tự dựng gắn 2 tên):
code cũ Tag cửa ra 1 ký hiệu, code mới 2 ký hiệu đúng chỗ. **CHƯA kiểm trên file KIMTON thật** (AutoCAD thử mở file đó bị kẹt hộp thoại) → F 1609–1610. Lưu ý: bản chèn
của tên block thứ hai đổi mã (thêm `@handle`) → ⟳ lần đầu vẽ lại các mục của nó.

**(10/12): CỬA TỰ DO — CHUẨN HÓA CỬA KHÔNG ĐỤNG TƯỜNG** (nhánh `claude/cua-tu-do`, XẾP CHỒNG trên `claude/cua-xref-bam` PR #94 — merge #91 → #92 → #93 →
#94 → PR này). Người dùng (ảnh cửa trượt trong khe tường, chuẩn hóa xong "mất tường"; "CỬA TRƯỢT + XẾP" báo "không cửa nào nằm trên tường tool"): chuẩn hóa cửa nhận cả cửa không
nằm trong tường = **cửa tự do**, NGHIÊM CẤM làm hỏng tường. 3 câu chốt → spec `project/normalize.md` mục 3b. Gốc "mất tường": `PlanDoors` gọi `BridgeGap` nối khe tường — đã
bỏ. Cửa dọc + trọn trong thân một đoạn tường → khoét như cũ; còn lại → block cửa tool đứng riêng (Core `Walls/FreeDoors.cs`, dữ liệu `tpa.freedoor`, dựng hình qua "tường mang ảo"
trong bộ nhớ = đúng bộ dựng cửa trên tường); mini panel Cửa (không grip dọc tường), đổi kiểu / mẫu, Tag cửa, bảng cửa (hình + bảng) đếm được; MOVE / ROTATE / COPY tự do. Test
2148, build 2021 + 2025, cad-api-reviewer đã sửa hết. **AI đã chạy AutoCAD 2021 thử riêng**: tường trước / sau giống hệt, 2 cửa tự do trùng nét gốc, Tag, MOVE / ROTATE + ⟳, COPY +
Tag. **CHƯA kiểm**: panel Cửa trên cửa tự do (WPF), bảng cửa, MIRROR, block đối tác, file thật → F 1601–1608. **Còn**: cửa tự do trong mặt cắt / triển khai, trong xref ở file
tổng, bộ áp file đối tác, dim tạm Tab.

**(09/12, khuya): SỬA LỖI BẤM CỬA XREF Ở FILE TỔNG** (nhánh `claude/cua-xref-bam`, XẾP CHỒNG trên `claude/bang-cua` PR #93 — merge #91 → #92 → #93 → PR này).
Người dùng (ảnh cửa sổ bục W303): trong file xref bấm cửa ra mini panel, ở file tổng bấm không ra. Gốc: `XrefDoorEdits.Hit` chỉ xét dải trong tường + ô cánh mở cửa đi — mẫu mặt
bằng nhô ra ngoài tường không trúng. Sửa: thêm dò theo NÉT ký hiệu cửa như tường vẽ (`WallGeometry.Compute` → `OpeningSymbol`), sau dải tường + tường dưới con trỏ. Test 2137
(thêm ca cửa sổ bục), build 2021. **CHƯA kiểm trong AutoCAD** (cần chuột thật, script không bấm được) → F 1600.

**(09/12, đêm): BẢNG THỐNG KÊ CỬA DẠNG HÌNH — BC1** (nhánh `claude/bang-cua`, XẾP CHỒNG trên `claude/tag-cua` PR #92 ← #91 — merge #91 → #92 → PR này).
Người dùng (ảnh bảng D43 / D44 / W41): quét cửa trên mặt bằng → bảng hình theo mã, dim sơ bộ, chưa có mẫu thì polyline + dim, gán mẫu thì hiện lên bảng, ký hiệu cos làm sàn
hoàn thiện. Hỏi 6 câu (spec MỚI `docs/specs/project/door-board.md` B1–B6). Đã làm: `TPA_DOOR_BOARD` (tab Thống kê › Bảng, icon mới) — quét cửa tool / cửa xref → bấm góc
khung (hình tạm khung A3 theo chuột) → khung polyline A3 × 100, mỗi khung ≤ 3 cột; mỗi mục một đối tượng AutoCAD thường (polyline, chữ, dim M-Dim_1.100, block Tag cửa không
dữ liệu, block mẫu cửa `…_CUA_<mã>_MD / _MB` dùng chung, ký hiệu cos chung). JSON trên khung đầu + sổ NOD `TPA_DOOR_BOARDS`; vẽ lại chỉ mục đổi, giữ mục sửa tay / xóa
(`Services/DoorBoardService`); tự theo qua ⟳, sửa cửa xref, `TPA_DIM_SYNC_AUTO` (bộ theo dõi). `DoorType.Construction` (trường mới, chưa có ô sửa). Test 2136, build 2021 + 2025.
**AI đã chạy AutoCAD 2021 thử riêng** (bản sao file mẫu, 7 mã): 3 khung / 99 mục, 0,7 s cả lệnh; ⟳ giữ nguyên 99 mục; MOVE chữ → ⟳ giữ; xóa chữ → ⟳ không vẽ lại; U; in PNG soát
hình (sửa: ký hiệu cos dời sang cột đầu cho khỏi đè kẻ cột). **CHƯA kiểm**: tự theo sau gán mẫu / đổi cửa (WPF panel), cửa tool vẽ → F 1593–1599. **Còn BC2**: mini panel bảng
(tỷ lệ, khổ, số cột, tên loại + Cấu tạo, quét thêm / bớt, xóa; bấm hình cửa trong bảng → panel cửa) — hàng CẤU TẠO trống tới lúc đó.

**(09/12, khuya): V8b KÝ HIỆU CỬA + Ô RỘNG** (nhánh `claude/tag-cua`, XẾP CHỒNG trên `claude/cua-dinh-ma` PR #91 — merge #91 trước). Người dùng (ảnh panel cửa xref
D301 + block mẫu "Ky hieu cua" trong file mẫu): "Thêm độ rộng cửa vào bảng, nút tag cửa: quét chọn qua các cửa, tool tự tạo ra kí hiệu cửa như trong ảnh … có minitab điều chỉnh,
có thể chỉnh tỉ lệ tự do". Hỏi 4 câu (spec `annotate-free.md` mục 2b, V8b-1 → 4). Đã làm: ô **Rộng** trên panel cửa xref (`XrefDoorEdit.Width`, Đồng bộ = kiểu, Riêng = một cửa;
nền đối tác khóa); `TPA_TAG_DOOR` viết lại — quét chọn cửa tool / cửa xref → block `<mã>_TAG_CUA_<mẫu>` dựng giống hệt block mẫu (Core `DoorTagRules`, test `DoorTagsTests`), chữ
tự theo cửa qua `DimRegionWatcher` → `TPA_DIM_SYNC_AUTO` + sửa cửa xref + ⟳ (giữ chữ gõ tay, chỗ dời); mini panel **Ký hiệu cửa** (`TPA_DOOR_TAG_EDIT`: Tỷ lệ gõ tự do · Kích
thước / Cao độ · Đồng bộ ǀ Riêng · Xóa · ▸ Mẫu; kiểu đồng bộ ở NOD `TPA_DOOR_TAG_LOOK`). Test 2119, build 2021 + 2025. **AI đã chạy AutoCAD 2021 thử riêng** trên bản sao file
mẫu (xref đã chuẩn hóa): quét cả bản vẽ → 10 ký hiệu đúng mã / kích thước / cos, tỷ lệ 50, layer ký hiệu + chữ; quét lại không tạo trùng; U xóa sạch; sửa tay chữ MA → ⟳ giữ
nguyên (sửa lỗi XData chỉ có tên app bị AutoCAD bỏ); lệnh quét cả file ~0,3 s. Hai agent soát — đã sửa hết (layer khóa, giữ SCALE tay / chữ đã kéo, block động, panel
khi đổi bản vẽ, đọc xref một lần). **Lượt 2** (ảnh W301): thu ký hiệu × 0,8 — 1/100 chữ mã 200, dòng dưới 150 (block `CHUAN2-`, ⟳ đổi block cũ),
mặc định 1/100, hàng nút tỷ lệ 10…200 trên panel, chữ dài tự co vừa vòng → F 1591–1592; AI chạy AutoCAD thử: chữ 200 / 150, UCS xoay 30° đúng. **CHƯA kiểm**: mini panel (WPF), đổi tỷ lệ / mẫu / Riêng, chữ tự theo sau sửa cửa, jig một cửa, ô Rộng → F 1577–1590.
Giới hạn: cửa nền đối tác chưa tag được; tag gõ mã tay cho nét CAD (V8-5) + tag tường quét chọn còn lại; panel cửa tool chưa có ô Rộng.

**(09/12, tối): PANEL CỬA — ĐỈNH CỬA + ĐỔI TÊN MÃ** (nhánh `claude/cua-dinh-ma`, từ `main`). Người dùng (ảnh mini panel cửa xref D7): "Thêm thông số đỉnh cửa,
khi đó tool tự tính toán lại cao cửa, bỏ chữ mã cửa bên dưới đi, chọn vào mã cửa góc trên bên phải có thể tự do đổi tên." Đã làm: ô **Đỉnh** (= bậu + cao, gõ đỉnh → cao =
đỉnh − bậu, Core `PartnerOpeningEdits.HeightFromTop`); bỏ dòng "Mã …"; mã cam trên đầu panel bấm → gõ (khả năng chung `QuickPanelWindow.SubtitleEditable` / `SubtitleEdited`)
→ patch `Code` (nền đối tác: mẫu / cỡ / `PartnerOpeningOverride.Code` mới; xref: kiểu hoặc cửa riêng, chặn trùng mã kiểu khác — `XrefDoorEdits.CodeTaken`). Test 2098,
build 2021 + 2025. **CHƯA kiểm trong AutoCAD** (AutoCAD người dùng đang mở; phần chính là WPF) → F 1571–1576. Không đụng panel cửa của tool (`DoorQuickPanel`, mã theo kiểu).

**(09/12, chiều): SỬA Ctrl+V BỘ TRIỂN KHAI KÈM XREF** (nhánh `claude/dan-ctrl-v`) — người dùng: "xử lí vấn đề coppy bản vẽ cùng xref từ file a qua b … yêu cầu coppy
tự do, không lỗi" (ảnh: 5 hình của bộ hiện thêm ở toạ độ file A + nét chú thích dài). Gốc tìm trong nhật ký tool trên máy người dùng: `eWasErased` ở bộ theo dõi — Ctrl+V dán qua
block tạm rồi xóa, danh sách "vừa thêm" có nét trong block đã xóa → bước nhận bộ vừa dán (PR #89) bị bỏ → đồng bộ vẽ lại theo dữ liệu cũ. Sửa: lọc đối tượng còn nằm trong
Model / Layout (`DeployOwners.InLayout`) + lớp chặn thứ hai `AdoptMissedPaste` (bộ dán chưa được nhận → nhận lúc đồng bộ). Thử AutoCAD 2021 riêng trên bản lưu tự động của file
người dùng: bản cũ tái hiện đúng ảnh, bản sửa giữ 262/262 nét + 2/2 khung cắt; dán bằng AutoCAD không tool rồi mở bằng tool cũng nhận đúng. **Chưa kiểm**: Ctrl+V thật bằng tay,
Ctrl+Z sau dán, mini panel trên bộ vừa dán → F 1568–1570. Pitfalls 09/12 ghi cách giả Ctrl+V trong script.

**(09/12): ĐÃ GỘP CHỒNG V VÀO MAIN** — người dùng muốn merge #83 → #88; nhánh `claude/v8-chu-thich` (chứa #83 → #87) được gộp `main` mới (đã có PR #89 chép bộ
triển khai) — chỉ tài liệu xung đột (HANDOFF / plan / CHANGELOG / pitfalls / danh sách F), giữ cả hai bên; code tự gộp, test Core + build 2021 / 2025 chạy lại sau gộp. Merge PR #88
→ #83 → #87 tự thành "merged". Các mục F chờ người dùng thử: 1438–1535 (chồng V) + 1560–1567 (chép bộ triển khai). Việc tiếp theo như mục V8a ngay dưới (**V8b** Tag — nhánh
`claude/v8b-tag` đang làm dở trên máy người dùng, chưa commit).

**(08/12): V8a — DIM QUÉT CHỌN** (nhánh `claude/v8-chu-thich`, PR #88 — XẾP CHỒNG trên `claude/v7c-block-tai-cho` PR #87 ← #86 ← #85 ← #84 ← #83: merge
#83 → #84 → #85 → #86 → #87 → PR này; người dùng: "làm tiếp các kế hoạch V"). Người dùng chốt 5 câu cho cả chặng V8 (spec MỚI `docs/specs/project/annotate-free.md` — bảng
V8-1 → V8-5): Dim = **quét chọn vùng**; sửa tường / cửa thì dim **tự theo, giữ chỗ sửa tay**; Tag = cả quét chọn lẫn bấm từng cái; mẫu ký hiệu bấm từ CAD = tool tự đoán, sửa
trên panel; nét CAD chưa chuẩn hóa = dim được, tag gõ mã tay. **Đã làm V8a**: `TPA_DIM_AUTO` (nút đổi tên **Dim**) quét tường / cửa / cột / block tầng / nét CAD → dim 4 phía
theo UCS, chạy trên bản vẽ trống (không lưới, không tầng), cùng luật xếp hàng đã duyệt (Core `AnnotationRules.FreeDimChains` dùng chung `SideRows`). Bộ dim = dim AutoCAD RỜI
(XData `TPA_DIMSET`, sổ NOD `TPA_DIM_REGIONS`, Core `DimRegion` / `DimRegionRules`); tự theo qua `Services/DimRegionWatcher` → `TPA_DIM_SYNC_AUTO` (chỉ vẽ lại dim đổi, 2–30 ms;
Ctrl+Z một lần lùi cả thao tác) + ⟳ chung; mini panel **Bộ dim** (`TPA_DIM_SET_EDIT`: 4 phía · Đồng bộ ǀ Riêng · Cập nhật · Xóa · ▸ Gốc). Mục 29: dời cả hình + dim giữ nguyên;
ROTATE cả hình + dim → khung dim xoay theo, dim giữ; MIRROR / SCALE → dim giữ nguyên, bộ chuyển Riêng, báo ngắn (không vẽ bộ thứ hai). Mở / Trả block tầng không mất bộ dim; layer
dim khóa vẫn cập nhật; chặn lúc REFEDIT / BEDIT. Hai agent soát (cad-api-reviewer, ui-reviewer) — đã sửa hết mục họ nêu. Test 2083, build 2021 + 2025. **AI đã chạy trong AutoCAD
2021 thử riêng** (5 kịch bản script + LISP): dim tường / nét CAD, quét lại, U, chuỗi tự theo (dời tường, dim sửa tay, dim đã xóa, dời cả hình, U cả chuỗi), lưới 2 trục, UCS xoay
30°, ⟳ sau sửa bằng LISP, ROTATE / MIRROR cả hình kèm dim, layer dim khóa. **CHƯA kiểm**: mọi phần WPF (mini panel Bộ dim + `TPA_DIM_SET_EDIT`, bấm dim → panel, Esc), cửa trên
tường thật, cột, block tầng (Mở / Lưu / Trả), thay bộ dim cũ theo lưới, sửa bằng bảng Properties, REFEDIT, Ctrl+Y, lưu rồi mở lại → F 1507–1535. Giới hạn đã biết (spec "Kết quả
V8a"): tường mới vẽ / tách BR1 không tự vào bộ (quét lại — gộp); xoay hình mà không xoay dim → dim theo phương cũ (đặt UCS rồi quét lại); đường tạo bộ dim theo lưới cũ
(`CreateAnnotations(dims: true)`) hết được gọi, chưa xóa.
**Việc tiếp theo**: **V8b** Tag (quét chọn + bấm từng cái + gõ mã tay cho nét CAD — spec annotate-free mục 2; kèm dọn nhánh dim cũ) → **V8c** mẫu ký hiệu bấm từ CAD + Ghi cos
block mẫu chung → V9 → V2b. Còn chờ người dùng: PR #83 (cột đẩy cả cạnh viền hay chỉ phình chỗ cột); mẫu ký hiệu trục cos với mẫu triển khai có nên độc lập; V7c "bỏ phiên =
Ctrl+Z, không có nút Hủy".

**(07/12): V7c — BLOCK ĐỐI TÁC MỞ TẠI CHỖ** (nhánh `claude/v7c-block-tai-cho`, PR #87 — XẾP CHỒNG trên `claude/v7-chuan-hoa` PR #86 ← #85 ← #84 ← #83:
merge #83 → #84 → #85 → #86 → #87; người dùng: "làm tiếp các kế hoạch V"). Theo V7-1 đã chốt (spec normalize mục 4, viết lại theo bản đã code): nút **Mở xref / block**
(`TPA_XREF_NORMALIZE`) bấm trúng block thường → `TPA_BLOCK_OPEN`: block thành block nhóm loại "đối tác" (`GroupBlockGroups.Partner`, không tầng / lưới, GIỮ TÊN), nội dung về
Model ở toạ độ thật (Cad `PartnerBlockSpaces`, dùng lại `GroupBlockSpaces`); bấm Tường / Cửa / … như nét CAD; **✓ Xong** ở đầu palette (`TPA_BLOCK_DONE`) → đối tượng cũ + thứ
sinh trong phiên nằm trong vùng block về lại block (Core `PartnerBlockRules`). **Bỏ phiên = Ctrl+Z** (AI đổi so với bản nháp "Hủy tự hoàn tác" — mục 29 cấm tool tự undo; cần
người dùng biết). Mở / Xong mỗi việc MỘT bước UNDO (lệnh ghi là lệnh thường; lệnh Session chỉ `EditSync.SendFollowUp`). Block đối tác đứng ngoài mọi đường block tầng
(`GroupBlockPacker.Levels`). **Sửa kèm**: từ khóa `L Làm lại` của 5 bước chuẩn hóa không chạy từ X2 (L = "Last" của AutoCAD) → `X Xóa layer`; `GroupBlockSpaces` giữ thứ tự
trên / dưới khi chuyển đối tượng (`SetRelativeDrawOrder` — cả block tầng). Test 2054, build 2021 + 2025. **AI đã chạy trong AutoCAD 2021 thử riêng** (script + LISP, bản vẽ trắng,
thư mục tạm — cách làm ở pitfalls 07/12): mở / Tường / Cửa / Xong / mở lại / các ca từ chối / xóa bản chèn nguồn / một U cho Mở, một U cho Xong (cả đường qua nút); kèm bước
Tường + Cửa của V7a / V7b. **CHƯA kiểm**: mọi phần WPF (thanh đầu palette, gợi ý "Mở", mini panel Nhóm cửa), bấm chuột thật, triển khai phòng trên block đã chuẩn hóa, chọn xuyên
block tự mở, Nét thấy / Cột / Trục trong block → F 1489–1506 (+ F 1463–1488 của V7a / V7b). Để sau: nét đối tác chưa chuẩn hóa trong block lên hình triển khai; block xoay / tỷ
lệ / lật / động / có thuộc tính / lồng (hiện: báo, EXPLODE rồi chuẩn hóa nét CAD).
**Việc tiếp theo**: **V8** chú thích (Cos / Dim / Tag / Ký hiệu, thư viện pick mẫu CAD) → V9 → V2b — mỗi chặng hỏi người dùng từng câu trước khi viết spec.

**(07/12): V7a + V7b — CHUẨN HÓA MỞ RỘNG** (nhánh `claude/v7-chuan-hoa`, PR #86 — XẾP CHỒNG trên `claude/v5-template-du-an` PR #85 ← #84 ← #83: merge #83 → #84 → #85 → #86;
người dùng: "làm tiếp các kế hoạch V"). Người dùng chốt 4 câu (spec MỚI `docs/specs/project/normalize.md` — bảng V7-1 → V7-3b, lời gốc ở đầu file): block đối tác = tool tự mở tại
chỗ; MỌI bước chuẩn hóa cùng nhịp "click nét để hút layer → quét chọn → chỉ đối tượng trong vùng quét đúng layer"; bước Cửa xử lý đa dạng nhất (cửa block + cửa nét rời, cùng hình
khác mã); hỏi thông số nhóm bằng mini panel + bấm một cửa thì cả nhóm có viền nét đứt cam + nhãn ảo "mã · kích thước" + quét để thêm / bớt cửa. **Đã làm V7a**: 5 lệnh
`TPA_XREF_WALLS / _DOORS / _SEEN / _COLUMNS / _GRID` hỏi quét chọn sau khi hút layer (Cad `Interop/NormalizeScope`, Core `NormalizeLayers`; T = tất cả), chạy thẳng trên nét CAD
của bản vẽ thường; nhóm Chuẩn hóa trên tab Vẽ còn 7 icon; thanh "Đang chuẩn hóa" ở đầu palette (✓ Xong · Dọn ngoài vùng · ✕ Hủy — `Views/NormalizeBar`, style chung
`Tpa.HeaderChip`); `TPA_XREF_SCOPE` chỉ chạy trong tab xref của phiên (lệnh xóa nét). **Đã làm V7b**: bước Cửa viết lại (`WallCommands.FromPartnerDoors`) — ứng viên = bản chèn block
+ cụm nét rời sát nhau ≤ 50 mm (Core `XrefDoorClusters`), tự chia nhóm theo mẫu + bề rộng + bề sâu, thông số từ sổ mẫu (Core `XrefDoorGroups`: Build / Toggle / SetKind / SetSize /
SetCode / Resolve / Remember), duyệt bằng GetPoint (bấm cửa = chọn nhóm; bấm chỗ trống rồi quét = thêm / bớt; B bỏ qua; Enter nhận) + mini panel `DoorGroupPanelHost` (đổi ô chạy
ngay trong lúc lệnh đứng ở lời nhắc — chỉ đổi dữ liệu nhóm + hình tạm). Test 2026, build 2021 + 2025. **CHƯA chạy trong AutoCAD** (AutoCAD của người dùng mở suốt phiên) — F 1463–1488;
chỗ dễ sai nhất cần người dùng thử: nút Nhận trên panel (gửi từ khóa `_Accept` vào lời nhắc), gõ số trong ô panel lúc lệnh đang chờ, chữ nhãn ảo (MText hình tạm).
**Việc tiếp theo**: **V7c** block mở tại chỗ (spec normalize mục 4 — hướng đã tìm hiểu: "nhận" block đối tác thành block nhóm loại riêng rồi dùng lại `GroupBlockSpaces.Open` /
đóng; phải loại block này khỏi các đường theo tầng: `GroupBlockPacker.EditingLevels` / `Unpack`, gợi ý "Block tầng · Sửa", `TPA_GROUP_EDIT / _SAVE`; Hủy = Ctrl+Z thay vì tự hoàn
tác; kiểm phần ghi bản vẽ bằng accoreconsole trên bản sao) → V8 → V9 → V2b (mỗi chặng hỏi người dùng từng câu trước).

**(07/12): V5 — TEMPLATE DỰ ÁN** (nhánh `claude/v5-template-du-an`, PR #85 — XẾP CHỒNG trên `claude/truc-cos-dong-bo` PR #84 ← PR #83: merge #83 → #84 → V5;
người dùng: "làm tiếp các kế hoạch V"). Người dùng chốt 4 câu (spec free-drawing mục "V5" — bảng V5-1 → V5-4 + phần AI tự chốt + "Kết quả V5"): template nằm TRÊN MÁY, danh sách trên
tab Dự án (bấm tên → bảng tick nhóm → Nạp); nhóm thứ 8 "Bảng cao độ" bỏ tick sẵn; kiểu trùng mã lấy template, kiểu khác của bản vẽ giữ; thư viện trên máy đi theo nhóm, chỉ THÊM.
Đã làm: Core `Project/ProjectTemplates` (8 nhóm, danh sách bản ghi ĐÓNG — bản ghi riêng từng file / thông tin dự án / lưới không vào template; gộp theo mã; `Defaults` = Gốc; bản sao
lưu khôi phục đúng), thẻ **Template dự án** trên tab Dự án (Lưu / Nhập / Gốc, danh sách + icon Xuất / Xóa, dòng "Trước lần nạp"), bảng tick `TemplateGroupsDialog`, lệnh
`TPA_TEMPLATE_SAVE` + `TPA_PROJECT_IMPORT / _EXPORT / _RESET` (giữ tên; file .tpaproj cũ vẫn nhập được). Nạp KHÔNG vẽ lại, chỉ ghi bản ghi đổi trong một giao dịch, tự sao lưu trước.
Test 2005, build 2021 + 2025. **CHƯA chạy trong AutoCAD** (bảng giữa màn hình + hộp chọn file không chạy được bằng script) — F 1450–1462. Để sau: phím tắt / thói quen cá nhân không
còn đi theo file; mẫu ký hiệu gắn dự án (`LevelMarkerBlock`, `SectionCutBlock`) chưa theo template; bản sao lưu cũ không tự dọn.
**Việc tiếp theo (chặng V còn lại, mỗi chặng hỏi người dùng từng câu trước khi viết spec):** V7 chuẩn hóa mở rộng (xref / block / nét CAD — câu còn mở: block sửa bằng BEDIT hay
REFEDIT) → V8 chú thích (Cos / Dim / Tag / Ký hiệu, thư viện pick mẫu CAD) → V9 Thống kê / Xuất bản (khung tên lấy thông tin dự án) / Đối tác; V2b từ khóa `[Lưới/Nét]` (chờ thử chữ
có dấu trong AutoCAD). Còn chờ người dùng trả lời: PR #83 cột đẩy CẢ cạnh viền hay chỉ phình quanh cột; mẫu ký hiệu trục cos và mẫu của bộ triển khai chung hay độc lập.

**(07/12): TRỤC COS ĐỒNG BỘ MỌI NƠI** (nhánh `claude/truc-cos-dong-bo`, PR #84 — XẾP CHỒNG trên `claude/vien-bao-cot` PR #83: merge #83 trước; ảnh mini panel
Trục cos "khi đổi mẫu thì báo lỗi sửa" + "chưa chuẩn hóa layer"; lời người dùng: "fix lỗi sau đó đồng bộ về mọi mặt trục cote này với trục cote triển khai phòng nhanh và toàn bộ
tool liên quan tới trục cote"). **Gốc lỗi** (tái hiện trong AutoCAD thử riêng): thuộc tính đã xóa còn trong `AttributeCollection` → `eWasErased` ở lần sửa / đồng bộ kế sau khi đổi
mẫu → `ToolBlocks.LiveAttributes` / `SameAttributes` + test quét `AttributeLoopRepoTests` (bài học pitfalls 07/12). **Đồng bộ** (spec free-drawing "Trục cos đồng bộ mọi nơi", bảng so
4 mặt): mọi nét trục cos kể cả ±0.000 một layer trục (`LevelAxisRules.LineRole`; nét ±0.000 bản cũ tự chuyển một lần khi sửa / ⟳ — `LevelAxis.LayerVersion`); MỘT mẫu ký hiệu cos cho
cả bản vẽ, hai chiều (`Services/LevelMarkSharing`: panel trục cos ↔ mục "*" mọi bộ triển khai ↔ mặt cắt / mặt đứng công trình; bộ mới / trục đầu tiên lấy mẫu đang dùng); mặt cắt /
mặt đứng công trình bỏ ▽ cũ + chữ tên rời, dùng block mẫu chung lồng trong khung. Test 1965, build 2021 + 2025. **AI đã chạy trong AutoCAD 2021 thử riêng** (script + bộ thử tạm, không
đụng AutoCAD của người dùng): hết lỗi sau đổi mẫu / bật tắt ký hiệu / kéo grip; ±0.000 lên A_Grid; bản cũ chuyển layer khi ⟳; đổi mẫu ở trục cos → 8 ký hiệu mặt cắt phòng + mặt cắt công
trình đổi theo; đổi ở ký hiệu cos của bộ → trục cos + mặt cắt công trình đổi theo; bộ mới lấy mẫu đang dùng. Chưa kiểm bằng tay (bấm panel thật, Ctrl+Z, nhìn hình) — F 1442–1449.
Để sau: Ghi cos mặt bằng `TPA_LEVELMARK` chưa dùng block mẫu chung; ký hiệu cos trong khung mặt cắt công trình chưa có mini panel riêng; bản vẽ đang lệch mẫu từ trước không tự gộp
(lần đổi mẫu kế tiếp sẽ gộp). Thấy nhưng KHÔNG sửa (ngoài phạm vi): mỗi lần đóng AutoCAD log ghi "Lỗi khi dừng module walls" (`TransientPreview.Clear` lúc Terminate).

**(07/12): VIỀN BAO TRỌN CỘT** (nhánh `claude/vien-bao-cot`, PR #83, nền main sau PR #82 + bản 0.3.8; ảnh MẶT BẰNG PHÒNG P4 file KIMTON_T3 "sửa lỗi viền
bao"). Gốc: cạnh phòng chạy dọc mặt CỘT không có tường → nới 0 → viền bẻ vào cắt ngang cột (lần sửa thứ hai về viền gặp cột → sửa mọi ca, bảng ở spec room-deploy "Ghi chú ảnh
thử 06/12"). Core `DeployWallFaces` nhận khối cột (+ tường vùng tự do đã giáp cạnh đo theo hình thật), `DeployMarkupRules.Cover` (bảo đảm cuối: cột giáp phòng nằm trọn trong viền, dời cả cạnh),
`RoomDeployRules.WallFaces` = một chỗ gom cho hình triển khai + nét đứt mặt bằng gốc; dấu `|vien0612` chỉ cho bộ có cột quanh phòng. Đã chạy lõi trên dữ liệu thật 4 phòng của
KIMTON_T3 (đọc bản sao bằng accoreconsole): P4 ra tứ giác sạch, P2 hết cắt cột (cạnh trên dời ra 149), P1 / P3 lệch ≤ 18 mm. `cad-api-reviewer` đã soát (sửa: tường vùng tự do dài không kéo viền, nếp gập ngược, trần 1500 mm cho khối). Test 1954, build 2021 + 2025; chưa chạy AutoCAD
(AutoCAD của người dùng đang mở) — F 1438–1441.

**(08/12): CHÉP BỘ TRIỂN KHAI SANG BẢN VẼ KHÁC** (nhánh `claude/chep-trien-khai`, PR #89, nền main 0.3.8; ảnh KIMTON — "copy bản vẽ triển khai, mặt bằng xref
→ bung XCLIP, bản vẽ nhảy lung tung"). Gốc 1: ngăn `ACAD_FILTER` liên kết lỏng → Ctrl+C bỏ khung cắt; nay chặt (`ClipFilters`, file cũ nâng khi ⟳ / lần đồng bộ đầu phiên).
Gốc 2: neo dán sang mang toạ độ + handle bản vẽ cũ → đồng bộ vẽ lại sai chỗ, dời nhầm khung; nay bộ vừa dán được nhận đúng chỗ, không vẽ lại (`AdoptPasted`, Core
`DeployCopies.Rebase`); file chưa nâng → vẽ lại tại chỗ dán. Đã thử AutoCAD 2021 thử riêng (bản cũ tái hiện lỗi, bản sửa đạt) — spec room-deploy "Chép bộ triển khai sang bản vẽ
khác". Lượt 2 (09/12): phòng dán cùng — bộ triển khai đọc phòng theo chỗ tag (`RoomPose`, dùng chung module Nội thất), tag chép / dán → nét len / phào / trần
dời theo (Core `RoomRules.MapPose`). Test 1945, build 2021 + 2025, AutoCAD 2021 thử riêng chạy lại 2 kịch bản đạt; chờ người dùng F 1560–1567. Nhánh V8b `claude/v8b-tag` (chưa commit
trên máy) không đụng tới.

**(06/12): KÝ HIỆU TRỤC COS HAI ĐẦU + GIÓNG** (nhánh `claude/truc-cos-ky-hieu`, PR #82, nền main sau PR #81; ảnh trục cos). Người dùng chốt 3 câu (spec free-drawing
câu V4-4b + "Ký hiệu trục cos hai đầu + gióng"): ký hiệu = CÙNG block cos triển khai (`LevelMarkTemplates`, COS + TEN, tên dưới vạch, bỏ chữ tên rời); hai đầu bật / tắt theo
phía cho mọi trục cos (Core `LevelAxisMarks`, NOD `TPA_LEVEL_AXIS_LOOK`) + "Riêng" từng trục; trục mới chỉ đầu trái; kéo grip đầu → các đầu thẳng hàng chạy theo (`LevelAxisAlignment`,
EditSync `TrackCurves` + `TPA_LEVEL_AXIS_SYNC_AUTO`), khóa gióng / tick lại = về hàng, nét đứt gióng khi chọn. Trục bản cũ tự chuyển khi sửa / ⟳ (giữ ký hiệu đầu phải). Test 1940,
build 2021 + 2025; chưa chạy AutoCAD — F 1429–1437.

**(06/12): KHÓA GIÓNG LẠI + BÓNG TRỤC THEO PHÍA** (nhánh `claude/bong-truc-theo-phia`, nền `claude/v6-trien-khai`; ảnh mini panel trục A). Tick lại Khóa gióng → đầu
trục về đường gióng gần nhất của các đầu cùng phía rồi khóa (`GridEndAlignment.Realign`); hàng "Bóng" Trên / Dưới (Trái / Phải) ở lớp ngoài panel = mọi trục cùng phía
(`GridSystem.BubbleSides`, Core `GridBubbles`), ▸ Nâng cao gạt Cùng phía | Riêng (bóng riêng một trục). Bỏ ô "Bóng hai đầu" + ô chọn "Bóng trục" của panel. Spec grid-v2
"Khóa gióng lại + bóng trục theo phía". Test 1915, build 2021 + 2025; chưa chạy AutoCAD — F 1424–1428.

**(06/12): V6 — TRIỂN KHAI TỰ DO** (nhánh `claude/v6-trien-khai`, nền V4 PR #79 — merge #75 → #76 → #77 → #78 → #79 → V6). Người dùng chốt 8 câu
(spec free-drawing "V6" + "Kết quả V6", ADR-0027): **mặt bằng đã quét** (`PlanScans`, NOD `TPA_PLAN_SCANS`; 2 góc → tầng / cos → điểm gốc; khung mặt bằng tầng cũ tự là bản quét);
mặt cắt / mặt đứng bấm nhiều điểm (cắt gãy, `SectionPaths`) → chọn mặt bằng → cấu kiện dời theo gốc + nét đối tác theo layer đã pick (`RawPlanSolids`); nút **Mặt bằng** (mini panel tick
kịch bản trong lúc hỏi điểm, `ScenarioView.PlanScanId`); **bỏ bảng Triển khai phòng** → panel Thiết lập bộ từ mini panel ký hiệu hướng nhìn (`TPA_ROOM_DEPLOY_SETTINGS` / `_APPLY`,
cùng ViewModel bảng cũ), quản lý mẫu trên tab; trích đoạn không hỏi. Sửa theo ảnh thử: lưới vẽ nhanh bấm trục không ra mini panel — block neo không ghi `Own` (F 1421); Quét lưới quét cả lưới cũ + nét mới → nhập chung vào lưới đó, nối dãy (`GridCurves.Absorb`, F 1422); nét xiên → nhóm cùng khối với nhóm cắt nó, bóng thẳng hàng, tên theo dãy gần cùng phương (F 1423). Test 1897, build 2021 + 2025; chưa chạy AutoCAD — F 1403–1420. Để sau: xem "Kết quả V6" dòng cuối.
**Tiếp: V5** (theo lộ trình spec mục 8).

**(06/12): V4 — TRỤC & COS MỚI** (nhánh `claude/v4-truc-cos`, nền V3 PR #78 — merge #75 → #76 → #77 → #78 → V4). Người dùng chốt 5 câu (spec free-drawing
"V4 — Trục & Cos" + "Kết quả V4", ADR-0026): mỗi lưới độc lập (`PlacedGrid.Own`, mini panel Đồng bộ | Riêng, lưới cũ giữ Đồng bộ); **Vẽ lưới** bảng gọn (khoảng + tên đầu,
Mẫu ★) → bấm điểm gốc (`TPA_GRID_QUICK`); ★ Lưu trên panel → thẻ lưới đã lưu trên tab (`TPA_GRID_SAVE` / `TPA_GRID_PLACE`, thư viện trên máy); trục độc lập + "Cả dãy" + dim ảo
Tab; **trục cos** bấm 2 điểm (`TPA_LEVEL_AXIS`, T chọn tầng) + mini panel tên / cos / Đồng bộ | Riêng, theo Bảng cao độ; bỏ LT / XT + khối Mặt bằng các tầng. Test 1874, build
2021 + 2025; chưa chạy AutoCAD — F 1387–1402. Để sau: đối tác đổi tên trục lưới Riêng vẫn vào lưới chung, đoạn thò tự khớp dim chỉ lưới chung, trục cos COPY theo Bảng cao độ
sau lần sửa đầu, grip nhiều lưới Riêng chậm. **Tiếp: V6** (Triển khai).

**(06/12): V3 — MINI PANEL HAI LỚP** (nhánh `claude/v3-mini-panel`, nền V2 PR #77 — merge #75 → #76 → #77 → V3). Người dùng chốt 2 câu: lệnh sửa
kiểu AutoCAD chỉ ở hàng Sửa của tab (panel bỏ nút trùng); panel = lớp ngoài ô hay đổi + "▸ Nâng cao" (`PanelMore`, nhớ đóng / mở). Tường / cửa / phòng làm hai lớp; ⚙ kiểu mở được
lúc vẽ (`CommandResume`, đóng bảng là vẽ tiếp); 15 nút tab (kiểu, loại cửa, lanh tô, thay / dời / lật / xóa cửa, cập nhật phòng, theo lưới) vào panel / phím T. Spec free-drawing
"Kết quả V3". Test 1855, build 2021 + 2025; chưa chạy AutoCAD — F 1377–1386.

**(06/12): V2 — THANH ICON 7 Ô** (nhánh `claude/v2-thanh-icon`, nền V1 `claude/v1-go-rang-buoc` PR #76 — merge #75 → #76 → V2). Thanh icon:
Dự án · Trục & Cos · Vẽ · Triển khai · Thống kê · Xuất bản · Đối tác. Nút của 3 tab ghép sinh từ bảng Core `CommandPlacements` (test repo: 160 lệnh, mỗi lệnh đúng một chỗ), Host dựng
bằng `TPArch.UI.Shell.CommandBar`; khối có danh sách qua `ITpaHost.AddPaletteSection`, nút sáng / tắt qua `AddCommandState`. Bỏ ô tầng + Quy trình + view tab cũ. Kết quả + tự chọn:
spec free-drawing "Kết quả V2". Test 1844, build 2021 + 2025; chưa chạy AutoCAD — F 1367–1376. Từ khóa `[Lưới/Nét]` để V2b (thử chữ có dấu trước). **Tiếp: V3.**

**(06/12): V1 — GỠ RÀNG BUỘC "phải tạo … trước"** (nhánh `claude/v1-go-rang-buoc`, nền nhánh kế hoạch `claude/ve-tu-do-plan` PR #75). Mặt cắt / mặt đứng /
ghi cos chạy khi chưa có tầng (`ProjectRules.EffectiveLevels`, cos tự do `LevelMark.LevelId` rỗng), cột / dầm theo lưới + vẽ trục khi chưa có lưới → tự do / bảng lưới, đặt phòng
trên nét CAD (`Editor.TraceBoundary`), chuẩn hóa xref không cần tầng, sửa trục lưới không nhận → GIỮ hình (cờ Hand). Bảng kết quả + phần để V2 / V6 / V8 / V9: spec free-drawing
mục 5. Test 1826, build 2021 + 2025; chưa chạy AutoCAD — F 1360–1366. **Tiếp: V2** (thanh icon 7 ô).

**(06/12): KẾ HOẠCH QUY HOẠCH LẠI TOOL — VẼ TỰ DO, VẼ NHANH (chặng V0, chỉ tài liệu)** (nhánh `claude/ve-tu-do-plan`). Người dùng chốt 9 câu →
spec `docs/specs/ui/free-drawing.md`, ADR-0025, AGENTS mục 34 (vẽ trước định nghĩa sau; thông tin dự án chỉ là gợi ý; tab = nút tạo, mini panel = sửa, dòng lệnh `[Lưới/Nét]`;
thanh icon 7 ô). **Việc tiếp theo: V1 — gỡ ràng buộc** (spec mục 5: ~25 chỗ "chưa có … trước" + `GridAxisSync` từ chối → kéo về + tầng bắt buộc); rồi V2 → V3 → V4 → V6
→ V5 → V7 → V8 → V9, mỗi chặng một PR. PR #74 (`claude/xclip-xref`, dim hướng gần hơn + đường dẫn xref) vẫn chờ người dùng thử / merge.

**(04/12, lượt 8 — ảnh "Không thấy file xref …\Temp\ABC_MB_T1_XREF.dwg", "thống nhất file tổng và file xref load vào, đúng đường dẫn")** (nhánh `claude/xclip-xref`).
Gốc: `Database.Filename` của file tổng sau khi AutoCAD lưu tự động = file `.sv$` trong Temp (thấy `ABC_HOUSE_1_18543_….sv$` 16:31) → xref tương đối tính từ Temp. Mọi lệnh xref
giờ tìm file qua MỘT chỗ `TPArch.Cad.AutoCAD.Interop.XrefFiles.Locate` (file AutoCAD đang nạp = database xref → đường dẫn lưu tính từ `Document.Name` → `FindFile`):
mở tab chuẩn hóa, ghi sửa cửa vào xref, bộ dữ liệu chung (`ProjectShareStore.PathOf` dùng `Document.Name`). Build 2021 + 2025; chưa chạy AutoCAD — F 1353.

**(04/12, lượt 7 — "bổ sung dim lớp trong cùng … dim nét tường, thấy, cửa, ưu tiên hướng gần hơn")** (nhánh `claude/xclip-xref`). Hỏi 1 câu → mặt bằng
chiếu ra HÀNG NGOÀI VIỀN. Core: `PlanDims.Stations` nhận mọi cửa + mép gấp khúc (`RoomDeployRules.PlanJogs`, tới mặt vữa) theo phía gần hơn; mặt cắt `SeenEdgeStations` (mép đứng
thấy) + cửa / nét gần trần → hàng trên (`topXs`, hàng trên không chép hàng dưới), cao cửa thấy → trái / phải theo phía cửa. Test 1838, build 2021 + 2025; chưa chạy AutoCAD — F 1351–1352.

**(04/12, lượt 6 — ảnh ABC "FIX LỖI MC": mặt cắt B sàn / trần dừng hụt, khe với tường cắt)** (nhánh `claude/xclip-xref`). Gốc: biên phòng
dò theo `RoomRules.FaceLines` = trục ± nửa bề dày TRUNG BÌNH — với tường vùng tự do xref (`a20d1397`, mặt trong ngang 108199,7, mặt ngoài xiên) ra nét xiên lệch vào phòng
0–140 mm; mặt cắt lấy sàn / trần / dim theo biên phòng, tường cắt theo hình thật → hở khe. Sửa: `FaceLines` của tường `IsFree` = đường bao thật. Biên phòng ABC dò lại bám
108199,7 + bậc 200 góc cột. Người dùng cần Cập nhật phòng rồi ⟳ triển khai. Test 1836, build 2021 + 2025; chưa chạy AutoCAD — chờ F 1350.

**(04/12, lượt 5 — "cột mb lòi ra khỏi tường mà kc k thấy", bản vẽ ABC)** (nhánh `claude/xclip-xref`). `SectionCutter.Build`: vật che (tường) che khối theo độ sâu nhỏ nhất
của PHẦN đáy tường trong dải trạm của khối (`DepthIn`), không lấy điểm gần nhất của cả tường — tường xiên / bậc của ABC (`a20d1397`) che mất cột `693f1da4` nhô 52 mm. Kiểm bằng dữ
liệu xref ABC: cột nhô hiện đủ cao, cột nằm trong tường vẫn ẩn. Test 1835, build 2021 + 2025; chưa chạy AutoCAD — chờ F 1349 (+ 1344–1348).

**(04/12, lượt 4 — ảnh thử KIMTON: mặt cắt B tường cắt đè cửa / trần, "ngón" viền, hatch tường xuyên cột + yêu cầu khử nét khuất)** (nhánh `claude/xclip-xref`).
(1) Core `RoomDeployRules.HideBehindCuts` (cuối `Section`): khối cắt lồi (tường / vữa / cột / dầm / sàn / lanh tô) che nét thấy, cửa thấy, đồ, len / phào, lớp sàn / trần, hatch ty treo — polyline bị che thành
polyline hở, giữ nét đo; nút "Nét khuất" panel viền (`HiddenLinePart`, mặc định ẩn) → phần bị che + cột / dầm sau tường = nét đứt; (2) `RemoveDuplicateLines` gộp nét thẳng hàng cùng cấu kiện
(`MergeCollinear`); (3) `Straighten` bước (0) lấp khe hẹp ≤ 600 thọc vào phòng (cột nhô); (4) `WallColumnCut.SameLevel`: một bên mã tầng tạm `legacy-level-…` = cùng tầng (xref KIMTON: 53 tường
mã tạm, 20 cột mã thật). Test 1834, build 2021 + 2025; chưa chạy AutoCAD — chờ F 1344–1348.

**(04/12, lượt 3 — người dùng thử PR #74: "DIM LỖI", đường bao gãy, nét cột đâm xuyên sàn)** (nhánh `claude/xclip-xref`). (1) `RoomGeometry.AxisAngle` = phương có
TỔNG chiều dài cạnh lớn nhất (không còn theo một cạnh dài nhất xiên 1,13°); (2) `DeployMarkupRules.Straighten`: bậc + tường xiên ≤ 10° gộp thành MỘT cạnh song song tường (thay
luật 27/11 kéo về phương chính); (3) mặt cắt: tường cùng tầng là vật che (`SectionCutter.Build(occluders:)`) — cột / dầm sau tường không ra nét thấy; nét thấy cắt ở `seenTop`
(đáy trần, không trần → đáy sàn trên). Test 1829, build 2021 + 2025; chưa chạy AutoCAD — chờ F 1341–1343.

**(04/12, lượt 2): mặt bằng triển khai trên xref thiếu bản chèn "InvalidInput"** (nhánh `claude/xclip-xref`). Gốc: đường bao phòng còn cạnh 0,0014 mm / đỉnh gần thẳng hàng →
XCLIP từ chối. Sửa: Core `DeployMarkupRules.Tidy` cuối `BoundaryOutline` + `Clip` sai số 0,5 mm. Test 1826, build 2021 + 2025; AI dựng lại đường bao mọi vùng của xref ABC trong test tạm — chưa chạy AutoCAD, chờ F 1340.

**(04/12): triển khai phòng mặc định không vẽ mặt bằng lát sàn** (nhánh `claude/khong-lat-san`, thay PR #70 người dùng đã đóng). Bộ mới: bỏ chọn sẵn kịch bản
lớp phủ sàn (`RoomDeployDialogViewModel.UncheckTemplates`) cả bấm nhanh lẫn bảng; bộ đã có giữ nguyên. Build 2021 + 2025; chờ F 1339.

**(03/12): BỘ DỮ LIỆU CHUNG file tổng + xref** (nhánh `claude/du-lieu-chung`, PR #72; spec `docs/specs/project/project-share.md`). Lượt 3 (người dùng thử KIMTON_T3:
lưới chuẩn hóa không được nhận, không cập nhật hai chiều; chốt lại: đồng bộ CHỈ ghi thông số, mọi cập nhật báo → bấm, không vẽ lại / không chép đè): bỏ đồng bộ ngầm + vẽ lại,
mục mặc định không vào bộ, giờ sửa ghi cùng lệnh (`EnvelopeStore` → `ProjectShareRules.Touch`) + theo dõi trong phiên (`Clock`), nhận bộ / chuẩn hóa xref chỉ điền mục chưa có,
kiểu gộp theo mã, icon đề xuất nhận lưới đã vẽ khi thông tin lưới trống. Test 1822, build 2021 + 2025. AI không chạy AutoCAD — chờ F 1330–1338 (viết lại).

**02/12, Codex: SỬA LỖI BUILD TRÊN PR #69.** Check `release` báo CS1503 do hàm flush còn gọi overload `Database` đã bị xóa trong lần sửa trước. Đã khôi phục helper dùng dưới `Document.LockDocument`; chưa chạy lại build / test / AutoCAD, chờ CI trên commit mới.

**02/12: SỬA LỖI eLockViolation KHI CẬP NHẬT XREF** (PR #69, nhánh `claude/xref-mini-panel`). Ảnh người dùng cho thấy cách ghi trực tiếp bằng `XrefFileLock` thất bại (`eLockViolation`), AutoCAD tiếp tục báo `eInvalidInput`. Đã đổi sang lấy `GetXrefDatabase(false).Filename`, mở đúng file nguồn thành document, ghi / lưu / đóng theo luồng cũ rồi tải lại xref. Người dùng tự thử F 1305–1316 sau khi CI xanh.

**02/12 (lượt trước, nay đã sửa tiếp):** xử lý đường dẫn Temp bằng `GetXrefDatabase(false).Filename`, nhưng khóa ghi trực tiếp xref bằng `XrefFileLock` gây `eLockViolation` khi người dùng thử; xem nhật ký phiên kế tiếp. Cách ghi trực tiếp này đã bỏ.

**(03/12): file tổng MỚI không nhận xref khi triển khai phòng** (nhánh `claude/xref-tang-moi`, sửa lỗi theo người dùng). Gốc: xref chưa nhớ tầng ở file tổng →
tường xref giữ mã tầng của dự án trong xref, khác mã tầng file tổng → dò phòng / triển khai lọc theo tầng bỏ hết (mở tab xref chọn tầng thì mới khớp). Sửa: Core
`XrefModelRules.LevelMap` (cùng mã → cùng tên → cùng cao độ → file tổng một tầng; không khớp / file tổng chưa lưu tầng / mã tầng lạ = mọi tầng — lượt 2 sau file thử KIMTON_T3), `XrefModels` đọc tầng dự án của xref + file tổng. Test 1810, build 2021 + 2025;
AI không chạy AutoCAD (người dùng tự thử F 1326).
Lượt 3 (người dùng thử trên nhánh `claude/du-lieu-chung` — chưa có bản sửa này — ảnh: bộ P1 tự dựng tường 6420 × 2100, "khắc phục triệt để"): tầng đã nhớ của xref chỉ dùng khi file
tổng còn tầng đó (`XrefModelRules.RememberedLevel`), còn lại tự suy; phòng nằm trên xref có tường tool → KHÔNG hỏi / dựng tường tool (`ViewRenderer.OnXref`). Nhánh này đã gộp vào
`claude/du-lieu-chung` để người dùng thử một nhánh. Chờ F 1326–1328.

**02/12, lượt 2: MẶT BẰNG TRÍCH ĐOẠN = CHÍNH XREF + COPY CỤM HÌNH TRIỂN KHAI** (cùng nhánh `claude/xref-mini-panel`, PR #69; 3 yêu cầu của người dùng). Nhóm `XREF:` chèn
THẲNG bản chèn xref + XCLIP (bỏ block bọc `TK_XREF_`; `XrefModels` bỏ qua bản chèn có thẻ `TPA_REPR`). COPY / dán cụm có viền → bộ RIÊNG: Core `DeployCopies`, `RoomDeploy.Views` / `AnchorHidden`,
Project `DeployCopyReader` (nhận sau lệnh, qua `TPA_ROOM_DEPLOY_SYNC`); neo chép trùng mã không còn giành nét; panel Viền mở cả khi viền ngoài khung tên (`SheetService.NoFrame`).
Test Core 1809, build 2021 + 2025. Người dùng nói TỰ THỬ — AI chưa chạy AutoCAD; chờ thử F 1317–1325. Chưa làm: bản chép xoay / lật = nét tự do (không có panel viền); xref chèn hai lần.

**02/12: MINI PANEL CHO CẤU KIỆN XREF trên hình triển khai + nút Cập nhật xref** (nhánh `claude/xref-mini-panel`; người dùng: "tận dụng hết các chức năng triển khai phòng đã làm
trước đó vào mặt bằng chuẩn hóa", chốt 1 câu — spec xref-normalize "Sửa cửa xref từ hình triển khai"). Core `XrefDoorEdits` (sửa cửa chờ ghi, nhớ ở file tổng `XrefNormalizeEntry.DoorEdits`, áp khi đọc xref;
dò cửa / tường dưới con trỏ), Project `ProjectCommands.XrefDoors` (`TPA_XREF_UPDATE`, `TPA_XREF_PICK`), dùng chung `PartnerOpeningPanelHost`; Walls `WallModelEditor`. Hình trần / lát sàn trên xref vẽ từ dữ liệu.
AI thử AutoCAD 2021 (bấm cửa mặt cắt + mặt bằng, đổi loại, Cập nhật xref, Sửa trong xref cửa + tường, Xong). Chờ thử F 1305–1316. Còn: tường / cột sửa phải qua tab xref; X6.

**02/12: SỬA TỰ DO — tool không hoàn tác thao tác của người dùng** (nhánh `claude/sua-tu-do`, làm tiếp trên X5 / PR #67 chưa merge; AGENTS mục 29 "Tự do tuyệt đối", spec walls/wall-loose
"Sửa tự do"). Core `WallRegionFree` (hình bất kỳ → tường tự do / tường chuẩn + kiểu tự tạo; xóa, chép vùng), `WallFree.Reshape` (cửa, vữa), `WallFreeCut`, `WallRegions.FinishLines` (vữa một nét
liền), `WallTypeRules.ForEdited`; Walls `SyncRegions / SyncTouched / Rehost`, `WallRenderer.KeepDoor / HandEdited`; Components `ComponentShapes` (cột theo hình block động / SCALE). Gốc ảnh "block động thành
block thường": `ColumnRenderer.Update` gán lại block tiết diện. Người dùng nói TỰ THỬ — AI chưa thử AutoCAD; chờ thử F 1291–1304. Còn trả về như cũ: lưới trục (MIRROR, tên trống), chữ ký hiệu
đường cắt sai, xóa riêng hatch tường (vẽ lại khi tường đó đổi).

**02/12: X5 — TRIỂN KHAI TRÊN FILE TỔNG ĐỌC XUYÊN XREF** (nhánh `claude/xref-x5-trien-khai`, làm tiếp trên `claude/xref-pham-vi` / PR #66 chưa merge). Cad
`Interop/XrefModels` (tường / cột / dầm / sàn trong xref → toạ độ file tổng, tầng theo xref) dùng cho dò phòng, triển khai phòng, mặt cắt, 3D; mặt bằng phòng = xref bọc block
`TK_XREF_` + XCLIP (nhóm `XREF:`); dò phòng: mặt cột xref + khe thẳng hàng ≤ 1200 tự khép (`RoomRules.CloseGaps`); XCLIP bỏ đỉnh trùng. Code + AI thử AutoCAD 2021; chờ thử
F 1284–1290. Tiếp: X6 (chuẩn hóa lại 1 chạm), mini panel cấu kiện trên hình triển khai → mở tab xref.

**02/12: chuẩn hóa xref lượt 5 — 7 ảnh thử file có TƯỜNG XIÊN** (cùng nhánh `claude/xref-pham-vi`, PR #66). `WallTrace`: tường dày kéo qua chỗ giao khi
đổi bề dày ở đó (`ThroughJunction`), chỗ giao xiên tính theo góc (`Slant`), hai mặt gần song song (≤ 0,7°) thành một tường (`Skewed`); `DoorSamples.OpenFace` (khuôn sát mặt kia), `Skew` (nắn block lệch ≤ 2°);
`XrefDoors`: nối khe lệch hướng ≤ 1,1° + khe phải trống + kéo tới vùng tự do, `FitsSegment`, kiểu riêng theo bề sâu mẫu. Code + AI thử AutoCAD 2021 (21 / 21 cửa); chờ thử F 1277–1283.

**02/12: chuẩn hóa xref lượt 4 — PHẠM VI + 5 ảnh thử X4** (nhánh `claude/xref-pham-vi`, làm tiếp trên `claude/xref-x4-cot-truc` / PR #65 chưa merge).
Nút Phạm vi (`TPA_XREF_SCOPE`, Core `XrefScope` — khung / đa giác, xóa vật nằm trọn ngoài); `WallTrace`: vùng hatch không nét bao bỏ, ô nét ≥ 90 % hatch, trừ dải tường khỏi vùng
theo nét, vùng có lỗ cắt qua lỗ (`SplitHoles`), đỉnh đúng lưới; cửa sổ đối tác: mẫu sát mặt + vị trí trong tường (`FromPlanFrame(…, out placement)`). Code + AI thử AutoCAD 2021;
chờ thử F 1270–1276. Tiếp: X5.

**02/12: chuẩn hóa xref X4 — CỘT + TRỤC** (nhánh `claude/xref-x4-cot-truc`, làm tiếp trên `claude/xref-luoi-1mm` / PR #64 chưa merge). Nút Cột
(`TPA_XREF_COLUMNS`, Core `XrefColumns` — nét trong block được) + Trục (`TPA_XREF_GRID`, Core `XrefGrid` — tên theo bóng, nhóm kéo tới trục xiên); Xong → lưới chung
file tổng. Code + AI thử AutoCAD 2021; chờ thử F 1263–1269. Tiếp: X5 triển khai trên file tổng đọc xuyên xref; còn: cột hình lạ, gộp lưới khác (X6), cửa / sửa hình tường vùng tự do.

**02/12: chuẩn hóa xref lượt 3** (nhánh `claude/xref-luoi-1mm`, sau bản 0.3.6). 4 ảnh thử: tường gãy khúc hỏng sau bước Cửa (BridgeGap lấy nhầm tường xa → giờ tường
gần nhất), cửa sổ thiếu nét (nét mặt tường qua ô cửa bị xóa → giờ thành nét thấy), dim 2599,9 / 382,2 → lưới 1 mm (Core `UnitGrid`, `LineSnap` bước 2b, `XrefDoors.RoundToGrid`),
nét tim luôn ẩn (`Visible = false`, ADR-0021 bổ sung 02/12). Code + AI thử AutoCAD 2021; chờ thử F 1257–1262. Còn: cửa / sửa hình tường vùng tự do, cửa sổ nét rời không block,
X4 cột + trục.

**01/12, lượt 2: NẮN NÉT ĐỐI TÁC + NÉT THẤY + 5 việc chung của tường** (nhánh `claude/chuan-hoa-xref`, PR #63). Người dùng gửi 2 ảnh lỗi tường (răng mỏng ở cột 2/B,
chỗ gãy khúc góc phải) + yêu cầu nắn nét lệch / hở dưới 1 mm, nét tường làm gốc, hatch theo nét, chuẩn hóa nét thấy (hỏi 2 câu → polyline chuẩn + pick mẫu / P pick thêm) + 5 việc
chung: dim ảo tới mặt vữa, chỉ vẽ lại tường đổi, nhớ vữa đầu khi vẽ, bảng kiểu nhảy đúng kiểu, tường draworder back. Đã code (Core `LineSnap`, `LineFaces`, `SeenLineRules`,
`WallJoiner` nối thẳng chỉ khi thẳng hàng + góc L theo cặp gần nhất; `WallRenderer.TryKeep` / `SendBack`; lệnh `TPA_XREF_SEEN` / `TPA_SEEN_EDIT` + mini panel Loại nét) +
AI thử AutoCAD 2021. Chờ thử F 1245–1256. Còn: cửa / sửa hình tường vùng tự do, cửa sổ vẽ nét rời không block, X4 cột + trục.

**01/12 (lượt 1): sửa chuẩn hóa xref theo ảnh thử + NÉT TIM ẨN** (nhánh `claude/chuan-hoa-xref`, PR #63). Người dùng gửi 5 ảnh (tường lạ chưa chuẩn hóa, cửa sót,
hatch cũ còn) + "xóa nét tim tường ra khỏi tool, chỉ hiện nét mảnh cam đứt khi chọn tường" (hỏi 1 câu → ẩn + bấm vùng). Đã code + AI thử AutoCAD 2021 trên bản chép:
**tường vùng tự do** (Core `WallFree`, `Wall.Outline` — tường vát / hộp / gờ đúng hình nét gốc), dọn hết hatch + nét gốc (phủ theo hợp các tường), sửa bộ nối góc (tường ngắn,
chữ T sát đầu tường), cửa sổ giữa hai tường khác dày, xóa nét khung cửa rời; nét tim sang layer `A_Wall_Center` tắt sẵn, chọn tường → tim nét đứt cam, bấm tường + Delete = xóa
đúng tường. Chờ thử F 1237–1244 (cùng 1225–1236). Còn: 2 mẩu hở 50 × 100 ở chỗ tường đối tác gãy khúc, cửa trên tường vùng tự do, sửa hình tường vùng tự do, X4 cột + trục.

**30/11, tối: CHUẨN HÓA MẶT BẰNG XREF** — grill-me xong 11 câu → spec `docs/specs/project/xref-normalize.md` (nhánh `claude/chuan-hoa-xref`), người dùng DUYỆT + gửi file mẫu (`Test chuan xrefABC_MB_T1_XREF.dwg`, `ABC_HOUSE.dwg`).
Câu 12 (tường vát) → **tường vùng tự do**. **X2 Core xong** (`Walls/WallTrace`, thử trên toạ độ thật: đủ tường 100 / 200 / 201, mặt tiền vát = vùng tự do). **X1 + X2 AutoCAD đã code + AI thử trọn vòng** (tab Triển khai › Mặt bằng xref: Chuẩn hóa xref → Tường → Xong) — chờ thử F 1225–1230. **X3 cửa đã code + AI thử** (nút Cửa: pick block cửa mẫu → ô cửa khoét trên tường, mã D / S chung dự án nhớ ở file tổng, hình mặt bằng = hình block) — chờ thử F 1231–1236. Tiếp: tường vùng tự do, X4 cột + trục.

**30/11, sáng:** nhánh `claude/ve-net-tran`, 4 ảnh + yêu cầu tốc độ (AGENTS.md mục 33 mới): sửa lag gốc (✓ 14,5 s → 0,75 s), chỉ vẽ lại chỗ đổi, lỗi nét trong trần,
dim trên theo trần, cửa mặt đứng chỉ biên dạng, layer trần cùng màu — code + AI thử, chờ thử F 1183–1189. **Khe LED = máng hắt** (người dùng chốt: vẽ chữ nhật từ mép gờ tới tường; nét hở = mép gờ) — code + AI thử, chờ thử F 1190–1193.
**Phát hành (30/11)**: `release` đỏ từ 28/11 do kho Artifacts của GitHub hết hạn mức (không phải lỗi code) → bước lưu gói thử chỉ chạy cho PR, giữ 3 ngày, lỗi không chặn. Sau khi merge nhánh `claude/sua-release-kho-day`, người dùng tự Run workflow `0.3.5`.

**Cửa 3 mặt + chọn mẫu trên bản vẽ**: grill-me xong 9 câu (30/11) → spec `docs/specs/walls/door-views.md` (người dùng duyệt). **DV1 Core xong**; **DV2 + DV3 cho cửa NỀN ĐỐI TÁC (mặt đứng / mặt cắt)** — code + AI thử, chờ thử F 1194–1199. **Mẫu mặt bằng** (nền đối tác: thay cửa trong bản chép block nền; cửa tool vẽ: ký hiệu theo mẫu) + **ô mẫu cho cửa tool vẽ** (`TPA_OPENING_SAMPLE`) — code, AI thử phần nền đối tác, chờ thử F 1200–1203. **Ảnh thử 30/11** (ô xem trước, giữ khung giữa, hatch giữ mẫu, mã theo cỡ D1 / D2, bấm cửa trên mặt bằng, BỎ nét sáng cam toàn tool) — code + AI thử, chờ thử F 1204–1209. **Lượt tối 30/11**: vật liệu Kính / gương (AR-RROOF 45°), tiêu đề panel = mã cam, xoay / lật mẫu, sửa mặt bằng cửa sổ, chữ nhắc theo con trỏ, **thư viện mẫu cửa** (Lưu / chọn trên panel) — code, chờ thử F 1210–1216. **DV4** (mẫu là block động — đổi tham số theo cỡ; sửa block cửa bằng BEDIT → đóng là tool đọc lại thành mẫu) — code + AI thử nền đối tác mặt đứng, chờ thử F 1217–1221; ảnh thử: mặc định quét nét thường, từ khóa "D Block động"; chữ nhắc con trỏ hết "?" và không bị ô nhắc AutoCAD che — chờ thử F 1222–1224. Còn: block động cho mặt bằng, ô sửa góc hatch ở ⚙.

**29/11, tối:** PR #60 (nền đối tác + trần) đã merge. Nhánh `claude/ve-net-tran`: **"Vẽ trần" bằng PLINE** (nút tab Triển khai: Giật cấp / Khe rèm / Khe LED / ✓ Cập
nhật; người dùng chốt 5 câu). Lượt 2 (4 ảnh): nút chỉ đặt layer (vẽ bằng lệnh CAD bất kỳ), không tự vẽ lại nét trần — ✓ sáng khi có đổi, giữ dim không đổi (hết lag), khe LED
đúng rộng + dây LED, rộng khe rèm đổi khung vẽ tay — code + AI thử, chờ thử F 1174–1182. Phát hành v0.3.5 còn chờ kho Artifacts GitHub tính lại (người dùng bấm Run workflow sáng 30/11).

**(27/11, lượt 5):** **triển khai phòng trên nền đối tác** — người dùng chốt 8 lựa chọn + duyệt chặng, spec `docs/specs/project/partner-base.md` (nhánh
`claude/trien-khai-nen-doi-tac`, đặt trên `claude/truc-pline-ma-du-an` CHƯA merge). **N1 đã code** (dò phòng trên nét đối tác, bảng chiều cao, mặt bằng = block nền cắt theo
phòng, tường ngầm) — build 2021 + 2025, 1515 test; AI đã TỰ THỬ trong AutoCAD 2021 trên bản chép file mẫu (script + in PNG, AutoCAD thử thu nhỏ / nửa phải màn hình —
`tools/thu-song-song.ps1 -Background`) và sửa 4 lỗi (cạnh 50 mm, XCLIP tự cắt, chữ "?" do font VNI, tường giả ở cạnh hở); bảng chiều cao chưa tự thử; chờ người dùng thử F 1088–1094. Lượt 6 (người dùng thử + 2 ảnh): nét đứt sáng khi chọn phòng, nét layer sáng khi chỉ layer, đường bao bao trọn tường ngoài + cột, nắn thẳng (áp mọi phòng) — AI thử bằng chuột thật, chờ thử F 1095–1098. Lượt 7 (28/11): N2a cửa theo mẫu block (hỏi một lần mỗi mẫu) + mặt cắt có cửa; sửa khung lệch hình (dựng lại từ phòng đã ghi trước khi đặt khung) — AI thử trong AutoCAD, chờ thử F 1099–1102. Lượt 8 (28/11): **N2b** — bấm cửa trên hình triển khai → mini panel cửa (Loại / Cao / Bậu, Đồng bộ = sửa mẫu | Riêng = ô này), ô cửa tự thêm bấm 2 mép (từ khóa T của Triển khai phòng, thùng rác để xóa) — build 2021 + 2025, 1535 test, AI thử bằng chuột trong AutoCAD 2021 (spec "Ghi chú N2b"), chờ thử F 1103–1108. Lượt 9 (28/11, ảnh thử "vẫn báo không thấy vùng kín"): gốc = cửa sổ ở layer chưa chỉ; tool tự khép khe tường thẳng hàng (block mọi layer phủ khe → cửa; xuyên hai mặt → khép; khe trống một nét chỉ khi cần) — AI thử bằng AutoCAD riêng (người dùng đang mở AutoCAD thử của họ → không chạy THU-SONG-SONG, dùng trình mở riêng trong scratchpad), chờ thử F 1109–1111. Lượt 10 (28/11, ảnh "không chọn vào bước này được"): bấm mục menu cạnh con trỏ gửi phần đầu tên ("Cửa sổ (S)" → "C") — mọi từ khóa của tool đổi sang "S Cửa sổ" qua `PromptKeywords.AddKey` (AGENTS.md mục 21 sửa), AI thử bấm chuột OK, chờ thử F 1112–1113. Lượt 11 (28/11, ảnh mặt cắt D + "đối tượng sửa bằng minitab phải hilight nổi bật"): nét cửa mặt cắt = polyline kín (đọc ngược từng cạnh), bỏ bậu cửa sổ, nét thấy chỉ ở mép thấy được (`SeenEdge`), tường nền đối tác hatch gạch; sáng nổi đối tượng mini panel (`SelectionGlow` + Host `PanelGlowWatcher`, AGENTS.md mục 32) — AI thử trong AutoCAD 2021 (bấm cửa D1 → cam ngay, Esc tắt), chờ thử F 1114–1120. Lượt 12 (28/11, 8 ảnh + "tận dụng cái đã làm"): AGENTS.md thêm quy tắc TẬN DỤNG (đầu "BẮT BUỘC") + mục 30 (khối cắt = polyline kín, không nét trùng); cửa trùng (khe tự khép vắt qua đoạn tường — `Blocked`, một chỗ một cửa), nét thấy trùng (`RemoveDuplicateLines`), tường ngầm theo kiểu tường bảng triển khai, cos căn chữ (`UnderTag`/`TextWidth`), nét sáng 2 px, layer nét đứt theo ⚙ Tiêu chuẩn — AI thử mặt cắt B + tag + nét sáng trong AutoCAD 2021, chờ thử F 1121–1127. Lượt 13 (28/11, 6 ảnh + YÊU CẦU TỐI THƯỢNG nét sáng nhẹ nhất — ghi AGENTS.md mục 32): nét sáng = nét đứt mảnh theo khung / nét chính, chỉ đối tượng vừa bấm; Esc trong bản vẽ đóng panel (`PanelEscWatcher`); mặt cắt theo đoạn phòng trên đường cắt (`SectionSpan`); cột nền đối tác = khối cột (hatch bê tông) — AI thử AutoCAD 2021, chờ thử F 1128–1133. Lượt 14 (28/11, 4 ảnh): nét thấy cột đối tác bỏ, cửa sổ khe tự khép lên layer cửa (mọi block phủ khe), hatch cột trong block nền (bê tông ⚙), bỏ tô sáng hàng loạt — chờ thử F 1134–1137. Chặng C1 tách cấu kiện (người dùng chốt 4 câu + "duyệt C1", spec `docs/specs/project/deploy-components.md`): block nền tách 2 (tường + cửa | đồ đạc), mặt cắt mỗi cấu kiện một nguồn, mini panel "Cấu kiện" (Sàn / Trần / Lớp sàn / Tường nền — `TPA_ROOM_DEPLOY_PART`), đà lanh tô trên / dưới từng cửa (cửa sổ mặc định cả hai) — build 2021 + 2025, 1583 test, AI thử AutoCAD 2021: bấm trần / sàn / lớp sàn / tường nền ra đúng panel; CHƯA thử sửa trên panel (PostMessage không bấm được WPF), chờ thử F 1138–1146. Ảnh thử C1 (5 ảnh): gốc "đổi số chưa được" = `SaveRoom` không chép dày sàn / lớp sàn / lớp trần → sửa; vữa lót bù khi đổi lớp trên; "Không trần" = `Room.NoCeiling`; len / phào → panel Hoàn thiện tường (sửa + ẩn) — chờ thử F 1147–1150. Lượt 2 ảnh thử: không trần → nét thấy lên đáy sàn trên; panel viền mặt cắt có mắt Trần / Ty treo / Len / Phào (bật lại phần đã ẩn) — chờ thử F 1151–1152. Len / phào tùy chỉnh bằng polyline trên mặt bằng phòng (người dùng chốt 5 câu, spec deploy-components "Len / phào tùy chỉnh" + "Ghi chú C1d") — code xong, AI thử AutoCAD 2021: bật nét, BREAK, PLINE tự vẽ đều khớp mặt cắt; chờ thử F 1153–1156. **C2 trần nâng cao** (người dùng chốt 5 câu 29/11, spec deploy-components "Trần nâng cao" + "Ghi chú C2"): giật cấp nhiều cấp + hắt LED, khe rèm, khe LED — panel Trần tạo mặc định, sửa polyline trên mặt bằng, mặt cắt theo profile; build 2021 + 2025, 1607 test; AI thử AutoCAD 2021 (gõ số panel, sửa polyline, khe rèm, vẽ khe LED, lưu / mở lại) — chờ thử F 1157–1162; ảnh thử C2 (29/11): đổi số khe rèm mất khe (đọc lại nét chỉ khi người dùng đụng — `ToolLinesTouched`), khung xương theo profile, dây LED, màu khe rèm, panel nổi chức năng đang dùng — chờ thử F 1163–1167; "dim ảo + Tab trên nét trần" — người dùng chốt 4 câu, đã code; lượt 2 (lỗi lag: chọn rồi Esc vẫn vẽ lại) bỏ tách cạnh — chọn chỉ đọc, gõ số sửa đỉnh polyline, chỉ đồng bộ khi đã sửa; AI thử AutoCAD 2021 — chờ thử F 1168–1173. Tiếp: C3 hoàn thiện tường theo vùng — hỏi người dùng từng câu trước (mục "Chưa hỏi" của spec). Tiếp: N3 trục đối tác + dầm ngầm (hỏi người dùng từng câu trước nếu còn mơ hồ). Tiếp: N2 cửa theo mẫu block + mặt cắt có
cửa, N3 trục đối tác + dầm ngầm, N4 kiểu "Vẽ lại".

Cập nhật: 2026-11-27 (lượt 4) — Claude Code (T3 Code trên PC), **sắp xếp khung tên thẳng hàng (người dùng chốt 5 câu, nới AGENTS.md mục 29 — chờ thử F 1084–1087)**; lượt 3: **sửa theo ảnh thử triển khai phòng: nét đứt cách đều từng tường, mặt cắt qua ký hiệu hướng nhìn ngay lần đầu, nét thấy tường (chờ thử F 1081–1083)**; lượt 2: **nét trục = Polyline mang dữ liệu (người dùng chốt 3 câu, ADR-0024, chờ thử F 1075–1080) + block nhóm đổi tên theo Mã dự án**; lượt 1: **nét trục = Polyline + mọi block trục đặt tại nút 1-A** (nhánh `claude/truc-pline-ma-du-an` từ main 0.3.4, chờ thử F 1068–1070; + **mọi block tool mang mã dự án thay TPA** (người dùng chốt 2 câu, ADR-0023, chờ thử F 1071–1074; còn: block nhóm chưa đổi tên khi đổi Mã dự án); 26/11 — Claude Code (T3 Code trên PC), **triển khai theo block gốc (người dùng chốt 8 câu, ADR-0022, spec room-deploy "Workflow v3", chặng B1–B7, người dùng duyệt 11/11 — **B1–B5 + B6a / B6b / B6c1 đã code + thử bằng kịch bản** (B6 16/11, người dùng chốt 3 câu + 3b: khổ chuẩn A3 + một tỷ lệ chung cho cả bộ, mini panel khung tên cho MỌI khung + vẽ lại đủ — B6a / B6b xong, chờ thử F 886–892; B6c 17/11 người dùng chốt 5 câu: mỗi tầng một tỷ lệ, kịch bản tỷ lệ riêng, trích đoạn giữ phóng to + DIMLFAC, tỷ lệ khung = hình chính, không ô Tự — B6c1 (tỷ lệ tầng: tên bản vẽ / bóng trục / cos / dim / tag tự động + bảng nhỏ khung mặt bằng) xong, chờ thử F 893–899; B6c2 (hatch tường / cột, nét đứt dầm, chữ sàn, tag phòng, dim tạm theo tỷ lệ tầng; đổi tỷ lệ tầng vẽ lại cùng bước UNDO) xong, chờ thử F 900–904; B6c3a (bản vẽ kịch bản tỷ lệ riêng + bảng nhỏ khung kịch bản) xong, chờ thử F 905–909; B6c3b (mặt cắt / mặt đứng công trình tỷ lệ riêng + bảng nhỏ khung mặt cắt, 23/11) xong, chờ thử F 910–914; B6c3c (trích đoạn: độ phóng = tỷ lệ khung ÷ tỷ lệ trích đoạn, chú thích chép thu về cỡ khung, dim thật kiểu dim của khung + DIMLFAC, bảng nhỏ khung trích đoạn, 23/11) xong, chờ thử F 915–920; 23/11 người dùng chốt thêm (kèm ảnh): bảng nhỏ khung đổi khổ / tỷ lệ TỰ DO — khổ người dùng chọn giữ đúng dù hình tràn (chỉ cảnh báo), khung / mặt cắt / trích đoạn có chữ sửa tay chưa đồng bộ thì nhận chữ rồi đổi (không chặn) — xong, chờ thử F 921–924; khung tên theo quy chuẩn ký hiệu (block cỡ giấy `TPA_KHUNG_A3N`, Scale X = tỷ lệ, sửa Scale X = đổi tỷ lệ — 23/11) xong, chờ thử F 925–928; viền mặt bằng phòng = nét đứt mặt bằng gốc tại đường bao cắt, dim chi tiết → trục → tổng (2 trục = 2 hàng), bấm viền mở bảng khổ / tỷ lệ (24/11) xong, chờ thử F 929–933; chân dim theo quy chuẩn + tự do dời khung / chữ khung tên / nét trong khung, tool không kéo về; dời cả mặt bằng → khung đứng yên (24/11) xong, chờ thử F 934–938; luật chung mới AGENTS.md mục 29 (tự do vẽ) + 30 (quy chuẩn dim); bóng trục ½ khoảng dim + bố cục bộ triển khai tự do (dời mặt bằng không kéo mặt cắt, dời nguyên hình → ghim) xong, chờ thử F 939–942; đổi một khung không làm khung / hình khác đổi theo (KeepOtherSheets + ghim hình đã vẽ) xong, chờ thử F 943; dim tới mặt lớp vữa (mặt bằng phòng, mặt cắt, dim tự động) + ký hiệu hướng nhìn / tag phòng đồng bộ với mặt bằng gốc (AGENTS.md mục 30, 31) xong, chờ thử F 944–946; ký hiệu cùng chức năng + đồng bộ hai chiều (người dùng chốt "Đồng bộ + Riêng", AGENTS.md mục 31, spec câu 12) — S1 hướng nhìn xong, chờ thử F 947–950; tiếp: S2 tag phòng, S3 bóng trục / tên hình / cos; mặt cắt phòng theo quy chuẩn chung (viền bao hình → dim → bóng block chung, DimRows, ghi chú lớp — spec câu 13, 24/11) xong phần Core + build, CHƯA thử AutoCAD (AutoCAD thử của người dùng đang mở), chờ thử F 951–955; mặt cắt lượt 2 (8 mục người dùng 24/11: layer theo bảng, viền = nét đứt bao phòng, bỏ hatch vữa / trần, sàn đúng chỗ, dầm tự thêm theo trục lưới (IBeamBuilder, hỏi 2 câu), trục cao độ, cửa + lanh tô, trần thạch cao — spec câu 14) xong Core + build, CHƯA thử AutoCAD, chờ thử F 956–965; mặt cắt lượt 3 (25/11, ảnh thử sau lượt 2: mọi hatch mất — đặt góc hatch trước mẫu; tường cắt qua cửa có khung / kính / cánh; dim bậu / đầu cửa sổ cắt; dầm nhìn thấy = nét thấy — spec câu 15, kèm 3 đề xuất chờ chốt) xong Core + build, CHƯA thử AutoCAD, chờ thử F 966–970 (người dùng đã thấy hatch hiện lại 25/11); mặt cắt lượt 4 (sàn dừng mặt kết cấu, vữa liền mặt dầm / mép sàn, vữa bọc ô cửa, lanh tô mặc định 100 — spec câu 16) xong Core + build, chờ thử F 971–974; ghi chú vật liệu hoàn thiện bằng Multileader ra ngoài viền theo phía gần, giữ điểm bắt (người dùng chốt 3 câu — spec câu 17) xong Core + build, CHƯA thử AutoCAD, chờ thử F 975–980; mặt cắt lượt 5 (dim 4 phía mặt bằng + mặt cắt, ô cửa = ô hoàn thiện, thứ tự nét vữa → gạch → bê tông, tường kéo tới đáy sàn, ghi chú tường thấy mặc định, leader như trích đoạn — spec câu 18) xong Core + build, chờ thử F 981–989; mini panel ghi chú vật liệu (mẫu trên máy theo loại, đầu / dáng leader, Đồng bộ ghi vào phòng | Riêng — spec câu 19) xong + build, CHƯA thử AutoCAD, chờ thử F 990–996; mặt cắt lượt 6 (bỏ cos trần + dim dầm, nét thấy má cửa, ghi chú đổi sang Leader + chữ như trích đoạn theo hình mẫu người dùng — hỏi 1 câu, spec câu 20) xong + build, chờ thử F 997–1003; dời chữ ghi chú sang phía bên kia → tự gióng cột (spec câu 21, F 1004); ký hiệu cos mini panel + mẫu (người dùng chốt 3 câu — spec câu 22): C1 mặt cắt phòng xong + build (kích thước đo từ BẢN CHÈN level_sec1 / level_elev của người dùng: tam giác 1/14,4, chữ 2,5 / 2,0 factor 0,8, tô xám 251; ô tô cos tròn tràn vòng đã sửa — F 1013); tag phòng v2 + cos mặt bằng + mini panel viền + đường cắt theo ký hiệu + sửa cấu kiện trên hình (người dùng chốt 8 câu 25/11 — spec câu 23, chặng R1–R6): R1 tag phòng 2 dòng đậm + nút mắt xong + build, CHƯA thử AutoCAD, chờ thử F 1014–1018; R2 cos mặt bằng dưới tag (gốc + triển khai) xong + build, CHƯA thử AutoCAD, chờ thử F 1019–1025 (ảnh thử 25/11 tối chưa thấy cos dưới tag — chưa rõ do chưa TPA_ROOM_UPDATE / ⟳ hay lỗi: chờ người dùng thử lại, Ctrl+S để đọc bản sao); đồng bộ tag (layer chữ, hệ số 0,8, khe 0,6) + tên cos bằng số cos F 1026–1027; R3 ẩn / hiện tag + cos riêng hình (nút mắt trên bảng khung) F 1028–1030; R4 đường cắt qua ký hiệu hướng nhìn đã dời trên mặt bằng gốc F 1031–1033 — xong + build, CHƯA thử AutoCAD; R3b tỷ lệ hình (phóng như trích đoạn) F 1034–1036 + R5 cửa / lanh tô từ hình triển khai F 1037–1042 xong + build, CHƯA thử AutoCAD; 26/11 sửa theo ảnh thử: tạo / cập nhật phòng lỗi eNullObjectId (cũng là lý do cos dưới tag không hiện), nút Sửa trên hình triển khai lỗi eInvalidInput, đường cắt theo ký hiệu lệch hệ toạ độ + dời ký hiệu trên mặt bằng triển khai cũng cắt lại, tách panel khung bản vẽ / viền hình — xong + build, CHƯA thử AutoCAD, chờ thử F 1043–1048; R6 tường / cột / dầm / sàn trên hình triển khai → mini panel (sàn mặt cắt nay mang mã sàn gốc) xong + build, CHƯA thử AutoCAD, chờ thử F 1049–1053 — R1–R6 xong phần code; 26/11 lượt 2 (panel "Viền hình" cho mặt cắt: Cos + Ghi chú; mặt cắt qua lỗ thủng có dim bậu / đỉnh + nét má; bảng cửa ô Cao độ đỉnh cửa) xong + build, CHƯA thử AutoCAD, chờ thử F 1054–1059; còn tỷ lệ hình cho mặt cắt; 26/11 lượt 3 (lưới trục dời tự do mọi trường hợp — sửa lỗi Ctrl+A MOVE làm lưới văng gấp đôi, MOVE block Hệ trục nhận vào dữ liệu, neo lưới đặt tại nút 1-A; gióng đầu trục như Revit: khóa từng đầu, nét đứt gióng, grip trục trên block Hệ trục đang đóng — người dùng chốt 5 câu, spec grid-v2 "Gióng đầu trục") xong + build, CHƯA thử AutoCAD, chờ thử F 1060–1067; tiếp: C2 hoặc B7 (hỏi người dùng); tiếp R6 (tường / dầm / sàn), CHƯA thử AutoCAD, chờ thử F 1005–1012; tiếp: C2 (mặt bằng / mặt cắt công trình + ký hiệu tự vẽ trong ô Mẫu); bước sau: ký hiệu vật liệu + bảng ghi chú vật liệu (hỏi từng câu trước); việc tiếp theo: B7 (quét đối tác trong block nhóm) — hỏi người dùng từng câu trước) (B5 16/11: mặt cắt phòng = block nhóm, đọc ngược sửa tay + lệnh Cho khớp hai chiều, chặn tool tự vẽ lại lúc REFEDIT / BEDIT — chờ thử F 879–885; FILE THỬ của người dùng (Test_TP_Arch.dwg, lưu 16/11 10:37) đã bị nhiễm: block tường chứa 566 nét triển khai, tường mất cửa — nên lấy lại từ Test_TP_Arch.bak) (mã dự án, mẫu tên, Đóng / Trả block tầng, mọi bộ đọc thấy block nhóm; Mở để sửa / Lưu giữ handle — không dùng REFEDIT, tự mở khi vẽ, tự đóng khi triển khai lần đầu; B4 (12/11): mặt bằng triển khai = bản chèn 3 block XCLIP theo đường bao, dim / bóng trục cách đều 7 mm giấy, bộ cũ tự chuyển ở ⟳ — nhánh đã gộp `claude/kieu-dim-mau`), chờ thử F 860–909; việc tiếp: B6c3b rồi B6c3c; nhánh `claude/trien-khai-block-goc`)**; **kiểu dim mẫu M-Dim_1.<tỷ lệ> (nhánh `claude/kieu-dim-mau`, chờ thử F 856–859)**; **bấm kiểu tường / cửa là vẽ luôn + sửa chuột khựng sau nút palette (nhánh `claude/ve-tu-kieu`, chờ thử F 853–855)**; **tường nét rời W4: sửa vùng gộp bằng grip / STRETCH / MOVE / ROTATE / ERASE / COPY → tường BIM (Core `WallRegionApply`, `Services/WallRegionScanner`, bước 0 của TPA_OPENING_SYNC; không hiểu → giữ hình + cảnh báo) — đã code, người dùng thử OK 11/11 (F 826–833), nhánh `claude/tuong-net-roi-w4`; W4b file đối tác gửi lại (quét nét tim + vùng gộp, mỗi tường một dòng, "Áp hết" gồm dòng chưa hiểu — người dùng chốt 11/11) đã code + thử bằng kịch bản, nhánh `claude/tuong-net-roi-w4b`, chờ thử F 834–839; W5 (người dùng chốt 11/11: trát = vùng kín không hatch; sửa đỉnh nét tim = đường vẽ mới, cửa giữ chỗ) — **W5a** (sửa đỉnh nét tim trong phiên + file đối tác, dọn I4) đã code, người dùng thử OK 11/11 (F 840–845), nhánh `claude/tuong-net-roi-w5`; **W5b** lớp trát thành vùng kín không hatch (vỏ trát − lõi − cột, Core `PolygonBoolean`; kéo mặt trát = đổi bề dày trát) đã code + thử bằng kịch bản, chờ thử F 846–851; tường nét rời W1–W5 xong phần code**; **Ctrl+Z một lần cho lệnh tự chạy (EditSync + Core `UndoGroups`, `EditSync.SendFollowUp` — người dùng thử OK 10/11 (F 823–825))**; **tường nét rời W1–W3 (ADR-0021, spec `docs/specs/walls/wall-loose.md`, nhánh `claude/tuong-net-roi`) — đã code, người dùng thử OK 10/11 (F 815–822); việc tiếp: W4 đọc lại vùng gộp bị sửa (Core `WallRegionEdits` đã có) + W5**; **ký hiệu trích đoạn theo quy chuẩn (V4c: block 1:1 Ø800 / Ø900, tên "CHI TIẾT …" trên vai, Leader chấm tròn, Tab đến / về bản vẽ (trích đoạn + hướng nhìn) — chờ thử F 807–814)**, mini panel nét
đứt làm lại (V4b — chờ thử F 802–806), **bóng trục block riêng (ADR-0020) + thử song song: AutoCAD thử riêng nạp bản vừa build** (`THU-SONG-SONG.bat`, ADR-0019, nhánh
`claude/thu-song-song`). V5 (bản vẽ chi tiết theo mẫu) đang hỏi người dùng: câu 1 chốt "4 mặt bằng riêng + mặt cắt" (spec room-deploy mục Chặng V5). 08/11: **triển khai phòng workflow v2 — V3 + V4: ký hiệu trên mặt bằng gốc + mini panel** (ký hiệu hướng nhìn
hình thoi, mẫu tự vẽ; nhánh `claude/room-deploy-v3`, từ `main` sau PR #49 — V1 + V2 đã merge). Trước đó 07/11: bộ hatch vật liệu theo bảng công ty (ADR-0018).

## Đã phát hành

- **v0.1.0** (24/10) — bản cài đầu tiên ở GitHub Releases; người dùng đã cài và chạy được trên máy khác.

## Đang làm / vừa xong

- Đóng gói + phát hành tự động (ADR-0008) — xong, đã merge (PR #1).
- Bộ nhớ chung cho nhiều AI: `AGENTS.md` (gốc), `CLAUDE.md` / `GEMINI.md` trỏ về, file này, `docs/sessions/`,
  hướng dẫn cho người dùng `docs/HUONG-DAN-QUY-TRINH.md` — xong, đã merge (PR #2).
- `THU-NHANH.bat` (người dùng chỉ vibe code trên web): chọn nhánh GitHub → build → cài vào AutoCAD trên PC — xong, đã merge (PR #3).
- Lưới trục v2 bản 3 (ADR-0009, spec `docs/specs/project/grid-v2.md`): nhóm trục lưu tường minh + gắn nút / trục, cấu kiện gắn cặp
  mã trục + độ lệch tâm, Nét CAD → trục + Kiểm tra lưới lên G2 — người dùng đồng ý cả 4 ý 24/10; chỉ sửa tài liệu — xong, đã merge (PR #4).
- **G1a** (Core lưới v2: `Curve2`, `GridSystem`, `GridLayout`, `GridSuggest`, `GridLint`, `GridEditor`, migration v1 → v2) — xong code + 63 test
  (tổng 371 xanh), nhánh `claude/g1a-grid-core`. Chưa nối vào AutoCAD → không cần thử trong AutoCAD. Chi tiết: spec grid-v2 "Ghi chú G1a".
- **Sửa R6b theo ảnh thử G0 (24/10)**, nhánh `claude/r6b-dim-fixes` (đặt trên nhánh G1a): tên bản vẽ đè dim phía dưới → tên xuống dưới
  dim; lớp chi tiết lặp lại lớp trục ("40 3600 3600 3600 40") khi mặt ngoài không có cửa → bỏ, chỗ nối các đoạn tường không thành điểm
  dim; chuỗi còn lại xếp sát vào. Spec `docs/specs/project/annotations.md`. Chờ người dùng thử lại bằng THU-NHANH.bat.
- **Tag v2 T1** (spec `docs/specs/project/tags-v2.md`, người dùng chốt 24/10), nhánh `claude/r6b-tags-t1` (đặt trên `claude/r6b-dim-fixes`):
  một tag mỗi mặt tường liền (kiểu "gọn" bỏ 24/10 lần 5); hai nút ⌗ Tag tường (`TPA_TAG_WALL`) / ⌗ Tag cửa (`TPA_TAG_DOOR`); tag
  tường + tag cửa ở tường ngoài vào trong nhà.
- **Dim kiểu VN** (ảnh thử 24/10 lần 2 + bản vẽ mẫu của người dùng), cùng nhánh `claude/r6b-tags-t1`: dim GIỮA nhà và bóng trục (cảnh báo
  khi đoạn thò trục ngắn), lớp chi tiết có hai mặt tường trong chạm tường ngoài + bề dày tường góc, bỏ đoạn lẻ ở góc không nối, số đoạn
  ngắn không chồng. Hết lỗi dim bị cắt trong bản vẽ kịch bản. Lần 3 (ảnh có ghi chú đỏ): tổng = trục → trục, 2 trục → 2 lớp,
  `TPA_DIM_AUTO` chỉnh đoạn thò lưới cho bóng trục sát dim, bỏ "50 | 50" (mặt ngoài lùi trong tường trong), số đoạn ở góc vào trong;
  XCLIPFRAME = 0 khi tool XCLIP. Lần 4: dimspace theo công ty (`standards/project-defaults.json` mục `dim`: 700 ở 1:100, khác = 7 mm
  giấy × tỷ lệ), lớp trong 1,5 × dimspace, lớp cách 1 × dimspace, bóng trục cách 0,5 × dimspace đều 4 phía (đoạn thò riêng từng phía
  `AxisGrid.OverhangBottom…`, v2 `startOverhang` / `endOverhang`), số dim luôn giữa đoạn, chỉ dời khi chồng. Lần 5: bỏ kiểu tag gọn
  (chỉ còn một tag mỗi mặt tường liền), tag cửa ở tường ngoài vào trong, chân dim = 1 × dimspace, `Dimtix` (AutoCAD không tự đẩy số),
  sửa mất dim ở bản vẽ kịch bản sau ⟳ (chép bộ dim theo gridHandle + RecomputeDimensionBlock). Chờ thử mục F 263–271.
- **Tag v2 T2–T4** — PR #5 đã merge 24/10: T2 giữ mặt ngoài khi đổi kiểu tường ngoài; T3 ký hiệu tag theo hồ sơ công ty
  (`ProjectSettings.TagSymbols`, `standards/symbols.json`); T4 bảng `TPA_TAG_SYMBOLS` (⚙ Tiêu chuẩn mục 6) có xem trước + thư viện cá nhân.
- **Sửa theo ảnh thử bảng Ký hiệu tag (25/10)**, nhánh `claude/tags-v3-block-attr`, 423 test xanh:
  - xem trước viên thuốc bị lõm (chiều cung WPF) → sửa; thêm hình **tam giác**; **cỡ chữ riêng từng dòng** (`lineScales`);
  - bỏ "Block công ty" — bảng thành: 1. tạo từ mẫu → 2. chỉnh → 3. ★ lưu thư viện cá nhân; sửa mẫu tool thì tên tự đổi;
  - **tag = block có thuộc tính `TPA_TAG_<hex>` đặt riêng ngoài Model** (ADR-0010, AGENTS.md nguyên tắc 10): đối tác không có TP-Arch bấm
    đúp sửa được chữ. Chờ thử F 276–286.

- **Tương thích đối tác — chặng I** (người dùng chốt 25/10 cả Q1–Q5; ADR-0011, spec `docs/specs/interop/README.md`, AGENTS.md "Nguyên tắc cốt
  lõi"), nhánh `claude/interop-plan` (đặt trên `claude/tags-v3-block-attr`), PR #7.
  - Chốt: bảng thay đổi áp từng mục / áp hết, xung đột cảnh báo, áp an toàn (giao dịch riêng, kiểm tra trước / sau); quét khi người dùng
    chọn file / thư mục đối tác (so 3 chiều); làm ngay, nâng cấp MỌI đối tượng đã có (I1 → I8 trước G1b).
  - **I1 đã code**: Core `Interop` (vân tay, mục lục, so 3 chiều, đọc số liệu — 462 test xanh); lớp Cad `Fingerprints`; module mới
    `TPArch.Module.Partner` (mục lục khi lưu, `TPA_PARTNER_SCAN` in kết quả); tag đóng vân tay. Chờ thử F 287–291.
  - **I2 đã code** (nhánh `claude/interop-i2`, đặt trên `claude/interop-plan`, 472 test xanh): tab **Đối tác** + bảng thay đổi giữa màn
    hình (chọn, lọc, áp mục đã chọn / áp hết, zoom), áp an toàn (giao dịch con, hoàn tác mục lỗi), nhật ký `TPA_CHANGELOG`, khung bộ áp
    `IPartnerApplier` / `PartnerAppliers`, bộ áp cho tag (dời / xoay / sửa chữ / xóa giữ qua ⟳ bằng `TagOverride`). Chờ thử F 292–298.
  - **I3 đã code** (nhánh `claude/interop-i3-doors`, đặt trên `claude/interop-i2`, 494 test xanh): mỗi cửa / cửa sổ = block riêng
    `TPA_CUA_<mã>_<băm>` cạnh tường, thuộc tính ẩn MA_KIEU / RONG / CAO / CAO_DO; sửa cửa bằng lệnh AutoCAD trong phiên (MOVE, COPY, ERASE,
    MIRROR, bấm đúp sửa thuộc tính) → tự đồng bộ vào tường (`TPA_OPENING_SYNC`); bộ áp cửa cho tab Đối tác; nút **Quét file đang mở**
    (mở thẳng file đối tác); đối tác CÓ TP-Arch → so thẳng với file của bạn (người dùng thử 25/10 ra 0 thay đổi). Chờ thử F 299–313.
  - **I4 đã code** (nhánh `claude/interop-i4-walls`, đặt trên `claude/interop-i3-doors`, 511 test xanh): tường = block có tên
    `TPA_TUONG_<mã>_<băm>` + thuộc tính ẩn MA_KIEU / DAY / CAO / CAO_DO_CHAN + vân tay; sửa trong phiên (MOVE, COPY, EATTEDIT) tự đồng bộ;
    bộ áp tường cho tab Đối tác; cửa / tag dời theo tường không bị dời hai lần. Chờ thử F 314–322.
  - **I5 đã code** (nhánh `claude/interop-i5-components`, đặt trên `claude/interop-i4-walls`, 524 test xanh): cột / dầm / sàn = block có tên
    `TPA_COT_ / TPA_DAM_ / TPA_SAN_…` + thuộc tính ẩn + vân tay; bộ theo dõi sửa bằng lệnh AutoCAD gom về `Cad/Interop/EditSync` (dùng chung);
    đồng bộ trong phiên + bộ áp đối tác cho cấu kiện. Chờ thử F 323–330.
  - **I6 đã code** (nhánh `claude/interop-i6-interior`, đặt trên `claude/interop-i5-components`, 533 test xanh): tag phòng = block dùng chung
    `TPA_PHONG_…` có thuộc tính (TEN_PHONG hiện; số, vật liệu, cao trần ẩn); đồ nội thất có vân tay (đồ dựng sẵn thêm TEN / RONG / SAU);
    phần chung block có tên lên lớp Cad `ToolBlocks`; đồng bộ trong phiên + bộ áp đối tác. Chờ thử F 331–337.
  - **I7a đã code** (nhánh `claude/interop-i7-symbols`, đặt trên `claude/interop-i6-interior`, 544 test xanh): ký hiệu cos `TPA_KHCOS_…` (hoặc
    block cos tự vẽ ở cấp ngoài cùng), tên bản vẽ `TPA_TEN_BV_…`, khung tên `TPA_KHUNG_…` có thuộc tính hiện; đồng bộ trong phiên + bộ áp.
    Chờ thử F 338–344.
  - **I7b đã code** (nhánh `claude/interop-i7b-symbols`, đặt trên `claude/interop-i7-symbols`, 550 test xanh): đường cắt `TPA_DUONG_CAT_…`
    (ký hiệu hai đầu là thuộc tính), khung mặt cắt `TPA_MAT_CAT_…`, vùng trích `TPA_VUNG_TD_…`, khung trích đoạn `TPA_TRICH_DOAN_…` (TEN_BAN_VE /
    TY_LE); đồng bộ trong phiên (`ViewFrameSync`) + bộ áp `ViewFramePartnerApplier`. PR #14 đã merge; sửa theo review ở nhánh
    `claude/interop-i7b-fixes` (PR #15 đã merge). Chờ thử F 345–353.
  - **I7c đã code** (nhánh `claude/interop-i7c-grids-tables`, 558 test xanh): lưới trục = block `TPA_LUOI_…`, mỗi bóng trục là thuộc tính hiện
    `TRUC_D1… / TRUC_N1…`; sửa tên ở bóng → đổi tên trục trong lưới chung + mọi block lưới + khung nhìn; dời / xoay / copy; bộ áp đối tác.
    PR #16 đã merge; sửa theo review (`claude/interop-i7c-fixes`, PR #21 — đã gộp vào nhánh I8d). Chờ thử F 354–359, 391.
  - **I7d đã code** (nhánh `claude/jolly-feynman-2xr104`, từ `main` sau PR #16, 573 test xanh): mọi bảng (thống kê tường, cửa, cấu kiện, phòng,
    nội thất, danh mục bản vẽ) = **AutoCAD Table** có vân tay — đối tác bấm đúp sửa ô. Sửa tiêu đề → tiêu đề riêng; ô TÊN BẢN VẼ trong danh mục →
    đổi tên khung; ô TÊN PHÒNG / vật liệu trong bảng phòng → đổi phòng; ô số liệu → vẽ lại theo mô hình + báo. Dùng chung lớp Cad `ToolTables` +
    `TablePartnerApplier`, lệnh `TPA_TABLE_SYNC(_AUTO)`. Bảng cũ (`*U`) tự thành Table ở lần cập nhật đầu. Chờ thử F 360–369 (CHƯA build trên
    Windows — code đã biên dịch thử với AutoCAD.NET 25.0 trên máy chủ). PR #17: `release` + `core-tests` xanh, chờ thử / merge.
  - **I8a đã code** (nhánh `claude/interop-i8-dynamic-blocks`, đặt trên I7d — PR riêng theo người dùng chốt 26/10, 589 test xanh): model cửa gắn
    **block động** của bạn / công ty (Thư viện cửa › Gắn block động… — tool dò tham số RCUA / Hinge / Swing / góc + thuộc tính TEN_CUA / KICH_THUOC,
    xác nhận ở dòng lệnh, chép nguyên block động vào thư viện); cửa trong bản vẽ = chính block động (đối tác kéo tay nắm / bấm lật / sửa KICH_THUOC
    → tool đọc lại). Hướng dẫn vẽ block động: `docs/user-guide/block-dong-cua.md`. Chờ thử F 370–378. PR #18 (`release` xanh).
  - **I8b đã code** (nhánh `claude/interop-i8b-adoption`, đặt trên I8a, 600 test xanh): **nhận nuôi** — block cửa thư viện / `TPA_CUA_…` dán từ file khác →
    cửa trên tường gần nhất; block đồ `TPA_NT_…` / `TPA_NTF_…` / block đã dùng làm đồ → đồ nội thất; line / polyline thẳng trên layer tim tường → tường.
    Có trong bảng thay đổi (dòng "thêm mới") + lệnh `TPA_ADOPT` (tab Đối tác › Nhận nuôi…). Chờ thử F 379–386. PR #19 (`release` xanh).
  - **I8c đã code** (nhánh `claude/interop-i8c-dynamic-symbols`, đặt trên I8b, 601 test xanh): đồ nội thất block động (kéo tham số → kích thước đồ theo
    hình block), ký hiệu cos block động (⟳ giữ tham số động), cửa block động giữ tham số ngoài ánh xạ khi tường vẽ lại; đọc / áp tham số đối tác. Chờ thử F 387–390.
  - **I8d đã code** (nhánh `claude/interop-i8d-section-symbols`, đặt trên I8c + gộp PR #21 sửa review I7c, 608 test xanh): đường cắt vẽ bằng **block
    động ký hiệu mặt cắt của công ty** (Khung nhìn › ✎ Ký hiệu cắt… / `TPA_SECTION_SYMBOL`: dò tham số dài / lật + thuộc tính ký hiệu, xác nhận ở dòng
    lệnh, lưu trong khung công trình); kéo dài / lật / sửa ký hiệu → khung mặt cắt cắt lại; đọc / áp tham số đối tác. Hướng dẫn:
    `docs/user-guide/block-dong-mat-cat.md`. Chờ thử F 392–397. **Xong chặng I** (I1 → I8d).
- **G1b đã code** (nhánh `claude/g1b-grid-layout`, đặt trên I8d — merge PR #22 TRƯỚC, 616 test xanh): bên trong mọi phần dùng lưới chuyển sang lưới v2
  (`GridSystem` + `GridLayout`; block lưới lưu `PlacedGrid` = lưới + chỗ đặt, bản vẽ cũ tự đọc qua migration; `tpa.project` lên v2). Giao diện không đổi;
  dim tự động / bảng lưới / ảnh lưới còn theo hai phương vuông góc (lưới khác → báo "chặng G2"). Chi tiết: spec grid-v2 "Ghi chú G1b".
  Nghiệm thu: F 398–405 (làm lại mục F cũ liên quan trục, kết quả y hệt). Bản vẽ lưu bằng bản này không đọc được lưới bằng bản TP-Arch cũ hơn.
- **G2a đã code** (nhánh `claude/jolly-feynman-2xr104`, từ `main` sau PR #23, 638 test xanh): **bảng lưới v2** — danh sách dòng (nhóm song song /
  xiên / quạt / cung, trục phụ "2a", trục lẻ xoay quanh nút), mỗi dòng gõ nhanh điểm gắn "D-5" / "2 + 1200", góc, "3x3600", "R6000 R8000", tên "6..";
  sửa khối chính → cánh / trục phụ đi theo; **mẫu nhanh** (7 mẫu); ảnh xem trước dim xiên theo nhóm; **Kiểm tra lưới** (nút trong bảng, tự chạy khi OK;
  lệnh `TPA_GRID_CHECK` zoom tới lỗi); **Nét CAD → trục** (`TPA_GRID_FROM_CURVES`: chọn line / arc / pline → gợi ý nhóm → bảng → lưới đúng chỗ nét).
  Chi tiết: spec grid-v2 "Ghi chú G2a". Chờ thử F 406–418.
- **G2b đã code** (cùng nhánh / PR #24, 650 test xanh): **dim tự động theo nhóm** — lưới xiên / chữ L có chuỗi dim riêng cho từng nhóm, đường dim
  vuông góc trục (dim xiên), lưới vuông góc y hệt trước; **đoạn thò tự chỉnh theo nhóm**; **cột xoay theo trục tại nút** (cánh, quạt hướng tâm);
  cột / dầm / tường **lưu chỗ gắn lưới** (`host`, chưa dùng — G6). Chi tiết: spec grid-v2 "Ghi chú G2b". Chờ thử F 419–426.
- **G3 đã code** (cùng nhánh / PR #24, 661 test xanh): **sửa lưới trên bản vẽ không mở bảng** — Vẽ trục (`TPA_GRID_AXIS`: song song cách → "2a",
  vuông góc, xoay quanh nút, đường, cung; hút nút = đi theo lưới); bấm chọn lưới → **mini panel trục** (tên + đánh lại, khoảng, bóng tên, dài tự động,
  trục phụ, xóa); **grip** giữa trục (dời, tròn 10 mm) / đầu trục (kéo dài). Bảng lưới: bấm trục trên ảnh = chọn dòng, gợi ý "Gộp?" trục lẻ.
  Chi tiết: spec grid-v2 "Ghi chú G3". Chờ thử F 427–436.
- **G4 đã code** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #24, 666 test xanh): **lưới quạt / cung đầy đủ** — dim góc từng bước + tổng,
  dim bán kính; đoạn thò tự chỉnh cho quạt / cung; mặt cắt / mặt đứng cắt qua cung; trích đoạn có khúc cung + dim nhóm xiên; bóng tên quạt chỉ ở đầu
  ngoài, bóng chồng nhau tự đẩy ra có đường gãy. Chi tiết: spec grid-v2 "Ghi chú G4". Chờ thử F 437–443.
- **G5a đã code** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #25, 691 test xanh): **tường cong** — dữ liệu giữ cung thật (bulge),
  hình học chia dây cung võng ≤ 0,5 mm (nối, cửa, hatch, mặt cắt, 3D, phòng chạy sẵn); khối lượng theo công thức cung (mặt trong / ngoài riêng); cửa trên
  cung; MIRROR giữ cung; mặt đứng liền một hình; một tag mỗi cung; tạo từ polyline có cung / ARC / CIRCLE / trục cung của lưới. Chi tiết: spec grid-v2
  "Ghi chú G5a". Chờ thử F 444–453.
- **G5b đã code** (cùng nhánh / PR #26, 712 test xanh): **dầm cong** (nhịp cung của lưới, vẽ dầm › Cung, thống kê theo cung, trim / mặt cắt / 3D);
  **vẽ tường cong bằng chuột** (Cung tiếp tuyến / Qua 3 điểm / Thẳng, như PLINE) + **grip giữa cung**; nét tường / dầm / biên sàn / phòng / hatch vẽ
  bằng **cung thật**; **diện tích / chu vi sàn và phòng theo công thức cung** (`ArcFit`). Chi tiết: spec grid-v2 "Ghi chú G5b". Chờ thử F 454–465.
- **G6 đã code** (cùng nhánh / PR #26, 723 test xanh): **cấu kiện đi theo lưới** — sửa lưới (bảng, mini panel, grip, vẽ trục) → cột / dầm / tường đã gắn dời theo,
  giữ độ lệch tâm, cột xoay theo trục, dầm cong theo cung mới, tên dầm theo tên trục; hỏi "Dời theo / Bỏ qua lần này" kèm số lượng; một lần U trả lại; mất trục →
  bỏ gắn + báo; tắt ở bảng lưới. Chi tiết: spec grid-v2 "Ghi chú G6". Chờ thử F 466–475.
- **G7 đã code** (cùng nhánh / PR #26, 728 test xanh): **mặt cắt dọc trục** (Mặt cắt › Trục), **mẫu lưới cá nhân** (★, `%AppData%\TPArch\Grids`), ô Dài dầm cong
  = dài cung, tên bản vẽ chừa chỗ dim quạt; **hướng dẫn người dùng** `docs/user-guide/luoi-truc-v2.md`. Chi tiết: spec grid-v2 "Ghi chú G7". Chờ thử F 476–481.
  **Hết chặng G.** PR #26 đã merge.
- **I9 đã code** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #26, 738 test xanh — người dùng chọn "Tách đủ" 27/10, ADR-0012): **mỗi trục lưới
  là một block `TPA_TRUC_…`** có thuộc tính TEN / TEN_2 (đối tác bấm đúp chỉ thấy tên trục đó); block lưới `TPA_LUOI_` thành neo trống. Đổi tên / MOVE (đổi khoảng)
  / ERASE / COPY một trục, hay MOVE / COPY cả lưới bằng AutoCAD thường → tool đọc lại vào lưới chung, cấu kiện đi theo (không hỏi, U lùi được); xoay riêng /
  lật / dời trục cung → không nhận. Bộ áp đối tác (tab Đối tác › Áp hết). Chi tiết: spec interop "Ghi chú I9". Chờ thử F 482–494.
- **G8 đã code** (cùng nhánh / PR #27, 744 test xanh — người dùng gửi ảnh 27/10): **thêm hệ trục từ nét CAD vào lưới đang có** — nút "＋ Thêm từ nét CAD…" trong bảng
  lưới (bảng tạm đóng → chọn nét → mở lại, hệ mới ở cuối, đúng chỗ nét, tên đánh tiếp, nét trùng trục cũ bỏ qua); Nét CAD → trục hỏi [Thêm vào lưới / Thay lưới].
  Sửa giao diện bảng lưới theo ảnh (chữ bị cắt, nút 2 cột, hộp Kiểm tra trống có dòng nhắc). Chi tiết: spec grid-v2 "Ghi chú G8". Chờ thử F 495–500.
- **Tầng hầm đã code** (cùng nhánh / PR #27, 758 test xanh — người dùng gửi ảnh bảng tầng 27/10): gõ nhanh ô **Tầng hầm** ("3000 3300" → Hầm 1, Hầm 2), nút
  **+ Thêm tầng hầm**, cột Loại (Hầm / Nền / Mái), ô Cos gõ mét (-3.000, -3) hoặc mm; xem trước có vạch mặt đất + vùng ngầm tô nâu, chữ hầm xanh dương; cao Hầm 1
  tính tới sàn tầng 1 (bỏ qua Nền). Spec `docs/specs/project/README.md` mục Quy tắc. Chờ thử F 501–507.
- **Tách tường đã code** (cùng nhánh / PR #27 — người dùng gửi ảnh 27/10): `TPA_WALL_SPLIT` (nút ✂ trên mini panel tường + tab Tường) — bấm 2 điểm / 1 điểm + Enter /
  gõ C bấm một cạnh → đoạn đó thành tường riêng, được chọn sẵn để đổi Kiểu; cung giữ cung, cửa theo đoạn, tự trim. Spec `docs/specs/walls/wall-split.md`. Chờ thử F 508–514.
- **Xem trước khi tách + gộp tường + bo / vát góc đã code** (cùng nhánh / PR #27 — người dùng gửi ảnh "tường fillet / chamfer" 27/10): rê chuột lúc tách → đoạn sẽ tách
  sáng cam; `TPA_WALL_MERGE` (nút ⧉ Gộp) gộp hai tường nối đầu cùng kiểu (thẳng hàng → một đoạn); `TPA_WALL_FILLET` (nút ◠ Bo / vát góc) bo cung / vát góc đo ở mặt
  trong, xem trước theo con trỏ, góc hai tường riêng tự gộp. Chờ thử F 515–523. **PR #27 đã merge.**
- **Tab Dự án gọn + Hồ sơ dự án đã code** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #27, PR mới — người dùng gửi ảnh tab Dự án 27/10): tab chỉ
  còn Tên công trình / Chủ đầu tư / Địa điểm / **Ghi chú** (ô cos ±0.000 cũ chuyển vào ghi chú, `tpa.project` schema 3); Đơn vị thiết kế / Người vẽ sang ⚙ Tiêu chuẩn ›
  7. Khung tên; thẻ **Hồ sơ dự án**: ⤓ Lưu / ⤒ Nạp file `.tpaproj` (mọi thiết lập của bản vẽ + thư viện cá nhân, tự sao lưu trước khi nạp) và ↺ Về mặc định của tool.
  Spec `docs/specs/project/project-package.md`. Chờ thử F 524–532. **PR #28 đã merge.**
- **Giao diện gọn + quy tắc chữ ít / icon trước** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #28, PR mới — người dùng góp ý ảnh tab Dự án 27/10):
  Lưu thành icon cạnh tên tab (`TPArch.UI.Shell.TabHeader.Actions`, style `Tpa.IconButton` / `Tpa.Icon.*`), bỏ thanh Lưu / Bỏ thay đổi ở đáy (Dự án, Chú thích);
  Hồ sơ: 3 nút icon Xuất / Nạp / Gốc; hộp Xuất / Nạp mở ở thư mục lần trước → thư mục bản vẽ, Nạp chọn sẵn file mới nhất. Quy tắc mới AGENTS.md "Nguyên tắc giao diện"
  mục 11–13 + `docs/specs/ui/README.md`. Chờ thử F 533–538.
- **Tầng đang vẽ luôn thấy** (cùng nhánh / PR #29 — người dùng gửi ảnh tab Trục & Cos 27/10: vẽ không biết đang ở tầng nào): ô tầng ở đầu khung palette (mọi tab,
  bấm → chọn tầng / Theo khung đang xem / Thiết lập tầng…), ô tầng trên thanh trạng thái AutoCAD, tầng tự đổi theo khung mặt bằng đang xem (như Revit), lệnh
  `TPA_LEVEL_UP / _DOWN`; tab Trục & Cos bỏ thẻ tầng đang vẽ, bấm dòng tầng để chọn. Toàn tool: thanh cuộn mảnh tối + ComboBox tối. Quy tắc AGENTS.md mục 14–15.
  Spec `docs/specs/project/working-level.md`. Chờ thử F 539–549 (chỉnh icon, kiểu tường, chữ nhắc: F 569–571).
- **Thao tác vẽ nhanh như CAD / Revit** (cùng nhánh / PR #29 — người dùng gửi ảnh tab Tường + đặt cửa 27/10): bảng ⌨ Phím tắt (gõ tắt lệnh ghi vào acad.pgp —
  TT tường, CC cửa…; phím trong lệnh ở vùng tay trái, gán lại được — ADR-0013); Space = xong khi vẽ tường / đặt cửa; F lật, V vào / ra, Tab = ô gõ số đè
  lên dim cửa; hình tạm nét đứt cam chạy theo con trỏ, Tab / F vẽ lại ngay; mini panel đứng yên ở chỗ kéo tới (nhớ); bước kéo cửa làm tròn theo nách gần;
  tab Tường / Cửa: nút chính cam đặc, icon sửa, kiểu tường có hình cấu tạo. Quy tắc AGENTS.md mục 16–19. Spec `docs/specs/ui/shortcuts.md`. Chờ thử F 550–566.
- **Sửa lỗi Tab nhập dim tường / cửa** (người dùng báo 28/10): Tab đầu tiên mở dim đầu của đối tượng mới chọn; ô số không tự tắt khi vừa hiện; ô số khi đặt
  cửa đúng chỗ số dim (không lệch theo OSNAP); đang gõ dở ở Dynamic Input thì Tab / F / V… thuộc AutoCAD. Chờ thử F 574–577.
  **PR #29 đã merge** (mọi mục từ "Giao diện gọn" tới đây).
- **Hình tạm cửa khi Tab + hình mẫu kiểu tường** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #29, PR mới — người dùng gửi ảnh 28/10): đặt cửa bấm
  Tab → cửa tạm + dim tạm giữ nguyên trên bản vẽ trong lúc gõ số, dim đang gõ tô cam (`OpeningPlacementJig.Freeze`); hình mẫu kiểu tường vẽ đúng mẫu hatch của
  vật liệu (đọc file .pat) + dải vữa hai mặt, bám phải cạnh bề dày, mã dài tự cắt "…" (`WallTypeSwatch`). Người dùng thử 28/10: hình tạm giữ được nhưng ô số
  nhảy lên góc trên trái → sửa (`ShowModalWindow(..., false)`, không cho AutoCAD khôi phục vị trí); hình mẫu chưa đúng hoa văn → không nhớ danh sách mẫu hatch rỗng
  lúc mới mở + mẫu dự phòng Core `BuiltInHatchPatterns`. Chờ thử F 578–582.
  Thêm (ảnh 28/10): bật / tắt lớp vữa bọc từng đầu tường (mini panel sửa tường, hàng "Vữa đầu" Trái / Phải hoặc Dưới / Trên — `Wall.NoStartCoat / NoEndCoat`,
  Core `WallEnds`); grip dời tường đúng giữa tim (Core `WallGripRules.MoveGripPoint`). Căn lại hàng ô chọn mini panel (ảnh 28/10). Chờ thử F 583–586.
  **PR #30 đã merge.**
- **Vữa bọc má cửa** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #30, PR mới — ảnh 28/10): tường có trát → má cửa có lớp vữa (lõi lùi vào, nét
  trát quay vào má), tắt từng cửa ở mini panel cửa "Vữa má cửa" (`WallOpening.NoJambCoat`). Spec wall-joins.md. Chờ thử F 587–589.
  Tab Cửa làm lại theo tab Tường (ảnh 28/10): nút chính + hai nút phụ icon (Thư viện / Thay cửa), hàng SỬA icon, kiểu cửa có ký hiệu thu nhỏ (`Views/DoorTypeSwatch`
  — vẽ bằng `OpeningSymbolGeometry`), mini panel cửa hàng icon. Icon mới `Tpa.Icon.Move / Swing / Library / Replace`. Chờ thử F 590–592.
  Sửa (người dùng báo 28/10): mỗi thao tác trên mini panel cửa làm bảng tắt — vẽ lại tạo block cửa mã mới → chọn lại cửa (`ReselectDoor`) sau sửa nhanh / grip / Dời;
  bảng thống kê cập nhật ngay trong `TPA_OPENING_QUICKEDIT` (bỏ lệnh gửi thêm), `TPA_WALL_SCHEDULE_UPDATE` giữ lựa chọn. Chờ thử F 593–595.
  **PR #31 đã merge.**
- **Bo góc đặc** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #31, PR mới — ảnh 28/10): lệnh `TPA_WALL_CORNERFILL` (gõ tắt BD, icon ở tab Tường + mini panel)
  lấp góc trong chỗ thân phụ chạm tường bằng cung bo / vát, hatch + trát theo, tường kia hở mép. Dữ liệu `Wall.CornerFills` (Core `CornerFill`). Spec wall-joins.md
  "Bo góc đặc". Chờ thử F 596–600.
- **Thao tác theo nhịp AutoCAD** (cùng nhánh / PR #32 — người dùng yêu cầu 28/10, quy tắc AGENTS.md mục 21): gõ tắt = gõ tắt AutoCAD + 1; MỖI lệnh riêng, thiết
  lập riêng NHỚ LẠI (`CommandMemory` → `%AppData%\TPArch\commands.json`): F1 bo (bán kính mặc định 0, R đổi, không hỏi lại), CHA1 vát (D), TR1 cắt (`TPA_WALL_TRIMCAD`),
  EX1 kéo dài, O1 offset (D), CO1 chép (O chế độ), AR1 mảng (C / R / S). Rê → tim tường sáng cam + xem trước; Core `WallFillet` + `WallEdits`. Icon từng lệnh ở tab
  Tường (Chép / Mảng cả mini panel), rê chuột hiện "Tên · gõ tắt". Bộ phím đã lưu v2 → v3 thêm gõ tắt mới. Spec shortcuts.md "Lệnh theo nhịp AutoCAD".
  Chờ thử F 601–616. Việc tiếp: M1 / MI1, Shift trong TR1 / EX1, tường cong ở EX1 / O1; áp quy tắc cho cột / dầm / phòng.
  Lần 4 (ảnh "xây tường rỗng" 28/10): Tách = BREAK (BR1; chỗ bấm = điểm 1, F chọn lại, X xóa đoạn giữa — nhớ), Gộp = JOIN (J1; nhiều tường một lần, Core
  `WallMerge.MergeAll`); bo góc đặc thôi là lệnh riêng → phím T của F1 / CHA1 (uốn tường ↔ bo đặc, nhớ riêng; Core `WallFillet.LocateFill / Fill`); mini panel
  "Bo đặc": Xây rỗng + dày Vỏ (`CornerFill.Hollow / Shell`, cung đồng tâm R + vỏ); CHA1 trên góc đã bo bỏ cung vát lại, F1 trên góc đã vát bo lại
  (`WallFillet.Sharpen`). Bộ phím v4 (TC → BR1, GT → J1, bỏ BD). Chờ thử F 596–600, 617–623.
  Lần 5 (ảnh thử CHA1): bo / vát đặc trên MỘT tường liền gấp góc → tự tách tại góc rồi bo; từ khóa hiện "Tên (chữ)" do AutoCAD tự ghép `[…/…]` (mọi từ
  khóa sáng, bấm được); M = "Nhiều góc". Chờ thử F 624–626.
- **Giao diện tab Trục & Cos + bảng Tầng & cao độ** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #32, PR mới — ảnh 29/10 "thiết kế đẳng cấp"):
  nút chính cam có icon mỗi nhóm, tóm tắt chữ mờ, bảng tầng có tiêu đề cột, hàng icon lưới; bảng tầng: Tạo nhanh thẳng cột + đơn vị, thanh icon, cột số căn
  phải, chú giải màu trong ô xem trước, Hủy + Lưu (chính), bỏ ô tầng đang vẽ trùng. Mẫu "bảng giữa màn hình" ghi vào AGENTS.md mục 19. Chờ thử F 627–633.
  Lần 2: tab Cấu kiện + bảng Kiểu cột / dầm / sàn / Lanh tô cùng mẫu (danh sách kiểu có hình tiết diện `SectionSwatch`). Chờ thử F 634–637.
  Việc tiếp: các tab còn lại theo cùng mẫu (bảng lưới xong — mục dưới).
- **Tách rời tường X1** (như EXPLODE — nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #33, PR mới — ảnh 29/10): `TPA_WALL_EXPLODE`, Core
  `WallSplit.Explode`, icon tab + mini panel, bộ phím v5. Chờ thử F 638–641.
- **Ảnh nhỏ Trục & Cos + bảng lưới** (cùng PR với X1 — ảnh 29/10 "khó nhìn quá", "không có nút lưu"): ảnh nhỏ vẽ riêng cho cỡ palette (chữ 11 px, bóng
  trục to, không dim), bấm ảnh mở bảng; bảng lưới làm lại theo mẫu bảng giữa màn hình: Hủy + nút cam Lưu, thẻ Mẫu lưới có Lưu mẫu luôn bấm được (tên trống
  = tự đặt), thanh icon thêm / xóa, nhãn ngắn + đơn vị. Chờ thử F 642–647.
- **Vẽ tường: F đường vẽ, Tab gõ dim tạm** (cùng PR #34 — ảnh 29/10): đoạn tạm có dim tới tường song song hai bên; Tab mở ô số đè lên dim (dời đoạn đang vẽ);
  lần 2 (ảnh): bỏ dim dài chồng số, số MText căn giữa, dim màu cam, gợi ý Tab trước F, ô phím Đường vẽ = F; sửa hình tạm không vẽ lại sau phím / mini panel (`CursorNudge`); bộ phím v6. Chờ thử F 648–653.
- **Sửa lỗi mất mép ở góc gấp** (cùng PR #34 — ảnh 29/10): tường chạm chữ T đúng góc gấp của tường gấp khúc → khoảng hở lố qua góc ăn mất mép nhánh kia;
  Core `WallJoiner.AddGap` (hở theo từng đoạn, dừng ở đỉnh) + `WallPathFrame.Extract` (đầu nét ở đỉnh = góc vát). Chờ thử F 654.
- **Ảnh 29/10 (3 lỗi)**: tường không nối khi tường dọc vẽ tới mặt xa của cặp thẳng hàng (`InsideBody` chỉ chặn tường đi QUA hẳn) + Trim giao báo lý do không nối
  (`WallJoinResult.Invalid / Off`); dim ảo cho tường gấp khúc / kín theo từng đoạn (`TempDim.Segment`, `MoveWall(…, segment)`); hai dim ảo cùng một đường.
  Chờ thử F 655–657. Nếu F 655 vẫn lỗi: xin người dùng ảnh dòng lệnh sau Trim giao tường.
  **PR #34 đã merge** (X1 tới đây).
- **Tab ⚙ Tiêu chuẩn làm lại** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #34, PR mới — ảnh 02/11 "dựa vào các quy tắc hãy nâng cấp tab này"):
  icon Gốc + Lưu cạnh tên tab, bỏ hàng nút đáy (Bỏ thay đổi, Áp dụng lại cho tường → ⟳); nhóm không đánh số; bảng Vật liệu / Ký hiệu cửa có chữ mờ đếm + icon ＋ /
  thùng rác, cột Mã → Hình → Số, giải thích vào chú thích rê chuột; ký hiệu tag hiện 3 ô hình (bấm = mở bảng); cao chữ là chữ mờ; nhóm Chiều cao tường bỏ (chỉ còn
  thẻ nhắc + nút "Theo tầng" khi bản vẽ cũ có cao cố định). Spec `docs/specs/settings/settings-tab.md`. Chờ thử F 658–666.
  **PR #36 đã merge.**
- **Nhớ mọi thiết lập trên máy + tự cập nhật** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau PR #36, PR mới — người dùng yêu cầu 02/11):
  - Quy tắc mới AGENTS.md mục 22: mọi lựa chọn của người dùng nhớ trên máy (`TPArch.UI.State.ToolState` → `%AppData%\TPArch\state.json`, Core `UserState`).
    Đã nối: đường vẽ / lệch / cao tường, bước nhảy, tự trim giao, kiểu đang chọn (tường, cửa, cột, dầm, sàn), cửa lần trước + vị trí đặt cửa, đồ nội thất, phòng mới.
  - Tự cập nhật (ADR-0014; người dùng chốt: repo phát hành CÔNG KHAI riêng `TP-Arch-releases`, tool chỉ tải + báo, người dùng tự tắt / mở AutoCAD): Host `Updates/`
    (`UpdateService`, nút ⬆ đầu khung `UpdateChip`, bảng `UpdateDialog`, lệnh `TPA_UPDATE`, mục Có gì mới ở tab Trợ giúp), cài khi AutoCAD đóng (`apply.ps1`).
    `release.yml` lấy ghi chú từ `docs/CHANGELOG.md` mục "Chưa phát hành", đăng sang repo công khai bằng secret `RELEASES_TOKEN`, rồi đổi mục thành số phiên bản.
  - **CHỜ NGƯỜI DÙNG**: làm `docs/user-guide/cap-nhat-tu-dong.md` (tạo repo `TP-Arch-releases` có README + token + secret). Máy đang dùng 0.1.0 cài tay một lần.
  Chờ thử F 667–677.
  **PR #37 đã merge; người dùng đã phát hành 0.2.1** (cập nhật tự động chạy — ảnh 02/11 "0.2.1 là bản mới nhất").
- **Gộp thiết lập vào tab dùng nó + bảng hatch** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau 0.2.1, PR mới — ảnh 02/11):
  - Tab ⚙ Tiêu chuẩn bỏ Ký hiệu cửa (→ bảng `TPA_DOOR_CATEGORIES`, nút **Loại cửa** ở tab Cửa) và Ký hiệu tag (→ tab Chú thích, ô hình + `TPA_TAG_SYMBOLS`). Tab Chú thích
    làm lại theo mẫu (nút chính có icon, icon phụ, bỏ chữ dài).
  - Bảng chọn hatch: đọc .pat đúng mã chữ (UTF-8 / mã Windows của máy — hết ô vuông), thêm mẫu người dùng đã cài (file `<tên>.pat` trong Support + `%AppData%\TPArch\Hatch`,
    vẽ bằng CustomDefined), nút **Thêm thư viện** tách thư viện .pat thành từng file + thêm thư mục vào Support. Core `PatLibrary`.
  Chờ thử F 678–685.
  **PR #38 đã merge; người dùng phát hành 0.2.2.**
- **Sửa tự cập nhật** (ảnh 02/11: tải 0.2.2 xong, tắt / mở AutoCAD vẫn 0.2.1; nút "⬆ 0.2.2" bị cắt chữ): bỏ cài lúc `Terminate`; tiến trình chờ chạy ngay khi tải xong + mỗi lần
  mở AutoCAD còn bản chờ, tạo qua WMI (không bị đóng theo AutoCAD), script `-EncodedCommand` (Core `UpdateApplyScript`), mutex, log `apply.log`. Nút ⬆ chỉ icon.
  **Máy 0.2.1 / 0.2.2 phải cài tay bản kế tiếp một lần** (bộ cũ không cài được). Chờ thử F 686–688.
  **PR #39 đã merge; người dùng phát hành 0.2.3** (cài tay một lần trên máy 0.2.1 / 0.2.2).
- **Triển khai phòng — chặng TK** (người dùng gửi kế hoạch "Room BIM Generator" 02/11; chốt: dùng mô hình BIM chung, polyline chưa có tường → dựng tường bao, mặt
  bằng điện để sau — ADR-0015, spec `docs/specs/project/room-deploy.md`). **TK1 đã code** (nhánh `claude/jolly-feynman-2xr104` làm lại từ `main` sau 0.2.3, PR mới):
  Core `Interior/RoomGeometry` (kiểm tra polyline, phân tích, 4 mặt đứng gợi ý cho mọi dạng phòng, điểm tag trong phòng), `Room.FixedBoundary / FloorFinishThickness /
  CeilingThickness`, lệnh `TPA_ROOM_FROM_PLINE` (Nội thất), `TPA_WALL_AROUND` (Tường). Người dùng: "làm hết các tk rồi test 1 lần" → **TK2–TK5 cũng đã code** cùng PR #40:
  TK2 Core `Project/RoomDeploy*.cs` (`tpa.roomdeploy`, `RoomDeployRules.Build` — mặt bằng phòng + mặt đứng cắt từ khối mô hình, `SectionCutter` maxDepth), Cad
  `Services/RoomDeployRenderer` (chép mặt bằng + XCLIP, dim thật, cos), ⟳ trong `ViewUpdater`; TK3 tab **Triển khai** + `TPA_ROOM_DEPLOY` bảng có xem trước
  (`Views/RoomDeployDialog` + `RoomDeployPreview`), dịch vụ `IRoomBuilder` (Nội thất) / `IWallBuilder` (Tường); TK4 mặt bằng kịch bản + khung bản vẽ; TK5 mẫu
  (`RoomDeployPresets`, %AppData%\TPArch\RoomDeploy). 967 test xanh. **PR #40 đã merge.** F 689–694 còn dùng; F 695–706 thay bằng bộ thử TK6–TK12. Sau: mặt bằng điện, bấm cửa trên mặt đứng → mini panel.
- **Triển khai phòng làm lại TK6–TK12** (review dài + ảnh IGCONS của người dùng 02/11; kế hoạch duyệt 03/11; ADR-0016, spec room-deploy mục TK6–TK12), nhánh
  `claude/jolly-feynman-2xr104` làm lại từ `main`, PR mới: bộ = neo `TPA_TK_PHONG_` + nét rời có XData `TPA_REPR` (⟳ giữ sửa tay, bộ cũ tự chuyển), bấm nét → cấu
  kiện gốc + tô sáng (`RoomDeployWatcher`), sửa mô hình → `TPA_ROOM_DEPLOY_SYNC` tự chạy; mặt cắt diện tường (sàn / trần / cửa / lanh tô / dầm / len, mỗi lớp một
  hatch), cấu tạo phòng + mặc định ⚙ Tiêu chuẩn (`ProjectSettings.Construction`); mặt bằng sinh từ dữ liệu (hết XCLIP), tag né đồ; tiêu đề / layer / nét in chuẩn;
  khổ giấy A4–A0 + tỷ lệ tự + viền bao; xem trước tương tác + bảng chia nhóm. 978 test xanh. **Chờ người dùng thử một lần F 695–706** (thay F 695–706 cũ).
  Để sau: grip trên hình triển khai, mặt bằng lát gạch / trần giật cấp, mặt cắt không gian, bảng thống kê theo phòng, hình đứng đồ nội thất.
- **Sửa khung giấy đè hình** (ảnh thử 03/11 sau 0.2.4: chọn A3 ở 1:50, khung A3 nhỏ hơn bộ, đè mặt cắt dưới): khổ chọn không vừa → tự thử bố trí lưới / hàng;
  vẫn không vừa → khung dùng khổ gợi ý lớn hơn (`DeploySheet.PlacePaper`) + cảnh báo; khoảng cách hình 10 mm giấy. PR #43 — chờ thử 2 dòng F cuối. Cùng PR: `NuGet.Config` ở gốc repo (chỉ nuget.org) — máy mới thiếu nguồn nuget.org báo NU1100 khi THU-NHANH.
- **Tự cập nhật 0.2.4 → 0.2.5 chưa lên ở lần mở lại đầu** (ảnh apply.log 03/11: chỉ một dòng `waiting`, AutoCAD mở lại sau ~1 phút; 0.2.3 → 0.2.4 cũng phải tắt / mở
  2 lần): tiến trình cài vẫn sống, chờ vì còn acad.exe (AutoCAD cũ chưa thoát hẳn / còn cửa sổ khác). Sửa: log ghi mã acad.exe đang chờ + mỗi lần đổi, kiểm lại sau 2 giây,
  mở AutoCAD khi còn chờ → dòng lệnh báo "đã tải nhưng CHƯA cài", lời nhắc "tắt HẾT, đợi 15 giây". Nếu vẫn lỗi: xem log mã tiến trình để biết acad.exe nào treo;
  cách chắc hơn (để sau): DLL nạp nhỏ trong gói tự đổi thư mục bản mới lúc AutoCAD khởi động.
- **Triển khai phòng TK13** (review lần 2 03/11 + 3 ảnh; chốt: mô hình gốc giữ chỗ, thiếu sàn / trần vẽ theo cấu tạo phòng, mỗi hình một khung mặc định): ký hiệu = block thuộc
  tính (`DeploySymbol`), mặt cắt dim 2 hàng + ghi chú cấu tạo, viền bọc dim + mm giấy + global width, mỗi hình một khung + tỷ lệ riêng, dim / nội thất xám, xem trước sửa góc
  bo + hatch. Spec room-deploy mục TK13. Chờ thử F 711–715. Còn để sau: grip trên hình, mặt bằng lát gạch / trần giật cấp, hình đứng đồ nội thất.
- **Lưu ⚙ Tiêu chuẩn tự vẽ lại** (ảnh 02/11: "chỉnh hatch vật liệu xong không có chỗ nào cập nhật lại cho bản vẽ"): `TPA_SETTINGS_SAVE` có đổi → xếp hàng
  `TpaCommandNames.RefreshAll` (dùng chung với ⟳ đầu khung). Nhánh `claude/jolly-feynman-2xr104` làm lại từ `main`, PR mới. Chờ thử F 707.
- **Sửa lỗi vẽ tường** (người dùng gửi ảnh 27/10): hai vách chạm hai bên một tường liền không còn bị nối thẳng xuyên qua (hatch chữ X, đứt nét) → hai
  thân phụ chữ T; đầu tường hở có trát được bọc lớp vữa. Spec `docs/specs/walls/wall-joins.md`. Chờ thử F 572–573.
- **Sửa lỗi Ctrl+Z phải bấm nhiều lần** (người dùng báo 27/10 khi bật "Theo khung đang xem"): mọi chỗ ĐỌC bản vẽ ngoài lệnh dùng `doc.ReadOnly` (không khóa
  document — khóa ngoài lệnh tạo bước UNDO rỗng). Quy tắc AGENTS.md mục 20 "không xung đột với AutoCAD mặc định". Chờ thử F 567–568. Còn để ý: bước đồng bộ tự
  động sau khi sửa đối tượng tool bằng lệnh AutoCAD (`EditSync`) là một lệnh riêng → có thể cần 2 lần Ctrl+Z — chờ người dùng thử / quyết.

- **Sửa THU-NHANH.bat trên máy chưa clone git** (07/11): người dùng bấm THU-NHANH.bat trên máy khác (tải ZIP, chưa clone) → lỗi "not a git repository".
  Sửa: `thu-nhanh.ps1` tự `git init` + `git remote add origin` nếu thư mục chưa có `.git`; bỏ stash lần đầu (file từ ZIP không cần giữ). Cập nhật hướng dẫn
  `docs/HUONG-DAN-QUY-TRINH.md`. Nhánh `claude/jolly-feynman-2xr104`, PR mới.

- **Quy chuẩn UI v2 (06/11, chặng UI5, ADR-0017)** — người dùng xem demo (canvas https://claude.ai/artifact/NeXE1fiC2o2kLeCfZ9kTPA) rồi chốt "lưu quy chuẩn +
  thay đổi toàn diện, giao 1 đợt, có hiệu ứng nhẹ". Quy chuẩn: `docs/specs/ui/design-system.md` (token, control dùng chung, phản hồi, checklist) + AGENTS 23–28 +
  agent `ui-reviewer` + template module / skill. Code: Core `Feedback/ToastBook · ProgressSteps · ThemeColors`, `Selection/SelectionMix`, `Project/WorkflowProgress`,
  `Updates/ReleaseNotesGate`, `UserState.RemovePrefix` (+ test); test `Repo/XamlResourceTests` (chặn key thiếu / hex / brush StaticResource trong XAML — chạy CI Linux);
  theme (nền cấp 3, Info, *Soft, token, style ngầm ToolTip / CheckBox / Radio / ProgressBar, viền bàn phím, style dùng chung, `Tpa.Preview.*` + `PreviewColors`);
  `TPArch.UI.Controls` (EmptyState, HintBar, FieldError, Motion), `Feedback/Toasts`, `Shell/ShellContext`; khung palette (thông báo nhỏ đáy, dòng ngữ cảnh, chuyển tab
  mờ dần, `SelectById`); mini panel chip "Chỉ chọn"; Host (`ShowPaletteTab`, `TPA_REFRESH_DONE`, `TPA_SELECT_ONLY`, `MixedSelectionWatcher`, `WhatsNewDialog`, Trợ giúp ›
  Hiện lại gợi ý); Cad `CadProgress`, `SelectionCensus`; module: chân bảng chuẩn 6 bảng, EmptyState 2 chỗ, HintBar 5 tab, thông báo nhỏ trong `Run` / `PrintWarnings` + lệnh
  dài, tiến độ vẽ lại tường / cập nhật khung nhìn, khối Quy trình tab Dự án (`WorkflowViewModel`, `Services/WorkflowWatcher`). Biên dịch C# trên Linux (lớp giả XAML): sạch;
  XAML chỉ kiểm được bằng check `release` của PR. Chờ thử F 716–735.

## Cách người dùng làm việc (chốt 24/10)

- Vibe code **chỉ trên web** (claude.ai…). PC `D:\Vide code\TP-Arch` = bản sao để thử, không sửa tay.
- Cuối phiên AI báo **tên nhánh** → người dùng chạy `THU-NHANH.bat` → thử trong AutoCAD → merge PR → tự phát hành.

## Việc tiếp theo (theo thứ tự, `docs/plan.md`)

1. **G0**: dim / tag (PR #5 đã merge) + sửa 25/10 (`claude/tags-v3-block-attr`) — chờ thử mục F 263–286.
2. **Thử chặng I trong AutoCAD** (F 287 → 397) + sửa lỗi; chặng I đã code hết (I1 → I8d).
3. **G1b** đã code — thử F 398–405 (merge PR #22 trước, rồi PR G1b).
4. **G2 + G3** đã merge (PR #24) — thử F 406–436. **G4** đã merge (PR #25) — thử F 437–443. **G5 + G6 + G7** đã code — thử F 444–481
   (PR #26 đã merge). **I9** mỗi trục một block + **G8** thêm hệ trục từ nét CAD + **tầng hầm** + **tách / gộp / bo góc tường** — thử F 482–523 (PR #27 đã merge). **Tab Dự án + hồ sơ dự án** — F 524–532 (nhánh `claude/jolly-feynman-2xr104`, PR mới).
5. Người dùng làm `docs/user-guide/cap-nhat-tu-dong.md` rồi phát hành bản 0.2.0 (gồm mọi thứ từ 0.1.0 — xem `docs/CHANGELOG.md`).
6. **R6c** khối lượng → Excel / dự toán, rồi R7 (in hàng loạt), R8.
   Để sau bản 1 (spec grid-v2 "Ghi chú G7"): dim tạm tường / dầm cong + khi vẽ trục, mini panel chế độ vẽ trục, grip uốn đoạn thẳng thành cung,
   sàn / phòng đi theo lưới, dim góc / bán kính trong trích đoạn.

## Chờ người dùng thử trong AutoCAD

- **Tối ưu tốc độ A–E** (16/12, nhánh `claude/toi-uu-toc-do`) — F 1800–1807: `TPA_PERF` trên file nhiều bộ triển khai (không có chữ "KHÁC"), sửa tường / cửa → bộ cập nhật đúng,
  đồng bộ không đổi < 1 s, bấm ký hiệu, Áp trần, bảng thống kê trên bản vẽ mới, tường từ nét đối tác hatch chồng lệch, log không lỗi mới. AI đã thử bằng script trên bản sao
  Kim Ton + bản vẽ trống; chưa thử bộ theo dõi sau lệnh (chạy lúc rảnh) và chuột thật.

- **Thư viện cửa TP_Doors** (15/12, nhánh `claude/thu-vien-cua`) — F 1738–1750: thư mục 4 phần, cửa sổ Thư viện mới, ô chọn nhanh cạnh panel cửa / bảng Mã cửa, đổi đường dẫn
  sang Google Drive. AI đã thử phần dữ liệu + ảnh giao diện; chưa thử bằng chuột thật (focus ô chọn nhanh, Ctrl+C hủy lời nhắc khi bấm thật).

- **Lưới trục chồng nhiều lớp** (23/11, nhánh `claude/jolly-feynman-2xr104`) — F 910–912: Core `GridAxisSync` bỏ bản chép trục đè đúng chỗ (trước đây thành chỗ đặt
  lưới mới tại chỗ cũ), `GridStacking` (không tạo chỗ đặt đè), `GridRenderer.SweepStackedAxes`, ⟳ gộp lưới đã chồng (`GridSync.RemoveStacked`). Spec grid-v2 "Ghi chú lưới
  chồng". Chưa thử trong AutoCAD (phiên web, không vào được máy người dùng). Chưa rõ thao tác nào trên máy người dùng sinh ra bộ trục thừa đầu tiên — nhờ người dùng
  kể lại các bước nếu sau ⟳ vẫn chồng lại.
- **Mini panel nét đứt làm lại (V4b)** (10/11, cùng nhánh) — F 802–806: người dùng thử P3 không có nét đứt (kiểu chung "Ẩn" cũ). Hỏi 3 câu → con mắt ở panel trích đoạn (ẩn chỉ
  theo phòng, `DeployMarkup.HideLocal` chuyển dữ liệu cũ), nút gạt [Mọi phòng | Phòng này], ⚙ phần Nét (`DeployLineStyle`: độ dày 0,25 mm giấy, kiểu nét, tỉ lệ nét, layer, màu).
  Spec room-deploy mục V4b. Đã thử AutoCAD bằng kịch bản: ⟳ → nét đứt độ dày 12,5 ở 1:50. Chưa thử: giao diện panel (kịch bản không bật được panel).
- **Palette không nhảy khi chọn / bỏ chọn** (09/11, cùng nhánh) — F 801: `TpaShell.xaml` dòng mô tả tab + chip ngữ cảnh chung một ô cao 22 px, một dòng; rút gọn mô tả tab ≤ ~40 ký tự.
- **Bóng trục = block riêng theo quy chuẩn ký hiệu** (09/11, cùng nhánh `claude/thu-song-song`, ADR-0020) — F 795–800: block `TPA_BONG_TRUC_` 1:1 mm giấy, Scale = tỷ lệ
  (Ø700 đậm / Ø800 mảnh / 4 vạch R500 / chữ 350 Arial 0,8 Middle ở 1:100), sửa chữ bóng = đổi tên trục, xóa / dời bóng → vẽ lại trả về. Mặt cắt / trích đoạn / bộ triển
  khai dùng cùng block. Đã thử AutoCAD 2021 bằng script tự động (THU-SONG-SONG `-Script`): bản vẽ cũ tách bóng khi đồng bộ, đổi tên ở trục cũ / ở bóng, xóa bóng → hiện
  lại; COPY trục + bóng gõ tên → trục mới đúng tên (kèm sửa lỗi có từ I9: COPY trục không ra trục mới — `ToolBlocks` dọn nhầm block vừa tạo); ảnh chụp đúng mẫu.
  Chưa thử: quét file đối tác, mặt cắt / trích đoạn trên ảnh, lưới xiên / cung. F 795–800.
- **Thử song song trong AutoCAD thứ hai** (09/11, nhánh `claude/thu-song-song`, ADR-0019) — F 791–793: `THU-SONG-SONG.bat` → `tools/thu-song-song.ps1` (test → build →
  chép bản build sang `artifacts\thu-song-song\<giờ>` → đóng AutoCAD thử lần trước theo mã tiến trình đã ghi → mở AutoCAD với biến `TPARCH_DEV_BIN`). Gói cài nạp
  `TPArch.Loader.dll` (cửa vào) thay cho `TPArch.Plugin.dll`. Đã thử thật trên máy người dùng (AutoCAD 2021): mở thường → bản cài; script → bản chép; chạy lại → chỉ
  AutoCAD thử bị thay. Máy đã cài bản cũ phải cài lại một lần (THU-NHANH). Script cũ `hot-reload.ps1` (Antigravity, chưa commit) bỏ — nó NETLOAD bản build nhưng
  AutoCAD vẫn chạy bản cài (cùng tên assembly).
- **Ký hiệu hướng nhìn** (09/11, Antigravity — commit THẲNG vào `main`: 2cc33fc qua PR #51, ee1f067, a55faa7 không qua PR): block chuẩn 1:1 (Ø 6,5 mm giấy, chữ 2 mm Arial
  0,8, chữ giữa 4 khoang), `BlockScaling.Uniform`, chèn với Scale = tỷ lệ bản vẽ (1:100 → 100, Ø 650 → người dùng tăng lên Ø 700 ngày 09/11 — `DeployMarkupRules.ElevationRadius` = 3,5 mm giấy, chữ dời theo); nét `A_Symbol`, chữ `A_Text`. Chưa có nhật ký phiên / F riêng.
- **Triển khai phòng workflow v2 — V3 + V4** (08/11, nhánh `claude/room-deploy-v3`) — F 768–790: trên MẶT BẰNG GỐC bộ triển khai vẽ nét đứt bo góc ôm hình phòng,
  ký hiệu hướng nhìn HÌNH THOI 4 ô (mẫu người dùng gửi; ô mặt cắt tắt để trống) dưới tag, ký hiệu trích đoạn "01 / số khung" + leader. Bấm ký hiệu → mini panel
  (`TPA_ROOM_DEPLOY_MARKUP`): tắt hướng = tắt cả mặt cắt; nét đứt cách / bo góc mm giấy áp mọi bộ hoặc "Chỉ nét này"; số trích đoạn, đánh số lại; mẫu tự vẽ (block có
  thuộc tính → thư viện `%AppData%\TPArch\Symbols` + bản sao trong bản vẽ). Dời / EATTEDIT → ⟳ giữ. Đã sửa lỗi ký hiệu mất nét sau ⟳ (ảnh thử V3). Spec room-deploy
  mục "V3", "V4". **Việc tiếp theo**: V5 bản vẽ chi tiết theo mẫu (hỏi từng câu); khung bản vẽ khi bật / tắt mặt cắt (mỗi hình một khung) chưa tự thêm / bớt.
- **Triển khai phòng workflow v2 — V1 + V2** (08/11, PR #49 đã merge) — F 760–767: tab Triển khai bỏ nút Phòng / Tường bao, Mẫu chọn một chạm (= mẫu đang
  dùng); `TPA_ROOM_DEPLOY` hỏi "Bấm vào trong phòng [Bảng (B)/Chọn (C)]" → phòng có sẵn hoặc tự dò thông thủy (`IRoomBuilder.FindBoundary`, như Đặt phòng) + phòng mới tên
  theo ô "Tên phòng mới" của mẫu → bộ theo mẫu KHÔNG mở bảng → bấm chỗ đặt. Phòng có sẵn: mẫu không đổi cao trần / lớp của phòng. Spec room-deploy mục "Workflow v2".

- **Quy chuẩn tiết diện mặc định** (07/11, PR #48) — F 758–759: tường T100 / T200 không trát, T110 = 15 + 80 + 15, T230 = 15 + 200 + 15 (mã = bề dày tổng,
  Id mới `wt-default-t…`); cột / dầm bước 50 mm (200 → 400); sàn 100 / 120 / 150 / 200. Chỉ đổi bộ MẶC ĐỊNH — bản vẽ đã lưu kiểu giữ nguyên. Test dùng bộ
  kiểu cố định `tests/.../Components/ComponentFixtures.cs` (không phụ thuộc mặc định).
- **Cột theo ảnh review** (07/11, PR #48) — F 754–757: nét cột A_Structure slab, hatch theo VẬT LIỆU kiểu cột (mặc định BTCT BT-01, mật độ vật liệu) trên A_Hatch;
  **tường dừng ở mặt cột** (Core `WallColumnCut` + `Geometry/ConvexClip`, sổ Cad `Interop/WallCutters`, `ColumnCutterSource` / `WallColumnRefresher`). Còn để sau:
  khối lượng tường chưa trừ cột; mặt cắt / triển khai / 3D chưa cắt tường theo cột; trát bọc cột; ERASE cột bằng AutoCAD → tường liền lại ở lần ⟳.
- **Layer công ty + dim ảo tự né** (07/11, PR #48) — F 747–753: dim ảo không đè tường / không dính chữ / thẳng hàng; layer mặc định A_* đủ thuộc tính.
- **Hatch vật liệu** (07/11, PR #48) — F 739–743: bộ vật liệu theo bảng công ty, cột "Mật độ", hatch đúng mật độ ở mọi tỷ lệ / bản vẽ inch-mm / khung triển khai.
  Mẫu riêng BT-01, WOOD7, WOOD2 (đá đổi sang GRAVEL có sẵn) cần có trên máy (Thêm thư viện).
- **Màu kẹt khi đổi sáng / tối** (07/11, nhánh `claude/jolly-feynman-2xr104`, PR mới) — F 736–738: thanh icon, dòng gợi ý, ô Đường vẽ phải cùng chế độ với palette.
  `TpaPalette` giờ là brush có binding (không freeze được). Gồm luôn 2 bản sửa THU-NHANH (checkout --force, repo rỗng) đẩy sau khi PR #47 merge.
- **Quy chuẩn UI v2** (06/11, nhánh `claude/jolly-feynman-2xr104`, PR mới) — F 716–735. Ưu tiên: mở MỌI tab + MỌI bảng một lần (XAML mới chỉ kiểm được trên Windows).

- R6b: dim kiểu VN + tag T1 — mục F 263–272; tag v2 T2–T4 — mục F 273–275; ký hiệu tag 25/10 (`claude/tags-v3-block-attr`) — F 276–286.
- I1 quét file đối tác (`claude/interop-plan`) — F 287–291 (cần máy thứ 2 không có TP-Arch, hoặc AutoCAD chưa NETLOAD).
- I2 tab Đối tác + bảng thay đổi + áp (`claude/interop-i2`) — F 292–298.
- I3 cửa là block riêng + tự đồng bộ + bộ áp cửa (`claude/interop-i3-doors`, PR #9) — F 299–313.
- I4 tường là block có tên + thuộc tính + bộ áp (`claude/interop-i4-walls`, PR #10) — F 314–322.
- I5 cột / dầm / sàn (`claude/interop-i5-components`, PR #11) — F 323–330.
- I6 phòng / nội thất (`claude/interop-i6-interior`, PR #12) — F 331–337.
- I7a ký hiệu cos / tên bản vẽ / khung tên (`claude/interop-i7-symbols`, PR #13) — F 338–344.
- I7b mặt cắt / trích đoạn (PR #14, #15 đã merge) — F 345–353.
- I7c lưới trục (PR #16 đã merge) + sửa review (`claude/interop-i7c-fixes`, PR #21) — F 354–359, 391.
- I7d bảng thống kê / danh mục là AutoCAD Table (`claude/jolly-feynman-2xr104`, PR #17) — F 360–369.
- I8a cửa block động (`claude/interop-i8-dynamic-blocks`, PR #18) — F 370–378 (cần vẽ block động trước: `docs/user-guide/block-dong-cua.md`).
- I8b nhận nuôi (`claude/interop-i8b-adoption`, PR #19) — F 379–386.
- I8c đồ / cos block động (`claude/interop-i8c-dynamic-symbols`, PR #20) — F 387–390.
- I8d ký hiệu mặt cắt block động (`claude/interop-i8d-section-symbols` — chứa cả PR #17 → #21) — F 392–397.
- G1b lưới v2 bên trong (`claude/g1b-grid-layout` — đặt trên I8d) — F 398–405.
- G2a bảng lưới v2 + mẫu nhanh + Nét CAD → trục + Kiểm tra lưới, G2b dim xiên + đoạn thò theo nhóm + cột xoay theo trục + `host`
  (`claude/jolly-feynman-2xr104`, PR #24 đã merge) — F 406–426; G3 sửa lưới trên bản vẽ (cùng PR) — F 427–436.
- G4 lưới quạt / cung (PR #25 đã merge) — F 437–443.
- G5 cấu kiện cong + G6 đi theo lưới + G7 hoàn thiện (PR #26 đã merge) — F 444–481.
- I9 mỗi trục lưới một block + G8 thêm hệ trục từ nét CAD + tầng hầm + tách / gộp / bo góc tường (PR #27 đã merge) — F 482–523.
- Tab Dự án gọn + hồ sơ dự án .tpaproj (`claude/jolly-feynman-2xr104`, PR mới) — F 524–532.
- Triển khai phòng TK1 — F 689–694; TK6–TK12 (bộ rời + mặt cắt diện tường + khổ giấy + xem trước tương tác) — F 695–706; Lưu Tiêu chuẩn tự vẽ lại — F 707.
- Đoạn thò riêng từng phía chưa có ô trên bảng lưới (chỉ Dim tự động đặt); đổi "Đoạn thò ra" ở bảng lưới → bỏ đoạn thò riêng.
- R3d: bê tông, ván khuôn khớp tính tay.
- R2f: dim tạm mặt lõi → mặt lõi.

## Ghi chú kỹ thuật đang mở

- Build Release có 10 cảnh báo nullability `OnImpliedSelectionChanged(object sender…)` ở `PlanSelectionWatcher`,
  `ColumnSelectionWatcher`, `SheetService` — vô hại, dọn khi sửa các file đó (đổi thành `object? sender`).
- GitHub cảnh báo actions dùng Node.js 20 (checkout / setup-dotnet / upload-artifact @v4) — nâng phiên bản khi có bản mới.
- AutoCAD 2027 (gói NuGet AutoCAD.NET 26.x) chưa hỗ trợ — xem ADR-0008.
