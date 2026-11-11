# Hướng dẫn quy trình — phát triển, thử, phát hành TP-Arch (cho người không viết code)

Mọi việc làm trên trình duyệt, không cần gõ lệnh. Repo: https://github.com/tinphamarc-sys/TP-Arch

## ① Phát triển một chức năng

1. Mở công cụ AI có kết nối GitHub (Claude Code, ChatGPT Codex, Google Jules, GitHub Copilot, Cursor…), chọn repo `TP-Arch`.
2. Câu mở đầu (dùng cho MỌI công cụ):
   > Đọc AGENTS.md và docs/HANDOFF.md rồi làm: <việc cần làm>. Làm trên nhánh mới. Cuối phiên cập nhật HANDOFF.md,
   > ghi nhật ký phiên và tạo pull request.
3. AI làm xong đưa link **pull request (PR)** = đề xuất thay đổi. Bản chính (`main`) **chưa bị đụng tới**.

Mỗi lúc chỉ cho **một** AI làm trên một PR. Chat thường không kết nối GitHub (ChatGPT / Gemini trên web): dán nội dung
`docs/HANDOFF.md` vào đầu cuộc trò chuyện — code nó viết phải tự chép vào, dễ lệch, nên hạn chế.

## ② Thử trên AutoCAD ở máy bạn

### Cách A — `THU-NHANH.bat` (nhanh, khuyên dùng, ~2 phút)

**Chuẩn bị một lần** trên PC:
1. Cài **Git** nếu chưa có: https://git-scm.com/download/win (cài xong mở lại cửa sổ lệnh).
2. Có thư mục dự án bằng **một** trong hai cách:
   - **Clone** (khuyên dùng): mở PowerShell → `git clone https://github.com/tinphamarc-sys/TP-Arch.git "D:\Vide code\TP-Arch"`
   - **Hoặc** tải ZIP từ GitHub → giải nén vào `D:\Vide code\TP-Arch` (script sẽ tự liên kết với GitHub lần đầu chạy).

Thư mục `D:\Vide code\TP-Arch` từ giờ chỉ là **bản sao để thử** — không sửa tay trong đó; code thật nằm trên GitHub.

**Mỗi lần thử:**
1. AI trên web làm xong → báo **tên nhánh** (vd. `claude/g1a-grid-core`).
2. **Đóng AutoCAD** → mở thư mục `D:\Vide code\TP-Arch` → bấm đúp **`THU-NHANH.bat`**.
3. Hiện danh sách nhánh mới cập nhật → **Enter** = nhánh mới nhất (thường là nhánh AI vừa làm), hoặc gõ số / tên nhánh.
4. Đợi chữ xanh **XONG** → mở AutoCAD → thử.
5. Lỗi: chụp màn hình + `TPA_DIAG` (lỗi lúc build: gửi file `artifacts\setup-log.txt`) → gửi AI **trong cùng phiên** → AI sửa,
   đẩy lên cùng nhánh → bấm `THU-NHANH.bat` lần nữa.

Quay về bản chính (đã merge): `THU-NHANH.bat` → chọn `main`.
Không cần đợi GitHub build: máy bạn tự build (lần đầu tải .NET SDK + gói NuGet, chậm hơn).

### Cách B — tải gói thử của pull request (máy không có thư mục dự án)

1. Mở trang PR → đợi dòng kiểm tra **release** chuyển ✅ (~3 phút). ❌ đỏ → bảo AI "PR bị lỗi build, sửa giúp".
2. Bấm tab **Checks** của PR → **release** (bên trái) → **Summary** → kéo xuống **Artifacts** → bấm **TPArch-0.0.0** để tải.
3. File tải về là **zip trong zip** → giải nén 2 lần → ra thư mục có `CAI-DAT.bat`.
4. **Đóng AutoCAD** → bấm đúp `CAI-DAT.bat` → mở AutoCAD → thử chức năng mới.

### Cách C — `THU-SONG-SONG.bat` (KHÔNG phải tắt AutoCAD đang làm việc)

