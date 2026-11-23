# Kế hoạch TP-Arch

Bản đầy đủ có sơ đồ: tài liệu "TP-Arch — Kế hoạch phát triển bộ công cụ AutoCAD"
(https://claude.ai/code/artifact/087ddc6f-93bb-44c6-86a2-996a72c2a406). File này là bản tóm tắt để Claude đọc khi code.
Ảnh giao diện gốc: `docs/reference/sxcad-ui/`.

## Hướng mới từ 19/10 (ADR-0007 — đã chốt): bộ tool theo quy trình chuẩn BIM, bản vẽ đặt và in trên MODEL

Thanh icon dọc theo quy trình (spec `docs/specs/ui/README.md`):
THIẾT LẬP: Dự án · Trục & Cos — DỰNG HÌNH: Tường · Cửa · Cấu kiện · Nội thất — BẢN VẼ: Khung nhìn · Chú thích · Thống kê —
XUẤT BẢN: Xuất bản — đáy: ⚙ Tiêu chuẩn · Trợ giúp. Nút ⟳ Cập nhật tất cả + ☾/☀ sáng tối ở đầu khung.

| Chặng | Nội dung | Nghiệm thu |
| --- | --- | --- |
| R1 | Khung giao diện mới: thanh icon (thu gọn / mở rộng đè lên nội dung), đầu khung, sáng / tối, màu nhấn xanh, đổi tên; chia lại tab hiện có (Dự án, Trục & Cos, Tường, Cửa, Khung nhìn, Tiêu chuẩn, Trợ giúp) | Đủ chức năng đã có, mỗi thứ đúng chỗ mới; đổi theme không lỗi màu — build OK, đã thử 20/10 |
| R1b | **Bảng bộ bản vẽ trên Model** (tab Xuất bản): khung bản vẽ (khổ × tỷ lệ, khung tên tự điền), cây theo nhóm, bấm → zoom vừa khung, đánh số, danh mục bản vẽ | Bấm tên bản vẽ là màn hình nhảy đúng khung — build OK, đã thử 20/10 |
| R2 | Dựng hình chuẩn BIM: Kiểu tường / kiểu cửa có tên, **mini panel dùng chung** (vẽ + click sửa), grip, bỏ nhóm "Sửa tường" khỏi palette; Thống kê tường T1..Tn | Vẽ / sửa tường, cửa không cần mở palette |
| R2a | Kiểu tường có tên: `WallType` + NOD `TPA_WALLTYPES`, bảng kiểu giữa màn hình (`TPA_WALLTYPES`, xem trước), tab Tường = danh sách kiểu; sửa kiểu → tường cùng kiểu vẽ lại | Build OK, đã thử 20/10 |
| R2b | Mini panel dùng chung (`TPArch.UI.QuickPanel`): khi vẽ tường (kiểu, Vẽ từ, cao; Tab / Space) và khi bấm tường (kiểu, lệch, cao, không trim) — bỏ nhóm Đặt tường + Sửa tường khỏi palette | Build OK, đã thử 20/10 |
| R2c | Kiểu cửa có tên D1 / S1… (`DoorType`, NOD `TPA_DOORTYPES`, bảng `TPA_DOORTYPES`), mini panel khi đặt cửa + khi bấm chọn cửa (đổi kiểu, lật, dời, xóa — `TPA_OPENING_QUICKEDIT`) | Build OK 20/10, đã thử |
| R2d | Thống kê tường theo kiểu → bảng CAD tự cập nhật (`TPA_WALL_SCHEDULE`, `tpa.wallschedule`, `TableDrawing` dùng chung); tab Thống kê | Build OK 20/10 |
| R2e | Grip (kéo điểm) kiểu Revit: đầu / góc tường, trượt cửa — `WallGripOverrule` (GripOverrule BlockReference) + `TPA_WALL_GRIPAPPLY` | Build OK 20/10 |
| R2f | Dim tạm kiểu Revit khi chọn tường / cửa (tới tường song song / nách), bấm số hoặc Tab để gõ → dời; ô Bước nhảy (5 / 10 / 15…) khi kéo grip; grip dời tường song song kéo theo tường nối vào | Build OK 20/10, đã thử bản đầu (bản dim mặt lõi → mặt lõi chờ thử) |
| R3 | Cấu kiện: cột (tại giao trục), dầm theo trục, vách, sàn, lanh tô, giằng, móng; trim giao dầm; lanh tô theo cửa | Bê tông, ván khuôn khớp tính tay |
| R3a | Cột: kiểu cột có tên (`ColumnType`, NOD `TPA_COLUMNTYPES`, bảng `TPA_COLUMN_TYPES`, chữ nhật / tròn, hatch SOLID), đặt cột hút giao trục (`TPA_COLUMN_PLACE`, X xoay, T quét khung), cột tại mọi giao trục trong khung (`TPA_COLUMN_GRID`), mini panel khi bấm cột (kiểu, góc, cao theo tầng, xóa — `TPA_COLUMN_QUICKEDIT`), ⟳ = `TPA_COMPONENT_REGEN`; module mới `TPArch.Module.Components`, tab Cấu kiện | Build OK 20/10 |
| R3b | Dầm: kiểu dầm có tên (`BeamType`, NOD `TPA_BEAMTYPES`, bảng `TPA_BEAM_TYPES`), vẽ dầm nối tiếp hút giao trục / tâm cột (`TPA_BEAM_DRAW`), dầm trên mọi nhịp trong khung (`TPA_BEAM_GRID`), nét đứt, đỉnh = cos sàn trên, TRIM giao dầm–dầm / dầm–cột tự động (cắt cạnh theo đa giác che), mini panel sửa dầm (`TPA_BEAM_QUICKEDIT`) | Build OK 20/10 (251 test) |
| R3c | Sàn: kiểu sàn có tên (`SlabType`, NOD `TPA_SLABTYPES`, bảng `TPA_SLAB_TYPES`), bấm trong vùng tường kín → sàn theo tim tường / trục dầm (`TPA_SLAB_PICK`, `RegionFinder`), P = polyline kín, nhãn S1 · S120 · cos, mini panel sửa sàn (`TPA_SLAB_QUICKEDIT`), layer TPA_SAN | Build OK 20/10 (258 test; lỗ sàn để sau) |
| R3d | Lanh tô tự tính theo cửa (`LintelSettings`, NOD `TPA_LINTELS`, bảng `TPA_LINTEL_SETTINGS`; không vẽ riêng, luôn khớp cửa), bảng thống kê cấu kiện `TPA_COMPONENT_SCHEDULE` (cột / dầm / sàn / lanh tô: SL, kích thước, dài–DT, BT, VK; dầm trừ cột + dầm chính + sàn) tự cập nhật sau lệnh cấu kiện / tường / cửa | Build OK 20/10 (262 test) — BT, VK khớp tính tay (chờ người dùng thử) |
| R4 | Nội thất: Phòng (diện tích, hoàn thiện sàn / trần / tường), thư viện đồ nội thất | Thống kê phòng đúng diện tích |
| R4a | Phòng: module mới `TPArch.Module.Interior` (tab Nội thất), bấm trong phòng → `tpa.room` (biên theo mặt trong tường qua `RegionFinder`, tag tên / số / DT / cos), mini panel (tên, số, hoàn thiện sàn / tường / trần, hạ cos, cao trần) + viền sáng, cập nhật theo tường (`TPA_ROOM_UPDATE` sau TPA_WALL_* và ⟳), bảng thống kê phòng `TPA_ROOM_SCHEDULE` | Build OK 20/10 (267 test) |
| R4b | Đồ nội thất: 17 đồ dựng sẵn theo tham số (`FurnitureRules`, đổi B × S) + block cá nhân `%AppData%\TPArch\Furniture\*.dwg` + block trong bản vẽ; `TPA_FURNITURE_PLACE` (áp mặt tường, quay vào phòng, X xoay, L lật), mini panel sửa đồ, bảng `TPA_FURNITURE_SCHEDULE` (theo phòng) | Build OK 20/10 (271 test) |
| R5 | Khung nhìn theo kịch bản trên MODEL: bản chép tự cập nhật theo bộ layer (kiến trúc / kích thước / nội thất / lát sàn / trần), đặt sẵn vào khung bản vẽ; mặt cắt + mặt đứng có tường / sàn bị cắt; 3D | Sửa mô hình → ⟳ → mọi bản vẽ đúng, không chép tay |
| R5a | Bản vẽ theo kịch bản (spec `docs/specs/project/scenarios.md`): kịch bản = hạng mục chép (lưới / tường / cột / dầm / sàn / phòng / đồ / dim / chữ / nét khác) + lớp vẽ thêm (lát sàn: hatch theo vật liệu + cos; trần: vật liệu + cos trần), NOD `TPA_VIEWTEMPLATES`, 6 kịch bản mặc định, bảng `TPA_VIEW_TEMPLATES`; `TPA_SCENARIO_VIEW` chép mặt bằng tầng (DeepClone + XCLIP) xếp bảng tầng × kịch bản, đặt sẵn vào khung khổ vừa đủ A3 → A0 (`SheetFit`, `ISheetPlacer`); ⟳ chép lại | Build OK 21/10 (281 test) |
| R5b | Mặt cắt / mặt đứng có cấu kiện (spec `docs/specs/project/sections.md`): Core `SectionModel.cs` (`SectionSolids` tường theo đoạn + lỗ mở / cột / dầm / sàn, `SectionCutter` cắt + chiếu + che khuất bằng khoảng 1D); đường cắt quy về toạ độ lưới → cắt qua MỌI tầng; phần cắt tô SOLID + viền 0,50, phía sau nét 0,18; `TPA_ELEVATION_VIEW` mặt đứng (trục kéo dài, "MẶT ĐỨNG TRỤC 1-5", đường mặt đất) | Build OK 21/10 (290 test) |
| R5c | Mô hình 3D (spec `docs/specs/project/model-3d.md`): `TPA_3D_BUILD` khối đặc tường / cột / dầm / sàn mọi tầng (ghép theo lưới + cos), tường có cửa cắt thành khúc quanh lỗ (`Model3dRules`, không Boolean), block `tpa.model3d` dựng lại khi ⟳; `TPA_3D_VIEW` mặt bằng ↔ ISO Tây Nam + Conceptual | Build OK 21/10 (299 test) |
| R6 | Chú thích + Thống kê: tag, dim tự động, ghi chú; bảng cửa / tường / phòng / khối lượng → CAD / Excel / dự toán | Excel khớp tính tay trên 3 bản vẽ mẫu |
| R6a | Thống kê cửa theo kiểu (spec `docs/specs/walls/door-schedule.md`): `TPA_DOOR_SCHEDULE` (KÝ HIỆU, LOẠI, MÔ TẢ, B×H, BẬU, SL, DT); bảng tường + cửa tự cập nhật sau lệnh cửa / kiểu cửa / lanh tô (`WallScheduleWatcher`); XÂY trừ lanh tô; diện tích tường phòng trừ cửa | Build OK 21/10 (299 test, cùng R5c) |
| R6b | Dim + tag tự động (spec `docs/specs/project/annotations.md`): `TPA_DIM_AUTO` 3 lớp mỗi phía (chi tiết mặt ngoài + cửa / trục / tổng) ngoài bóng trục, dim AutoCAD thật kiểu `TPA_DIM_<tỷ lệ>`; `TPA_TAG_AUTO` mã kiểu tường (khung) + mã kiểu cửa; bộ `tpa.dimset` / `tpa.tagset` gắn lưới, ⟳ vẽ lại | Build OK 23/10 (acad2021, 308 test) — chờ thử mục F 253–262 |
| R6b+ | Sửa dim theo ảnh thử 24/10 (tên bản vẽ dưới dim, bỏ lớp chi tiết trùng) + **tag v2** (spec `docs/specs/project/tags-v2.md`): T1 một tag mỗi mặt tường liền + tag tường / cửa ở tường ngoài vào trong — **đã code 24/10**; T2 giữ mặt ngoài khi đổi kiểu tường ngoài; T3 ký hiệu theo công ty (⚙ Tiêu chuẩn mục 6, `standards/symbols.json`, block có thuộc tính); T4 bảng tự thiết kế ký hiệu có xem trước + thư viện cá nhân — **T2–T4 đã code 24/10** (PR #5 đã merge). **25/10** sửa theo ảnh thử: tam giác, cỡ chữ từng dòng, bỏ block công ty, **tag = block có thuộc tính đặt riêng** (ADR-0010; ký hiệu cos, bóng trục, tag phòng, khung tên chuyển dần khi sửa tới) — nhánh `claude/tags-v3-block-attr` | Mục F 263–286 |
| R6c | **Kiểu dim mẫu** (người dùng chốt 11/11, spec `docs/specs/project/annotations.md` "Kiểu dim mẫu"): mọi dim tool vẽ (dim tự động + triển khai phòng) dùng kiểu `M-Dim_1.<tỷ lệ>` theo kiểu M-Dim_1.100 của người dùng (Core `DimStyleSpec`, `standards/project-defaults.json` `dim.style`, Cad `DimStyles`); bản vẽ có sẵn kiểu cùng tên → dùng nguyên; ⟳ đổi dim cũ + xóa kiểu `TPA_DIM_` / `TPA_TK_DIM_` hết dùng — nhánh `claude/kieu-dim-mau` | Thử bằng kịch bản AutoCAD 2021 11/11; chờ thử F 856–859 |
| I | **Tương thích đối tác** (người dùng chốt 25/10 cả Q1–Q5, ADR-0011, spec `docs/specs/interop/README.md`): file mở bằng AutoCAD thường sửa được mọi thứ tool tạo ra (block có tên + thuộc tính hiện / ẩn + block động cho thư viện + JSON + vân tay); người dùng chọn file đối tác gửi lại → so 3 chiều → **tab Đối tác** (bảng thay đổi, áp từng mục / áp hết, xung đột cảnh báo, áp an toàn, nhật ký). I1 nền + quét (**đã code 25/10**, chờ thử F 287–291) → I2 tab (**đã code 25/10**, F 292–298) + áp an toàn → I3 cửa thành block riêng (**đã code 25/10**, F 299–312: tự đồng bộ khi sửa bằng lệnh AutoCAD, bộ áp cửa, quét file đang mở) → I4 tường thành block có tên + thuộc tính (**đã code 25/10**, F 314–322) → I5 cột / dầm / sàn (**đã code 25/10**, F 323–330) → I6 phòng / nội thất / thư viện (**đã code 25/10**, F 331–337) → I7 ký hiệu (I7a cos / tên bản vẽ / khung tên **đã code 25/10**, F 338–344; I7b đường cắt / khung mặt cắt / vùng trích / trích đoạn **đã code 26/10**, F 345–353; I7c lưới trục **đã code 26/10**, F 354–359; I7d bảng thống kê / danh mục → AutoCAD Table **đã code 26/10**, F 360–369) → I8 block động + nhận nuôi (I8a cửa block động **đã code 26/10**, F 370–378 → I8b nhận nuôi **đã code 26/10**, F 379–386 → I8c block động nội thất / cos **đã code 26/10**, F 387–390 → I8d ký hiệu mặt cắt block động công ty **đã code 26/10**, F 392–397 — xong chặng I, chờ thử). **Nâng cấp mọi đối tượng đã có, làm I1 → I8 trước G1b** | Máy không có TP-Arch sửa ~10 loại thay đổi → tool liệt kê đủ, áp an toàn → bản vẽ chuẩn |
| G | **Lưới trục v2** (spec `docs/specs/project/grid-v2.md`, bản 3 chốt 24/10, ADR-0009): **nhóm trục lưu tường minh** (nhập nhanh "3x3600", "3x15°") **gắn vào nút / trục có sẵn** (lưới phức tạp = ghép lưới đơn giản), suy dãy chỉ để gợi ý; trục xiên, nhiều khối, quạt / cung; cấu kiện cong; cấu kiện gắn cặp mã trục + độ lệch tâm, đi theo lưới (bật mặc định). G0 build R6b → G1a lõi (**xong 24/10**, 371 test) / G1b chuyển chỗ gọi (**đã code 26/10**, 616 test, chờ thử F 398–405) → G2 xiên + Nét CAD → trục + Kiểm tra lưới (G2a bảng lưới v2 + mẫu nhanh + Nét CAD → trục + Kiểm tra lưới **đã code 26/10**, 638 test, chờ thử F 406–418; G2b dim / đoạn thò theo nhóm, cột xoay theo trục, `host` **đã code 26/10**, 650 test, chờ thử F 419–426) → G3 sửa trên bản vẽ (**đã code 26/10**, 661 test, chờ thử F 427–436) → G4 cung (**đã code 27/10**, 666 test, chờ thử F 437–443) → G5 cấu kiện cong (G5a tường cong **đã code 27/10**, 691 test, chờ thử F 444–453; G5b dầm cong, sàn / phòng cung thật, vẽ cung bằng chuột **đã code 27/10**, 712 test, chờ thử F 454–465) → G6 đi theo lưới (**đã code 27/10**, 723 test, chờ thử F 466–475) → G7 hoàn thiện (mặt cắt dọc trục, mẫu cá nhân, hướng dẫn `docs/user-guide/luoi-truc-v2.md` — **đã code 27/10**, 728 test, chờ thử F 476–481) → G8 thêm hệ trục từ nét CAD vào lưới đang có + sửa giao diện bảng lưới (người dùng yêu cầu 27/10 — **đã code 27/10**, 744 test, chờ thử F 495–500). **Làm hết G trước R6c, R7** — G xong, tiếp R6c | Mọi dạng lưới dựng < 2 phút, bản vẽ cũ mở y hệt — G1 → G7 đã code |
| I9 | **Mỗi trục lưới một block** (người dùng chọn "Tách đủ" 27/10, ADR-0012, spec interop "Ghi chú I9"): block `TPA_TRUC_<tên>` có thuộc tính TEN / TEN_2, block lưới thành neo; đổi tên / MOVE / ERASE / COPY một trục hay cả lưới bằng AutoCAD thường → đọc lại vào lưới chung, cấu kiện đi theo; bộ áp đối tác — **đã code 27/10**, 738 test, chờ thử F 482–494 | Đối tác sửa từng trục không cần TP-Arch |
| B | **Triển khai theo block gốc** (người dùng chốt 8 câu 11/11, ADR-0022, spec `docs/specs/project/room-deploy.md` "Workflow v3"): mặt bằng gốc = 3 block nhóm có tên mỗi tầng (`{DA}-{VITRI}-{NHOM}`: TUONG / TRUC / VATDUNG, gốc 1-A), trích đoạn = bản chèn + XCLIP theo nét đứt, dim / bóng trục cách đều dimspace, sửa = mở block tại chỗ (REFEDIT), mặt cắt / mặt đứng cũng là block nhóm, tự chọn tỷ lệ + khổ (mini panel khung tên). Chặng B1–B7 | Duyệt 11/11; B1–B5 + B6a / B6b / B6c1 / B6c2 / B6c3a (kịch bản tỷ lệ riêng) / B6c3b (mặt cắt công trình tỷ lệ riêng) / B6c3c (trích đoạn: độ phóng theo tỷ lệ khung + DIMLFAC) đã code + thử kịch bản, chờ thử F 860–920; tiếp theo B7 — nhánh `claude/trien-khai-block-goc` |
| W | **Tường nét rời** (người dùng chốt 5 câu 10/11, ADR-0021, spec `docs/specs/walls/wall-loose.md`): mỗi lớp cấu tạo = polyline kín + hatch liên kết, gộp tường cùng vật liệu thành một vùng, nét tim mỗi tường mang dữ liệu BIM; đối tác sửa hình (grip / STRETCH / MOVE) → tool dò cạnh → hiểu lại thành tường. W1 Core gộp + hiểu lại → W2 vẽ / đọc / chuyển tường cũ + module đọc tường → W3 chọn / panel / grip / lệnh sửa → W4 đồng bộ sau lệnh AutoCAD + đối tác → W5 dọn — **W1–W3 đã code 10/11** (người dùng duyệt), người dùng thử OK 10/11 (F 815–822); **W4 đã code 11/11, người dùng thử OK (F 826–833)** (sửa bằng lệnh AutoCAD trong phiên → tường, không hiểu → giữ hình + cảnh báo); **W4b đã code 11/11** (file đối tác: mỗi tường một dòng, Áp hết gồm dòng chưa hiểu; chờ thử F 834–839); W5 (người dùng chốt 11/11): **W5a đã code 11/11, người dùng thử OK (F 840–845)** (sửa đỉnh nét tim → đường vẽ mới, cửa giữ chỗ; dọn I4), **W5b đã code 11/11** (trát = vùng kín không hatch, kéo mặt trát = đổi bề dày; chờ thử F 846–851) | Đối tác sửa tường bằng AutoCAD thường như vẽ tay; tool đọc lại đúng |
| TH | **Tầng hầm + bảng tầng trực quan hơn** (người dùng yêu cầu 27/10, kèm ảnh): gõ nhanh tầng hầm (cao từng hầm từ tầng 1 xuống), nút + Thêm tầng hầm, cột Loại (Hầm / Nền / Mái), ô Cos gõ mét hoặc mm, xem trước có mặt đất + phần ngầm; cao hầm 1 tới sàn tầng 1 (bỏ qua Nền) — **đã code 27/10**, 758 test, chờ thử F 501–507 | Khung có hầm dựng < 1 phút, xem trước đọc được cos âm |
| WS | **Tách / gộp / bo góc tường** (người dùng yêu cầu 27/10, kèm ảnh; spec `docs/specs/walls/wall-split.md`): `TPA_WALL_SPLIT` — 2 điểm / 1 điểm / Cạnh, có xem trước; `TPA_WALL_MERGE` gộp hai tường nối đầu; `TPA_WALL_FILLET` bo / vát góc đo ở mặt trong (góc hai tường tự gộp); nút trên mini panel tường + tab Tường; đoạn tách ra được chọn sẵn để đổi Kiểu — **đã code 27/10**, chờ thử F 508–523 | Đổi kiểu một cạnh tường kín < 10 giây |
| HS | **Tab Dự án gọn + Hồ sơ dự án** (người dùng yêu cầu 27/10, kèm ảnh; spec `docs/specs/project/project-package.md`): tab chỉ thông tin dự án (Ghi chú thay ô cos ±0.000, đơn vị thiết kế / người vẽ sang ⚙ Tiêu chuẩn › Khung tên); Lưu / Nạp hồ sơ `.tpaproj` (mọi thiết lập của bản vẽ + thư viện cá nhân, tự sao lưu trước khi nạp); Về mặc định của tool — **đã code 27/10**, chờ thử F 524–532 | Máy khác nạp một file là đủ thiết lập |
| UI1 | **Giao diện gọn, icon trước** (người dùng góp ý 27/10, quy tắc AGENTS.md mục 11–13): Lưu = icon cạnh tên tab (`TabHeader.Actions`), bỏ thanh Lưu / Bỏ thay đổi ở đáy; Hồ sơ: icon Xuất / Nạp / Gốc; hộp chọn file mở ở thư mục lần trước, chọn sẵn file mới nhất — **đã code 27/10**, chờ thử F 533–538. Tab khác chuyển dần sang icon khi sửa tới | Nhìn tab hiểu ngay, không phải đọc chữ |
| UI3 | **Thao tác vẽ nhanh** (người dùng yêu cầu 27/10, kèm ảnh; spec `docs/specs/ui/shortcuts.md`, ADR-0013): bảng Phím tắt (gõ tắt → acad.pgp, phím trong lệnh gán lại được), Space xong, F / V / Tab trong tầm tay trái, hình tạm nét đứt cam, mini panel đứng yên, bước kéo cửa theo nách gần, thứ bậc nút + hình cấu tạo kiểu tường — **đã code 27/10**, chờ thử F 550–566; sửa 28/10: Tab nhập dim (F 574–577), Tab đặt cửa giữ hình tạm + ô số đúng chỗ + hình mẫu kiểu tường đúng hatch / vữa (F 578–582), bật / tắt vữa từng đầu tường + grip dời giữa tim (F 583–586), vữa bọc má cửa (F 587–589), tab Cửa theo kiểu tab Tường (F 590–592), giữ mini panel cửa (F 593–595), bo góc đặc — nay là phím T của F1 / CHA1 + xây rỗng ở mini panel (F 596–600), bo tường theo nhịp FILLET — F1 (F 601–605; quy tắc mục 21), lệnh riêng nhớ thiết lập: CHA1 / TR1 / EX1 / O1 / CO1 / AR1 + icon + chú thích gõ tắt (F 606–616), BR1 tách như BREAK / J1 gộp như JOIN / vát thay bo cũ (F 617–623), X1 tách rời như EXPLODE (F 638–641; tiếp M1 / MI1). Áp dần cho lệnh cột / dầm / phòng khi sửa tới | Vẽ một mặt bằng không cần rời tay khỏi chuột / vùng tay trái |
| UI4 | **Giao diện đẳng cấp từng tab** (người dùng yêu cầu 29/10, "thiết kế đẳng cấp theo quy tắc chung"): tab Trục & Cos + bảng Tầng & cao độ làm lại (nút chính có icon, tóm tắt mờ, bảng giữa màn hình theo mẫu mới ở AGENTS.md mục 19) — **đã code 29/10**, chờ thử F 627–633; tab Cấu kiện + bảng kiểu cột / dầm / sàn / lanh tô (F 634–637); ảnh nhỏ tab Trục & Cos dễ đọc + bảng lưới có nút Lưu / Mẫu lưới (F 642–647); tab ⚙ Tiêu chuẩn (icon Lưu / Gốc cạnh tên tab, bảng có icon thêm / xóa, ký hiệu tag bằng hình, bỏ chữ giải thích — **đã code 02/11**, F 658–666); gộp thiết lập vào tab dùng nó (Loại cửa → Cửa, ký hiệu tag → Chú thích làm lại) + bảng hatch đọc đúng tên / mẫu đã cài / Thêm thư viện (**đã code 02/11**, F 678–685); tiếp: các tab còn lại | Mọi tab / bảng cùng một ngôn ngữ thiết kế, ít chữ, icon trước |
| UI2 | **Tầng đang vẽ luôn thấy** (người dùng yêu cầu 27/10, kèm ảnh; spec `docs/specs/project/working-level.md`): ô tầng đầu khung palette (mọi tab) + thanh trạng thái AutoCAD, tự theo khung mặt bằng đang xem, `TPA_LEVEL_UP / _DOWN`; thanh cuộn mảnh + ComboBox tối toàn tool — **đã code 27/10**, chờ thử F 539–549 | Không bao giờ phải quay lại tab để biết đang vẽ tầng nào |
| UP | **Nhớ thiết lập + tự cập nhật** (người dùng yêu cầu 02/11; AGENTS.md mục 22, ADR-0014): mọi lựa chọn người dùng nhớ trên máy (`ToolState`, state.json); có bản mới → nút ⬆ đầu khung, bảng có gì mới (từ `docs/CHANGELOG.md`), tải + cài khi tắt AutoCAD; bản cài đăng sang repo công khai `TP-Arch-releases` — **đã code 02/11**, chờ thử F 667–677 (cần làm `docs/user-guide/cap-nhat-tu-dong.md`) | Phát hành → mọi máy thấy bản mới, một chạm tải, mở lại là dùng; không mất thiết lập |
| TK | **Triển khai phòng** (tab Triển khai — người dùng gửi kế hoạch "Room BIM Generator" 02/11, chọn lọc: dùng mô hình BIM chung, ADR-0015, spec `docs/specs/project/room-deploy.md`): chọn phòng / polyline thông thủy → mặt bằng phòng + 4 mặt đứng nội thất (ký hiệu ở tâm phòng) có cos, dim, xem trước trực tiếp, mẫu phòng. TK1 phòng từ polyline + phân tích hình học + tường bao; TK2 mặt bằng phòng + mặt đứng nội thất + ⟳; TK3 tab Triển khai + bảng xem trước (sửa phòng / cửa, dựng tường bao); TK4 mặt bằng theo kịch bản + khung bản vẽ; TK5 mẫu triển khai — **đã code cả 5 chặng 02/11** (PR #40). Review 02/11 → **TK6–TK12 đã code 03/11** (ADR-0016): neo + nét rời có thẻ nguồn, bấm nét → cấu kiện gốc, tự vẽ lại; mặt cắt diện tường có cấu tạo + hatch từng lớp; mặt bằng sinh từ dữ liệu; tiêu đề / layer chuẩn; khổ giấy + tỷ lệ tự + viền bao; xem trước tương tác — chờ thử F 695–706. **Workflow v2** (08/11, spec mục "Workflow v2"): V1 tab chọn mẫu một chạm + V2 bấm 1 điểm trong phòng (tự dò thông thủy, không bảng) — **đã code 08/11** (PR #49 đã merge), chờ thử F 760–767; V3 ký hiệu mặt bằng gốc (nét đứt ôm phòng, hướng nhìn, trích đoạn + leader) + V4 mini panel (ký hiệu hướng nhìn hình thoi, nét đứt mm giấy áp mọi bộ / chỉ nét này, mẫu tự vẽ) — **đã code 08/11**, chờ thử F 768–790; V5 bản vẽ chi tiết theo mẫu — chưa làm. Sau: mặt bằng điện / đèn / máy lạnh (thư viện ký hiệu điện) | Chọn một polyline → bộ mặt bằng + 4 mặt đứng đúng mô hình, sửa cửa 800 → 900 rồi ⟳ là mọi hình đổi |
| UI5 | **Quy chuẩn UI v2** (người dùng chốt 06/11 sau demo; ADR-0017, spec `docs/specs/ui/design-system.md`, AGENTS 23–28): token nền 4 cấp + màu báo + chữ / khoảng cách, style ngầm chú thích / ô tick / chọn tròn / tiến độ, viền bàn phím, style dùng chung, thông báo nhỏ trong palette, tiến độ lệnh dài, tab trống, gợi ý lần đầu, chân bảng chuẩn, dòng ngữ cảnh, chip chọn nhiều loại, Quy trình tab Dự án, Có gì mới sau cập nhật, chuyển động nhẹ; test chặn lỗi XAML — **đã code 06/11**, chờ thử F 716–735. Để sau: ô phím dưới icon mini panel, bảng lọc / sắp xếp | Mở mọi tab / bảng không lỗi, sáng / tối đúng màu, thông báo hiện + tự ẩn, U / Ctrl+Z không đổi sau chọn nhiều |
| R6c | Khối lượng → Excel / dự toán (tường, cửa, cấu kiện, phòng, đồ) | |
| R7 | Xuất bản: in hàng loạt từ khung trên Model (PDF / máy in, cửa sổ = khung), xuất DWG sạch; (sau bản 1) layout + viewport | In cả bộ một lần bấm |
| R8 | Đóng gói nội bộ (P6 cũ), test AutoCAD 2021 / 2024 / 2025 / 2026 — **đóng gói xong sớm 24/10 (ADR-0008)**: DLL tham chiếu từ NuGet, GitHub Actions đẩy tag `v*` → `TPArch-<phiên bản>.zip` ở Releases, `CAI-DAT.bat` | Cài trên máy sạch |

Đã làm trước hướng mới (giữ nguyên, chuyển chỗ ở R1): P0–P2 tường / cửa / trim / lưới; P2c tab Công trình (tầng, lưới chung,
mặt bằng tầng, cos, trích đoạn, mặt cắt).

---

Phần dưới: kế hoạch cũ (bám sxCAD) — giữ để tra cứu phạm vi và quy tắc tính.

## Phạm vi

- Chuyên ngành **kiến trúc**: tường, cửa, cột, vách, dầm, lanh tô, giằng, sàn, móng, cọc, cầu thang, mái, 3D — ở mức đối tượng kiến trúc
  (mặt bằng, mặt cắt, khối lượng dự toán gồm bê tông và ván khuôn).
- **Loại trừ**: thép/cốt thép, bố trí thép, tính toán kết cấu.
- Nền tảng: AutoCAD bản đầy đủ 2021–2026. ZWCAD/GstarCAD để bản 2.0.

## Bản 1.0 = đủ 5 tab của palette gốc

| Tab gốc | Module TP-Arch | Nội dung chính |
| --- | --- | --- |
| (mới) Công trình — tab đầu | `TPArch.Module.Project` (ADR-0006) | Khung xương công trình: thông tin chung, tầng & cao độ (tầng đang vẽ), lưới trục chung (sửa một lần → mọi lưới cập nhật), khung nhìn mặt bằng / mặt cắt / trích đoạn có nút Cập nhật — spec `docs/specs/project/README.md` |
| Cài đặt Shop Tường | `TPArch.Module.Settings` + hạ tầng `TPArch.Standards` | Tỷ lệ (cao chữ = 2,5 mm × tỷ lệ), vật liệu (tên, ký hiệu, hatch, tỉ lệ), loại cửa (ký hiệu đánh số), cao độ / chiều cao tường, layer + màu |
| Shop Tường | `TPArch.Module.Walls` | Thông số tường, trát 4 mặt, vẽ / sửa / xóa, lỗ mở - cửa, trim giao, ghi chú, thống kê, mặt cắt, 3D |
| MB Tường → **gộp vào tab Shop Tường** (19/10) | `TPArch.Module.Walls` | Dựng tường từ **nét tim** (lưới trục): áp tường lên mặt bằng, điều chỉnh (kích thước, lệch trái / tim / phải), đặt cửa [Center/Left/Right] + hướng, đồng bộ cửa, thống kê tường (T1..Tn + bảng), dim, Excel, 3D — spec `docs/specs/walls/plan-walls.md` |
| Cấu kiện | `TPArch.Module.Components` | Dầm, cột, vách, lanh tô, giằng: vẽ / chuyển pline, lỗ vách, trim giao dầm, đồng bộ lanh tô khi sửa tường, ẩn / hiện / tìm, sửa / thống kê |
| (mới) Thư viện cấu kiện | `TPArch.Module.Components` | Mẫu cấu kiện người dùng tạo sẵn (lanh tô, móng, đà kiềng, giằng móng, ô văng…), đặt từ tab MB Tường / Cấu kiện |
| Khối lượng CK | `TPArch.Module.Components` (tab thứ 2) | Đo khối lượng nhanh: Rectangle, Pline, Chuyển đổi, Copy, thống kê, dự toán |

Chức năng có ở nhiều tab (mặt cắt, 3D, dim tường bao / theo trục, thống kê, xuất khối lượng ra Excel / dự toán) là MỘT lệnh dùng chung
cho mọi loại đối tượng. Dự kiến: module tạo ra đối tượng cung cấp dữ liệu qua interface trong Abstractions (vd. `IQuantityProvider`),
các lệnh dùng chung đặt trong một module riêng — chốt bằng ADR ở P4.

### Quy tắc rút ra từ giao diện

- Chiều cao tường = cao độ sàn trên − cao độ chân tường − chiều cao dầm (3600 − 0 − 400 = 3200), trừ khi chọn nhập tay.
- Đáy dầm = cao độ sàn trên − chiều cao dầm.
- Trát "Trên / Dưới" = bề mặt trên cùng (đỉnh) / dưới cùng (đáy) của tường; diện tích = dài × dày.
- Bê tông dầm trừ phần giao dầm–dầm (và trừ sàn nếu tick). Ván khuôn dầm = 2 × (cao − dày sàn) + đáy, trừ chỗ tường / cột đỡ.
- Ký hiệu loại cửa = tiền tố đánh số ghi chú (D-1, W-1, VK-1...).
- Ký hiệu + hatch vật liệu do người dùng chọn bằng cách bấm vào ô trong tab Cài đặt (hatch: hộp chọn mẫu của AutoCAD).
- Thống kê tường: tường cùng (dài, dày, cao) chung tên T4; từng cái T4.1, T4.2; đoạn giữa các cột ghi "(tiếp)" trong Excel.
- Khối lượng (video 2): Xây = D×R×C − cột chồng lên − cửa; Trát = 2 mặt − 2×cửa + cạnh cửa 2×(rộng+cao)×dày — spec `qto-excel.md`.
- Click thân / mép / tag của đối tượng → thông số tự nạp lên tab; ESC thoát trạng thái sửa.

### Bảng lệnh (tab Shop Tường — xem thêm `WallCommandNames.cs`)

| Nhóm | Chức năng | Lệnh | Giai đoạn |
| --- | --- | --- | --- |
| Vẽ/Sửa | Line/pline → Tường; Vẽ tường; Chọn sửa / Cập nhật / Xóa | `TPA_WALL_FROMCURVE`, `TPA_WALL_DRAW`, `TPA_WALL_EDIT` / `_UPDATE` / `_DELETE` | P1 |
| Lỗ mở | Chèn / sửa lỗ mở, cửa; Trim giao | `TPA_OPENING_ADD` / `_EDIT`, `TPA_WALL_TRIM` | P2 |
| MB Tường | Lưới trục; Áp tường lên nét tim; Điều chỉnh; Đặt cửa; Đồng bộ; Thống kê tường | `TPA_GRID_FORM` (module Công trình), `TPA_WALL_ASSIGN`, `TPA_WALL_ADJUST`, `TPA_OPENING_PLACE`, `TPA_OPENING_SYNC`, `TPA_WALL_SCHEDULE` | P2 |
| Ghi chú | Tag, xoay, dim tường, dim tường bao, dim theo trục | `TPA_TAG`, `TPA_TAG_ROTATE`, `TPA_WALL_DIM`, `TPA_DIM_OUTER`, `TPA_DIM_GRID` | P4 |
| Thống kê | KL → Excel / CAD / dự toán, thống kê cấu kiện, soi / bám Excel | `TPA_QTO_*` | P4 |
| 3D | Mặt cắt, ghép tầng, tạo / xóa 3D, ISO, Top | `TPA_SECTION`, `TPA_3D_*`, `TPA_VIEW_*` | P5 |

## Lộ trình (~14 tuần)

| Giai đoạn | Nội dung | Cổng nghiệm thu |
| --- | --- | --- |
| P0 (tuần 1) | Khung repo, .claude, Host, palette, ribbon, TPA_DIAG — **đã viết code, chờ build** | NETLOAD trên AutoCAD 2021 và 2025 đều hiện palette |
| P1 (tuần 2–4) | Tab Cài đặt + TPArch.Standards; Domain Wall + XRecord; vẽ / sửa / xóa tường, trát 4 mặt — **đã viết code, chờ build** (preset chuyển sang P2) | Đổi layer / vật liệu ở Cài đặt → tường vẽ đúng; lưu, mở lại vẫn sửa được |
| P2 (tuần 5–6) | Trim giao, lỗ mở / cửa, sửa bằng grip; dựng tường từ lưới trục (gộp trong tab Shop Tường) — **P2a lỗ mở / cửa + đặt cửa kiểu Revit + thư viện cửa: build OK 19/10; P2b-1 trim giao L/T/X đã viết code, chờ build** | Dựng lại 100% bản vẽ mẫu như video |
| P2c (chen, 19/10) | Tab Công trình: P2c-1 dữ liệu + tầng / cao độ (tường theo tầng đang vẽ), P2c-2 lưới trục chung, P2c-3 khung mặt bằng + ghi cos + ký hiệu cos (mẫu tool + thư viện cá nhân) + tường gắn tầng, P2c-4 trích đoạn, P2c-5 khung mặt cắt — **đã viết code, chờ build** | Đổi cos / lưới một chỗ → mọi khung nhìn bấm Cập nhật là đúng |
| P3 (tuần 7–9) | Module Components: cột, vách + lỗ vách, dầm / lanh tô / giằng, trim giao dầm, đồng bộ lanh tô, ẩn / hiện / tìm; tab Khối lượng CK | Bê tông, ván khuôn dầm khớp tính tay |
| P4 (tuần 10–11) | Ghi chú, dim, đánh số, thống kê, Excel / dự toán / bảng CAD, soi / bám | Excel khớp tính tay trên 3 bản vẽ mẫu |
| P5 (tuần 12) | 3D và mặt cắt cho tường + cấu kiện, ghép tầng | 3D đúng số khối, không lỗi Boolean |
| P6 (tuần 13–14) | Hướng dẫn, gói `.bundle` + script cài nội bộ (copy vào `%AppData%\Autodesk\ApplicationPlugins`), test 2021 / 2024 / 2025 / 2026 | Cài trên máy sạch, chạy đủ checklist |

Sau 1.0: Cửa & vách kính chi tiết → Sàn & Móng/Cọc → Cầu thang & mái → 3D BIM.

## Câu hỏi còn mở

- [x] Phiên bản AutoCAD: 2021 trở lên, bản 1.0 chỉ AutoCAD.
- [x] Ảnh 4 tab còn lại: đã có (`docs/reference/sxcad-ui/`).
- [x] Trát "Trên/Dưới": bề mặt trên cùng / dưới cùng của tường.
- [x] Ký hiệu + hatch vật liệu: người dùng bấm vào ô để chọn.
- [x] "Áp tường lên Mặt bằng" nhận nét tim (xem video 2, `docs/reference/sxcad-ui/06–13`).
- [x] Form lưới trục: số trục, khoảng cách, tên trục.
- [x] Đánh số T1..Tn: người dùng thiết lập quy tắc (tab Cài đặt → Quy tắc đặt tên).
- [x] "Đặt cấu kiện khác": chèn mẫu cấu kiện người dùng tạo sẵn từ Thư viện cấu kiện (module Components, P3).
- [x] Mẫu Excel: dùng đúng mẫu "Bảng tổng hợp khối lượng" trong video 2 (spec `qto-excel.md`).
- [x] Dùng nội bộ: không làm bản quyền / kích hoạt / làm rối mã; P6 chỉ cần gói `.bundle` (zip hoặc thư mục mạng
  dùng chung) + script cài, không cần installer thương mại hay ký số.

Tất cả câu hỏi mở đã trả lời.
