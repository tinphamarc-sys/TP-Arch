# ADR-0014: Tool tự kiểm tra bản mới qua repo phát hành công khai; cài khi người dùng tắt AutoCAD

Trạng thái: Đã chốt (2026-11-02). Người dùng yêu cầu: phát hành bản mới trên GitHub → người dùng mở tool thấy thông báo có gì mới → bấm nút là cập nhật.
Người dùng chốt hai điều trong chat 02/11: (1) bản cài đăng ở **một repo công khai riêng** (mã nguồn vẫn riêng tư); (2) bấm Cập nhật thì tool **chỉ tải và báo**,
người dùng **tự tắt AutoCAD rồi mở lại** (tool không tự đóng AutoCAD).

## Bối cảnh

- Repo `TP-Arch` riêng tư → máy người dùng (không đăng nhập GitHub) không đọc được Releases của nó.
- AutoCAD không gỡ được DLL đã nạp; file DLL còn bị giữ tới khi AutoCAD thoát → không thể "nạp lại ngay" trong phiên, cũng không chép đè được khi AutoCAD đang mở.
- Bản cài = thư mục `TPArch.bundle` trong `%AppData%\Autodesk\ApplicationPlugins` (ADR-0008). Thiết lập người dùng ở `%AppData%\TPArch` (nguyên tắc giao diện 22) —
  tách khỏi thư mục cài, cập nhật không đụng tới.

## Quyết định

- **Repo phát hành công khai** `tinphamarc-sys/TP-Arch-releases` (đổi được bằng biến repo `RELEASES_REPO`; tên cũng ghi ở `UpdateService.Owner / Repo`) — chỉ chứa
  Releases (zip + ghi chú), không mã nguồn. `release.yml` sau khi đăng release ở repo riêng thì đăng thêm sang repo này bằng secret `RELEASES_TOKEN`
  (fine-grained token, chỉ quyền Contents: Read and write trên repo phát hành). Thiếu secret → cảnh báo, không lỗi.
- **Ghi chú có gì mới** = mục `## Chưa phát hành` của `docs/CHANGELOG.md` (AI ghi mỗi PR, viết cho người dùng). Phát hành xong workflow đổi mục đó thành
  `## <phiên bản> — <ngày>` (đẩy lên main; main khóa thì cảnh báo). Dòng sau `---` trong ghi chú chỉ hiện trên trang GitHub.
- **Kênh**: chỉ bản đóng gói bởi `pack-release.ps1` với phiên bản khác 0.0.0 mang `AssemblyMetadata("TpaChannel", "release")` và tự kiểm tra. Bản THU-NHANH / build
  thử / gói thử của PR = "dev" → không tự kiểm tra (không ghi đè bản đang thử); `TPA_UPDATE` chỉ báo.
- **Trong tool** (Host `Updates/`):
  - Lúc rảnh đầu tiên: luồng nền gọi `GET https://api.github.com/repos/<repo>/releases/latest` (không cần token, giới hạn 60 lần / giờ / IP — mỗi lần mở AutoCAD
    một lần) → Core `UpdateRules.FindNewer` (so phiên bản số, bỏ draft / prerelease, chỉ nhận zip `TPArch-<v>.zip` qua https, lấy SHA-256 nếu GitHub cấp).
  - Có bản mới → nút **⬆ <phiên bản>** ở đầu khung palette (`UpdateChip`) + một dòng lệnh. Bấm → lệnh `TPA_UPDATE` → bảng có gì mới (`UpdateDialog`):
    Để sau / **Cập nhật** = tải (thanh tiến độ, Hủy được) → kiểm tra dung lượng + SHA-256 → giải nén vào `%LocalAppData%\TPArch\Update\<v>` → kiểm tra
    `PackageContents.xml` đúng phiên bản → "Đã sẵn sàng. Tắt AutoCAD rồi mở lại để dùng bản mới."
  - Tải xong (và mỗi lần mở AutoCAD còn bản chờ cài) → chạy ngay tiến trình chờ (Core `UpdateApplyScript`): chờ mọi acad.exe thoát → đổi tên gói cũ thành `.old`
    → chép gói mới → `Unblock-File` → xóa gói cũ; lỗi → trả gói cũ về, ghi log. **Sửa 02/11** (người dùng báo tắt / mở AutoCAD vẫn bản cũ với bản 0.2.1 / 0.2.2 —
    khi đó chạy `apply.ps1` lúc `PluginApp.Terminate`): không dựa vào Terminate nữa; script truyền bằng `-EncodedCommand` (chính sách chặn file .ps1 không áp dụng);
    tiến trình chờ tạo qua WMI `Win32_Process.Create` → không là con của acad.exe (AutoCAD đóng không kéo theo); mutex `Global\TPArchUpdate` → chỉ một tiến trình chờ;
    log từng bước (`waiting` / `ok` / `error …`) ở `%LocalAppData%\TPArch\Update\apply.log`.
  - Nút ⬆ ở đầu khung chỉ là icon (số phiên bản ở chú thích) — palette hẹp làm chữ bị cắt. Lần mở sau: đúng bản mới → dọn thư mục tải, dòng lệnh "đã cập nhật lên…", tab Trợ giúp
    hiện **Có gì mới**; lỗi → dòng lệnh báo, thử lại ở lần tắt sau.
- Không thêm gói NuGet (HttpClient, ZipFile, SHA256 có sẵn trong .NET; net48 thêm tham chiếu framework `System.Net.Http`, `System.IO.Compression*`).

## Hệ quả

- Người dùng phải làm MỘT lần: tạo repo công khai (có README) + token + secret — `docs/user-guide/cap-nhat-tu-dong.md`.
- Máy chưa có bản có bộ cập nhật (0.1.0) phải cài tay một lần bằng `CAI-DAT.bat`; máy 0.2.1 / 0.2.2 (bộ cài lúc Terminate, không chạy được trên máy người dùng) cũng
  cài tay một lần bản có bản sửa 02/11.
- Máy không ra Internet / chặn api.github.com → không thấy bản mới (lỗi chỉ ghi log).
- Nhiều AutoCAD cùng mở: script chờ TẤT CẢ acad.exe thoát (tối đa 12 giờ) mới chép.