Dùng khi AI làm ngay trên PC này (thư mục `D:\Vide code\TP-Arch`) và bạn đang mở AutoCAD làm việc. Script mở **một AutoCAD thử riêng**
nạp đúng bản vừa sửa; AutoCAD làm việc vẫn chạy bản đã cài, không bị đụng.

**Chuẩn bị một lần:** tắt hết AutoCAD → `THU-NHANH.bat` một lần (để bản cài có "cửa vào" cho AutoCAD thử) → kéo thả file bản vẽ thử
(vd. `Test_TP_Arch.dwg`) vào **`THU-SONG-SONG.bat`** — tool nhớ file này cho các lần sau.

**Mỗi lần thử:** bấm đúp **`THU-SONG-SONG.bat`** → script test + build (~1 phút) → đóng AutoCAD thử lần trước (chỉ cái do nó mở) →
mở AutoCAD thử mới với file thử. Dòng lệnh AutoCAD thử hiện **"TP-Arch bản thử: …"** là đúng bản mới.
- Muốn giữ thay đổi trong file thử: **Ctrl+S** trong AutoCAD thử trước khi bấm lại (AutoCAD thử bị đóng ngang, không hỏi lưu).
- Test / build lỗi → script dừng, AutoCAD thử cũ vẫn mở; chụp chữ đỏ gửi AI.
- File thử đang mở trong AutoCAD làm việc → AutoCAD thử mở dạng chỉ đọc; dùng file thử riêng.
- Thiết lập tool (`%AppData%\TPArch`) dùng chung hai AutoCAD — đổi thiết lập trong AutoCAD thử là AutoCAD làm việc cũng thấy ở lần mở sau.

## ③ Thử ổn → merge → phát hành bản nâng cấp

### Merge pull request (đưa thay đổi vào bản chính `main`) — từng bước

1. Mở repo https://github.com/tinphamarc-sys/TP-Arch → bấm tab **Pull requests** (hàng tab trên cùng, cạnh **Code**).
   Hoặc bấm thẳng link PR AI gửi (vd. `.../pull/5`).
2. Bấm vào PR cần merge (dòng có chấm xanh **Open**).
3. Kéo xuống cuối trang, xem khung kiểm tra:
   - ✅ **All checks have passed** (có dòng `release`, `ci` xanh) → làm tiếp bước 4.
   - 🟡 đang chạy → đợi vài phút, tải lại trang.
   - ❌ đỏ → **không merge**; bảo AI: "PR bị lỗi build, sửa giúp".
   - **This branch has conflicts** → **không merge**; bảo AI: "PR bị xung đột với main, sửa giúp".
4. Bấm nút xanh **Merge pull request** → bấm **Confirm merge**. (Nút có mũi tên ▾ thì để mặc định *Create a merge commit*.)
5. Hiện chữ tím **Merged** là xong. Nút **Delete branch** hiện ra → bấm cũng được (an toàn, khôi phục lại được), không bấm cũng không sao.
6. Trên PC: đóng AutoCAD → `THU-NHANH.bat` → chọn **`main`** để máy dùng bản chính mới.

Lưu ý:
- AI nói "các nhánh xếp chồng, chỉ cần merge PR cuối" → chỉ merge đúng PR đó, nó đã chứa cả việc của các nhánh trước.
- Nhiều PR riêng lẻ → merge theo thứ tự AI ghi (cũ trước, mới sau); merge xong một cái thì đợi PR sau chạy kiểm tra lại ✅ rồi mới merge tiếp.
- Merge nhầm → mục ⑤ (Revert) đưa code về như cũ. Merge **chưa** phát hành bản cài cho các máy khác — phải làm tiếp bước phát hành bên dưới.

### Phát hành bản cài mới (sau khi merge)

1. (Đã merge theo hướng dẫn trên.)
2. **Actions** → **release** (bên trái) → **Run workflow** → nhập số phiên bản **lớn hơn bản trước** → **Run workflow**:
   thêm chức năng tăng số giữa (`0.1.0` → `0.2.0`); chỉ sửa lỗi tăng số cuối (`0.2.0` → `0.2.1`).
