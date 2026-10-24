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

## ② Thử nhanh trên AutoCAD ở máy bạn (không cần build)

1. Mở trang PR → đợi dòng kiểm tra **release** chuyển ✅ (~3 phút). ❌ đỏ → bảo AI "PR bị lỗi build, sửa giúp".
2. Bấm tab **Checks** của PR → **release** (bên trái) → **Summary** → kéo xuống **Artifacts** → bấm **TPArch-0.0.0** để tải.
3. File tải về là **zip trong zip** → giải nén 2 lần → ra thư mục có `CAI-DAT.bat`.
4. **Đóng AutoCAD** → bấm đúp `CAI-DAT.bat` → mở AutoCAD → thử chức năng mới.
5. Có lỗi: chụp màn hình + gõ `TPA_DIAG`, gửi AI **trong cùng phiên đó** → AI sửa trên cùng PR → làm lại từ bước 1.

## ③ Thử ổn → phát hành bản nâng cấp

1. Trang PR → **Merge pull request** → **Confirm merge**.
2. **Actions** → **release** (bên trái) → **Run workflow** → nhập số phiên bản **lớn hơn bản trước** → **Run workflow**:
   thêm chức năng tăng số giữa (`0.1.0` → `0.2.0`); chỉ sửa lỗi tăng số cuối (`0.2.0` → `0.2.1`).
3. Đợi ✅ (~3 phút) → bản mới ở trang **Releases** (https://github.com/tinphamarc-sys/TP-Arch/releases).
4. Các máy: tải `TPArch-x.y.z.zip` (KHÔNG tải "Source code") → giải nén → đóng AutoCAD → `CAI-DAT.bat`. Bản cũ tự được thay.

Đừng bấm "Create a new release" trên trang Releases — tạo bản rỗng, không có file cài.

## ④ Tool được lưu ở đâu, có an toàn không

| Thứ gì | Ở đâu |
| --- | --- |
| Mã nguồn + toàn bộ lịch sử mọi lần sửa | Repo GitHub `tinphamarc-sys/TP-Arch` — Private, chỉ bạn và người được mời thấy |
| Mọi bản cài đã phát hành | Trang **Releases** — bản cũ không mất |
| Trí nhớ chung của các AI | `AGENTS.md`, `docs/HANDOFF.md`, `docs/plan.md`, `docs/sessions/`, `docs/adr/`, `docs/specs/` |
| Bản sao trên máy | `D:\Vide code\TP-Arch` — thỉnh thoảng chạy `git pull` để cập nhật |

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
