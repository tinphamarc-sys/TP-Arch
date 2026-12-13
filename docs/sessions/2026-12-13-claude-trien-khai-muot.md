# 2026-12-13 — Claude Code (Opus 5.5) — Bản vẽ triển khai hết lag khi dời chữ / dời cả mặt cắt

Nhánh / PR: `claude/trien-khai-muot` (nền `main` 0.4.0)

## Người dùng báo
- Ảnh MẶT CẮT A (mũi tên chỉ ký hiệu cos và ghi chú vật liệu): "move chữ ghi chú, hoặc move tự do các ghi chú, quét chọn move cả một mặt cắt, thì bị lag … mỗi khi chỉ 1 thao
  tác nhỏ thì cả bản vẽ bị vẽ lại … hatch cũng vẽ lại, mặc dù không có thay đổi liên quan tới nó."

## Đo (AutoCAD 2021 thử riêng, bản sao KIMTON_T3, LISP + vlr-command-reactor để lệnh đồng bộ theo sau chạy thật)
- Dời chữ ghi chú: lệnh đồng bộ 0,4–2,8 s, vẽ lại CẢ bộ.
- Dời nguyên mặt cắt: 62/66 nét bị xóa, vẽ lại (~0,5–1,2 s).
- Mỗi lần đồng bộ xét cả 5 bộ (~350 ms đọc mô hình); "so bộ" của đồng bộ dự án ~70–157 ms sau mỗi lệnh đồng bộ.
- Bỏ một vùng chọn lớn ~0,7 s — đo cả khi KHÔNG nạp TP-Arch → của AutoCAD.

## Gốc
1. Chữ ghi chú dời → `NotesDisconnected` → vẽ lại cả bộ chỉ để nối leader.
2. Hình bị dời nguyên khối: `RemoveLoose` không cho nét vào kho dùng lại (chữ ký tính theo gốc cũ) → xóa hết rồi tạo lại.
3. Watcher không biết đối tượng nào vừa đổi → mọi lệnh xét mọi bộ, đọc cả mô hình.
4. MOVE dim xóa / thêm block mũi tên `_ArchTick` trong block `*D` → bị coi là "block đổi" → xét mọi bộ; nét len / phào của mặt cắt cũng ép xét mọi bộ.

## Đã làm (module Project)
- `RoomDeployWatcher`: ghi mã block / thuộc tính / chữ / leader vừa đổi (chỉ ghi, mục 33; quá 3000 → mọi bộ), gộp qua các lệnh chưa xét; `DeploysOf` (đối tượng có thẻ bộ /
  neo bộ → bộ đó; block ngoài bộ → mọi bộ; block trong block vô danh bỏ qua); `OnlyDeployCurves` cho nét layer len / phào.
- `RoomDeployRenderer.CheckDeploy(modelUnchanged)` → `DeployDirt`; `ReconnectNotes` nối leader tại chỗ (đổi phía → vẽ lại như cũ).
- `DeployReuse`: nét của hình đã dời vào kho khóa `~` + chữ ký gốc cũ; `DrawView` lấy lại khi hình vẽ đúng chỗ đã ghim; `Retag` dời thẻ (vân tay, điểm mốc).
- `RoomDeploySyncCommand`: chỉ các bộ `PendingDeploySync`, đo từng bước (`RedrawTimer`). `ProjectShareWatcher` bỏ qua lệnh đồng bộ triển khai.

## Kiểm tra
- Test Core 2186 xanh (Core không đổi); build 2021 + 2025 xanh.
- AutoCAD thử: dời chữ → watcher 34 ms + đồng bộ 44 ms ("1 nối ghi chú"); leader đầu cuối theo chữ (24454,1;−6750,9). Dời nguyên mặt cắt A → 10 + 41 ms, 51/51 nét còn
  nguyên. Dời mặt cắt + neo → vẽ lại, dùng lại 186/224 (566 ms, trước ~1 s và 0 dùng lại).
- CHƯA: thử bằng chuột trên file người dùng, Ctrl+Z / Ctrl+Y → F 1661–1666.

## Còn lại
- Lần sửa đầu sau khi cài bản mới vẽ lại một lần (BuildStamp đổi theo bản build — cố ý).
- Bấm cửa trên hình triển khai: `ShowPartnerOpeningPanel` ~322 ms trên file KIMTON — chưa đụng.
