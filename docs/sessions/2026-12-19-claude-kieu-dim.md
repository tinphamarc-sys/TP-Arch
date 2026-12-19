# 2026-12-19 — Claude (Opus 5.5) — Mục KIỂU DIM trong ⚙ Tiêu chuẩn

Nhánh / PR: `claude/kieu-dim` (nền main 19831ce = 0.5.7)

## Người dùng yêu cầu
- "thêm 1 dòng thiết lập tiêu chuẩn dim nằm dưới tỷ lệ và chữ, chức năng có thể hút 1 dim trên cad lưu vào folder của tool, khi chọn mẫu dim đó, bấm áp chuẩn thì tool áp vào bản
  vẽ cad dim đó mặc định với các tỷ lệ thông dụng khác nhau (có thể thiết lập tùy chọn thêm/bớt), cho xem trước demo".
- Lượt 2 (ảnh Modify Dimension Style, ô Fixed length extension lines): "Chọn thay cho mọi dim, tách riêng kiểu dim ra thành 1 mục riêng như mục tỷ lệ & chữ, các dim áp vào mặc định
  luôn kiểm vào nút trên hình, khi bấm áp chuẩn nếu bản vẽ đã có các dim trùng tên, thì tool tự động áp đè".
- Lượt 3: "đề xuất thêm các thiết lập thông dụng cho dim". Lượt 4: nút quét dim + áp riêng → sửa lại "quy trình là người dùng chỉnh trên tab => quét dim => bấm vào icon áp".
- Câu cuối: áp xong ô trên tab "Tự về như chuẩn".

## Đã làm
- Demo 4 lượt: https://claude.ai/artifact/MtnchkNbumBxdMF497eV2j. Spec `docs/specs/settings/dim-style.md` (11 điểm chốt).
- Core: `DimStyleSpec` thêm trường (không tăng version); `DimStyleRules`, `DimRows`, `DimSampleLibrary`; thư mục `Thư viện\Dim`. Test `DimStyleRulesTests` (+ DimRows, thư viện).
- Cad / Standards: `DimStyles.Write / MakeCurrent / Read / ApplyOverrides` (chung `Fill` với `Ensure`), `DrawingSettingsStore.ApplyDimStyles` trong Áp chuẩn.
- Module Settings: `DimStyleViewModel`, `DimStyleCommands` (`TPA_DIM_SAMPLE_PICK`, `TPA_DIM_APPLY`), XAML khối Kiểu dim, Lưu ghi mẫu chờ; `CommandPlacements` thêm hai lệnh.

## Kiểm tra
- Test Core 2696 xanh; build module Settings 2021 + 2025 xanh. Trong AutoCAD: CHƯA (F 1970–1976).

## Lưu ý cho AI sau
- `Dimension` không có `Dimtxsty` — kiểu chữ của dim là `TextStyleId`.
- Hai câu người dùng không trả lời (tên kiểu, Áp chuẩn sau áp riêng) làm theo đề xuất — nếu người dùng muốn khác thì đổi spec mục 6 / 11.
- Mốc "Tạo cho" mặc định ở `standards/project-defaults.json` (`dim.style.scales`).
