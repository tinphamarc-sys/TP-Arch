# 2026-11-08 — Claude Code (Opus 5.5, T3 Code trên PC) — Triển khai phòng workflow v2: V3 ký hiệu mặt bằng gốc

Nhánh / PR: `claude/room-deploy-v3` (từ `main` sau PR #49 — V1 + V2 đã merge).

## Người dùng yêu cầu
- "việc tiếp theo" sau V1 + V2 → chặng V3: 4 thành phần trên mặt bằng gốc (tag, hướng nhìn, nét đứt bao phòng, trích đoạn + leader).

## Người dùng đã chốt (trong chat, hỏi từng câu — ghi vào spec `docs/specs/project/room-deploy.md` mục "V3")
- Tag phòng = tag có sẵn của tab Nội thất (không vẽ thêm).
- Ký hiệu hướng nhìn = MỘT ký hiệu chung (vòng + mũi tên A/B/C/D), cạnh tag, tự né.
- Nét đứt ÔM THEO HÌNH PHÒNG, cách mặt ngoài tường 300, bo góc.
- Số trích đoạn: trên = số thứ tự bộ (01, 02…), dưới = số hiệu khung bản vẽ ("—" khi chưa có); sửa tay thì giữ.
- Chỗ đặt trích đoạn tự (ngoài góc), MOVE → leader tự nối lại.

## Đã làm
- Core `Project/RoomDeployMarkup.cs`: `DeployMarkup` (`RoomDeploy.Markup`, khóa `markup`), `DeployMarkupRules` (Build, Rounded — bo cả góc lõm, ElevationSymbol, CalloutSymbol,
  CalloutPlace, Leader, Adopt*, AdoptElevationNames, ResetEdits, NextNumber); `RoomViewDrawing.MarkupKind`, `DeploySymbolKinds.Elevation / Callout`
  (`TPA_TK_HUONG_` / `TPA_TK_TRICH_`). Test `RoomDeployMarkupTests` (16 test).
- Cad `Services/RoomDeployMarkupRenderer.cs` (partial ViewRenderer): DrawMarkup / AdoptMarkup / MarkupChanged / RedrawMarkup / SheetNumberOf; nối vào CreateRoomDeploy,
  UpdateRoomDeploy (AdoptMarkup TRƯỚC khi dựng hình), NeedsDeployUpdate (chỉ khi phòng còn). Lệnh: `SaveWithSheets` vẽ lại ký hiệu sau khi đặt khung (2 transaction —
  lỗi ký hiệu không làm mất khung). Bộ theo dõi: bỏ qua chuyển cấu kiện gốc cho nét markup; AttributeReference đổi cũng kích hoạt ⟳ tự.
- Soát `cad-api-reviewer`, đã sửa: ⟳ lặp khi phòng đã xóa; chữ hướng nhìn sửa tay bị đè (→ đổi tên mặt cắt); layer khóa / mất khung trong SaveWithSheets; "Vẽ lại cả
  nét sửa tay" chưa trả ký hiệu về tự; ký hiệu tắt mà nét sửa tay còn; EATTEDIT không kích hoạt ⟳; lọc ObjectClass trước khi mở; khung hỏng dữ liệu.
- Tài liệu: spec (V3), plan, HANDOFF, CHANGELOG, glossary, F 768–775.

## Kiểm tra
- Test Core: xanh 1097. Build Windows AcadVersion 2025 + 2021: 0 lỗi. Người dùng thử AutoCAD: chưa (F 768–775).

## Còn dở / việc tiếp theo
- V4 3 mini panel (hướng nhìn: bật / tắt hướng, kiểu; nét đứt: cách, bo góc, nét; trích đoạn: số, chỗ leader) — `DeployMarkup` đã có ô cách / bo / bật để panel ghi vào.
- V5 bản vẽ chi tiết theo mẫu. Hỏi từng câu trước khi code.
- Chưa làm: ký hiệu mặt bằng gốc trong bản vẽ kịch bản (nét TPA_REPR bị bỏ khi chép — như mọi nét triển khai).

## Sửa theo ảnh thử V3 (08/11)
- Ảnh: ký hiệu hướng nhìn chỉ còn chữ A/B/C/D, trích đoạn chỉ còn "01 / BV-04" (mất vòng tròn, mũi tên, vạch chia); ký hiệu P1 đè giường.
- Gốc lỗi (có từ TK13, V3 làm lộ ra vì `RedrawMarkup` vẽ lại ngay sau khi đặt khung): `Add()` gom entity vào `_capture` cả khi dựng ĐỊNH NGHĨA block lần đầu → nét trong
  block bị gắn thẻ TPA_REPR + lưu handle → ⟳ xóa. Sửa: `EnsureSymbolBlock` tắt gom; block đã mất nét → vẽ lại nét vào định nghĩa (tự vá bản vẽ đã lỗi); `RemoveLoose` /
  `OpenMarkup` chỉ xóa entity nằm thẳng trong layout (`IsLoose`). Bài học ghi `docs/api-cheatsheet/pitfalls.md`.
- Ký hiệu hướng nhìn né đồ nội thất (footprint → vật cản). Test mới `Elevation_Symbol_Avoids_Furniture_Below_Tag` (1098 xanh). F 776.
- Nhận xét ảnh để hỏi ở V4: nét đứt hai phòng cạnh nhau chồng sang phòng bên (mỗi nét cách mặt ngoài tường chung 300).
