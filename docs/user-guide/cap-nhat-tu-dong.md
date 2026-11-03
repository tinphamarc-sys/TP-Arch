# Bật tự cập nhật cho TP-Arch (làm MỘT lần)

Mã nguồn TP-Arch để riêng tư, nên bản cài được đăng thêm sang một repo **công khai** chỉ chứa file cài. Tool trên máy người dùng đọc repo này để biết có bản mới
(ADR-0014). Bạn làm 3 bước dưới **một lần duy nhất**, sau đó mỗi lần phát hành sẽ tự đăng.

## Bước 1 — Tạo repo công khai chứa bản cài

1. Vào https://github.com/new
2. **Repository name**: `TP-Arch-releases` (đúng chữ này).
3. Chọn **Public**.
4. Tick **Add a README file** (bắt buộc — repo trống không đăng release được).
5. Bấm **Create repository**.

## Bước 2 — Tạo mã khóa (token) cho phép đăng bản cài vào repo đó

1. Vào https://github.com/settings/personal-access-tokens/new
2. **Token name**: `TP-Arch releases`. **Expiration**: chọn dài nhất cho phép (vd. 1 năm — hết hạn thì làm lại bước 2 + 3).
3. **Repository access** → **Only select repositories** → chọn `TP-Arch-releases`.
4. **Permissions** → **Repository permissions** → **Contents** → chọn **Read and write**.
5. Bấm **Generate token** → bấm nút copy (chuỗi bắt đầu `github_pat_…`). Không gửi chuỗi này cho ai, kể cả AI.

## Bước 3 — Cất mã khóa vào repo TP-Arch

1. Vào https://github.com/tinphamarc-sys/TP-Arch/settings/secrets/actions
2. Bấm **New repository secret**.
3. **Name**: `RELEASES_TOKEN`. **Secret**: dán chuỗi vừa copy. Bấm **Add secret**.

Xong. Từ giờ bấm **Actions → release → Run workflow** như cũ: bản cài + ghi chú "có gì mới" (lấy từ `docs/CHANGELOG.md`) tự đăng sang `TP-Arch-releases`.

## Người dùng thấy gì

- Mở AutoCAD → vài giây sau đầu bảng công cụ hiện nút **⬆ 0.3.0** (màu cam) + dòng lệnh "có bản mới".
- Bấm nút → bảng **Có gì mới** → **Cập nhật** → tải xong: "Tắt HẾT AutoCAD, đợi 15 giây rồi mở lại."
- Tắt AutoCAD → mở lại → dòng lệnh "đã cập nhật lên bản 0.3.0"; tab Trợ giúp có mục **Có gì mới**. Mọi thiết lập giữ nguyên.
- Tab Trợ giúp có nút **Cập nhật** để kiểm tra bất cứ lúc nào (lệnh `TPA_UPDATE`).

## Lưu ý

- Máy đang dùng bản 0.1.0, 0.2.1 hoặc 0.2.2 phải cài tay bản mới một lần bằng `CAI-DAT.bat` (bộ cập nhật của 0.2.1 / 0.2.2 tải được nhưng không cài được);
  từ đó về sau tự cập nhật.
- Tải xong mà mở lại vẫn bản cũ (dòng lệnh báo "đã tải nhưng CHƯA cài"): AutoCAD cũ chưa thoát hẳn lúc mở lại — tắt HẾT các cửa sổ AutoCAD, đợi ~15 giây (Task Manager không còn acad.exe) rồi mở. File log ghi cả mã tiến trình AutoCAD đang chờ. Vẫn cũ → gửi file `%LocalAppData%\TPArch\Update\apply.log`.
- Bản thử nhánh (`THU-NHANH.bat`) không tự cập nhật — để không ghi đè bản đang thử.
- Quên bước 2–3: phát hành vẫn chạy, nhưng có cảnh báo vàng "Chưa có secret RELEASES_TOKEN" và tool của người dùng không thấy bản mới.
