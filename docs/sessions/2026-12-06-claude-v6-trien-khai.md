# 2026-12-06 — Claude (Opus 5.5) — V6: Triển khai tự do

Nhánh / PR: `claude/v6-trien-khai` (nền `claude/v4-truc-cos`, PR #79), PR (xem HANDOFF)

## Người dùng yêu cầu
- "tiep" sau V4 — làm chặng V6 theo lộ trình spec `docs/specs/ui/free-drawing.md` mục 8.

## Người dùng đã chốt (trong chat, hỏi từng câu)
- V6-1 một PR · V6-2 bấm nhiều điểm, Space xong (cắt gãy) · V6-3 luôn bấm điểm gốc · V6-4 hỏi tầng mỗi lần quét · V6-5 dùng lại pick layer đối tác ·
  V6-6 dùng lại kịch bản · V6-7 nhớ mặt bằng đã quét trong bản vẽ · V6-8 bỏ hẳn bảng Triển khai phòng.

## Đã làm
- Core: `PlanScans` (mặt bằng đã quét, parse tầng / cos, tầng gợi ý), `SectionPaths` (nắn, chặng, dựng, đỉnh cục bộ), `RawPlanSolids` (khối từ nét CAD),
  `SectionView.Path / PlanIds`, `SectionCut.Path`, `ScenarioView.PlanScanId`, `SectionSolid.Raise`, `ViewRules.PlanTitleLayout(min, max…)`, `CommandPlacements` (nút Mặt bằng).
- Module Project: `PlanScanStore`, `ProjectCommands.PlanScan` (AskPlans / ScanPlan), mặt cắt nhiều điểm + hình tạm, `SectionRenderer` (ký hiệu gãy, đọc lại qua BlockTransform,
  `DrawPlanSolids`, vạch cos theo mặt bằng, đọc một lần mỗi lượt), `ScenarioRenderer.FillScenarioFromScan`, nút Mặt bằng + `ScenarioPickPanel`, triển khai phòng không bảng
  (`TPA_ROOM_DEPLOY_SETTINGS` / `_APPLY`, `DeploySettingsPanelHost`, `DeploySettingsQuickPanel`), mini panel hướng nhìn có Thiết lập bộ + Thêm ô cửa, quản lý mẫu trên tab, trích đoạn
  không hỏi. Xóa `RoomDeployDialog`, `RoomDeployPreview`.
- Soát bằng agent cad-api-reviewer + ui-reviewer → đã sửa: lệnh áp không kẹt cờ gửi, không ghi đè dữ liệu quét hỏng, tỷ lệ khung tên kịch bản quét, đọc một lần mỗi lượt vẽ,
  đường gãy luôn ký hiệu tool + SCALE nhân đỉnh, ⚙ chỉ gửi đúng bản vẽ, hình tạm giữ tới bấm phía nhìn, lệnh mở thiết lập có bước UNDO; panel dùng style `Tpa.Panel.*`, không lấy focus,
  dòng lỗi ẩn khi trống, trạng thái trống bảng tick kịch bản, thông báo lỗi mẫu.
- Tài liệu: spec "Kết quả V6", ADR-0027, plan, CHANGELOG, F 1403–1420, glossary, CLAUDE.md module, HANDOFF.

## Kiểm tra
- Test Core 1897 xanh (23 test mới). Build 2021 + 2025 xanh. Ảnh dựng XAML ngoài AutoCAD (sáng / tối): bảng tick kịch bản, panel Thiết lập bộ — đúng bố cục.
- Chưa chạy AutoCAD — F 1403–1420.

## Còn dở / việc tiếp theo
- Xem "Kết quả V6" dòng "Để chặng sau" (Q / số mặt bằng là chữ, mặt bằng quét xoay, dầm / sàn đối tác, gốc của đường gãy qua nhiều mặt bằng, panel không xem trước).
- Chặng tiếp: V5 theo lộ trình spec mục 8.

## Sửa theo ảnh thử (06/12)

- Lưới vẽ bằng Vẽ lưới / lưới đã lưu / quét lưới: bấm trục không ra mini panel. Gốc: `GridRenderer.WriteAnchor` dựng lại `PlacedGrid` mà bỏ sót `Own` → lưới Riêng
  đọc ra Đồng bộ, `Source(shared)` là lưới chung (trống) → `GridAxisEdits.Info` null. Thêm `Own = grid.Own` (lỗi từ V4; cũng làm gạt Riêng trên panel không giữ được). F 1421.
- Quét lưới nhập chung (người dùng chốt 06/12): vùng quét có trục / bóng / neo của lưới tool → `GridCurves.Absorb` (nét song song nhóm → trục mới của nhóm: nối sau / trước
  (dời điểm gắn + `Crosses` giữ cùng khối) / trục phụ giữa; còn lại → `Merge`), `SaveGrid` không qua bảng. Chỉ nét mới → như cũ. Test `GridCurveAbsorbTests` (1901). F 1422.
- Nét xiên khi nhập chung (ảnh 06/12: tên 5–7, bóng lệch, lưới không ôm): `FitNewGroup` — Crosses với nhóm lệch ≥ 45°, đoạn thò / sin góc cắt, tên theo dãy gần cùng phương; nét lẻ → nhóm một trục. F 1423, test 1903.