3. Đợi ✅ (~3 phút) → bản mới ở trang **Releases** (https://github.com/tinphamarc-sys/TP-Arch/releases).
4. Các máy đã có bản tự cập nhật (sau 0.1.0): mở AutoCAD → bấm nút **⬆ x.y.z** cam ở đầu bảng công cụ → **Cập nhật** → tắt AutoCAD, mở lại. Xong.
   (Cần làm một lần `docs/user-guide/cap-nhat-tu-dong.md` — repo công khai + mã khóa `RELEASES_TOKEN`.) Phần "Có gì mới" lấy từ `docs/CHANGELOG.md`.
   Máy mới / còn bản 0.1.0: tải `TPArch-x.y.z.zip` (KHÔNG tải "Source code") → giải nén → đóng AutoCAD → `CAI-DAT.bat`. Bản cũ tự được thay.

Đừng bấm "Create a new release" trên trang Releases — tạo bản rỗng, không có file cài.

## ④ Tool được lưu ở đâu, có an toàn không

| Thứ gì | Ở đâu |
| --- | --- |
| Mã nguồn + toàn bộ lịch sử mọi lần sửa | Repo GitHub `tinphamarc-sys/TP-Arch` — Private, chỉ bạn và người được mời thấy |
| Mọi bản cài đã phát hành | Trang **Releases** — bản cũ không mất |
| Trí nhớ chung của các AI | `AGENTS.md`, `docs/HANDOFF.md`, `docs/plan.md`, `docs/sessions/`, `docs/adr/`, `docs/specs/` |
| Bản sao để thử trên máy | `D:\Vide code\TP-Arch` — `THU-NHANH.bat` tự cập nhật từ GitHub; không sửa tay |

Làm một lần:
1. **Bật xác thực 2 lớp GitHub**: https://github.com/settings/security → Two-factor authentication → Enable.
2. **Khóa nhánh `main`** (AI không sửa thẳng bản chính được): repo → **Settings** → **Rules** → **Rulesets** →
   **New ruleset** → **New branch ruleset** → tên `bao-ve-main`, Enforcement **Active** → Target branches: **Add target** →
   **Include default branch** → tích **Restrict deletions**, **Require a pull request before merging**,
   **Require status checks to pass** (Add checks: `release`, `core-tests`), **Block force pushes** → **Create**.
3. Mời người khác: **Settings** → **Collaborators** → **Add people** (họ mới tải được bản cài ở Releases).

Không bao giờ dán mật khẩu / khóa API vào code hay vào chat với AI.

## ⑤ AI code lỗi — quay lại bản không lỗi

| Tình huống | Cách xử lý |
| --- | --- |
| PR **chưa merge** bị lỗi | Trang PR → **Close pull request**. Bản chính không bị ảnh hưởng. |
| **Đã merge** mới thấy lỗi | Mở lại PR đó → **Revert** → **Create pull request** → đợi ✅ → **Merge**. Code quay về như trước PR. |
| **Đã phát hành** bản lỗi | Trang **Releases** → tải bản tốt trước đó → `CAI-DAT.bat` trên các máy. Sau đó sửa và phát hành số mới. |
| Hỏng nặng, không rõ từ đâu | Bảo AI: "Đưa code về giống hệt bản v0.1.0, làm bằng pull request." (mỗi bản phát hành có tag `v…`) |

Không thay đổi nào mất vĩnh viễn — tệ nhất là quay lại phiên bản trước.

## ⑥ Đổi AI / công cụ mà không mất ngữ cảnh

- Cuối mỗi phiên luôn nhắc: "Cập nhật docs/HANDOFF.md, docs/plan.md, ghi nhật ký phiên, tạo pull request."
- Điều bạn chốt trong chat (thứ tự việc, cách giao diện…) → bảo AI "ghi điều này vào plan / spec". Chỉ nói trong chat thì AI
  sau không biết.
