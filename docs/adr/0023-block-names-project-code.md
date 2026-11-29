# ADR-0023: Tên block tool mang mã dự án thay cho "TPA"

Trạng thái: Chấp nhận (2026-11-27, người dùng chốt 2 câu). Spec `docs/specs/interop/README.md` mục "Tên block theo mã dự án". Bổ sung nguyên tắc 5 của ADR-0011.

## Bối cảnh

Người dùng (27/11, ảnh BEDIT `TPA_TRUC_3_…`, EATTEDIT `TPA_BONG_TRUC_…`): "các block đổi tên TPA thành mã kí hiệu dự án". Trước đây mọi block tool tên `TPA_<loại>_…`
và khoảng 80 chỗ trong code nhận block theo tiền tố tên đó (đồng bộ, dọn block, quét file đối tác, nhận nuôi).

## Quyết định (người dùng chốt từng câu 27/11)

1. **Mọi block tool, kể cả thư viện** (cửa block động, đồ nội thất nạp từ file, ký hiệu cos tự vẽ…) mang mã dự án: `KIMTON_TRUC_3_…`, `KIMTON_DOOR_…`.
2. **Tự đổi tên hết**: bản vẽ cũ (`TPA_…`) và khi đổi Mã dự án → mọi block tool đổi sang mã hiện tại khi bấm ⟳ hoặc ngay khi lưu Mã dự án mới (một bước UNDO cùng lệnh).

## Kỹ thuật

- Code vẫn viết tên GỐC `TPA_<loại>_…`; Core `Interop/ToolBlockNames` đổi qua lại: `Apply` (gốc → mã), `Canonical` (tên trên bản vẽ → gốc), `HasPrefix`, `Renamed`, `Same`.
- Mã = `GroupBlockNames.ProjectCode` với `_` đổi thành `-` (tên đọc ngược một nghĩa). Mã cũ lưu ở `ProjectInfo.PastCodes` (trường thêm có mặc định, không tăng phiên bản).
- **Chỉ nhận block tool khi phần trước `_` đầu tiên là `TPA` hoặc mã đã biết** (mã hiện tại + mã cũ của các bản vẽ đã mở — `ToolBlockNames.Remember`) VÀ phần sau thuộc
  `ToolBlockNames.Kinds`. Block của người dùng (`CAY_TRUC_DAO`, `GACH_SAN_01`) không bao giờ bị đổi tên / dọn (bộ soát 27/11: cách nhận theo mọi mã sẽ xóa block người dùng).
- Cad `ToolBlocks`: `Code` / `Real` / `Find` (mã hiện tại → tên gốc → mã cũ) / `Is` / `Normalize` / `RenameAll` (bỏ qua lúc BEDIT / REFEDIT); `Create` / `FreeName` /
  `Prepare` / `Purge*` tự áp mã. Vân tay lưu tên thật; `ChangeScanner` không coi đổi mã là sửa của đối tác.
- **Loại block tool mới**: thêm tiền tố gốc vào `ToolBlockNames.Kinds`, tạo qua `ToolBlocks.Create` (hoặc `Name = ToolBlocks.Real(...)`), tìm qua `ToolBlocks.Find`, nhận
  qua `ToolBlocks.Is` / `ToolBlockNames.HasPrefix` — không `table.Has("TPA_…")` / `StartsWith("TPA_…")`.

## Hệ quả

- Block nhóm (`{DA}-{VITRI}-{NHOM}`): đổi Mã dự án → thay đoạn mã cũ trong tên (`GroupBlockNames.RenameCode`, `GroupBlockSpaces.RenameCode`); block đang mở sửa giữ tên.
- Kiểu dim `TPA_TK_LEADER_…`, layer, lệnh `TPA_*` không đổi (không phải block).
- Bản tool cũ mở file mới: không nhận ra block mang mã → coi như block lạ (dữ liệu BIM trên bản chèn vẫn còn).
