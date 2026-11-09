# ADR-0019: Gói cài nạp qua cửa vào TPArch.Loader — thử bản build trong AutoCAD thứ hai

Trạng thái: Đã chốt (2026-11-09, người dùng hỏi "có cách nào test nhanh AutoCAD trên máy tôi bằng cách giả lập một chương trình song song… mỗi lần
test phải tắt hết AutoCAD để mở lại rất bất tiện").

## Bối cảnh

- AutoCAD không gỡ được DLL đã nạp → muốn chạy bản build mới phải mở một tiến trình AutoCAD mới.
- Mở AutoCAD thứ hai rồi NETLOAD bản build KHÔNG được: gói cài `TPArch.bundle` (ApplicationPlugins) tự nạp `TPArch.Plugin.dll` lúc khởi động, rồi NETLOAD
  bản build cùng tên assembly bị .NET bỏ qua (trả lại bản đã nạp). Đo trên máy người dùng 09/11: AutoCAD thử khóa DLL trong `TPArch.bundle`, DLL trong
  `artifacts\bin` không bị khóa → đang chạy bản cũ dù build bao nhiêu lần.
- Tắt tự nạp (APPAUTOLOAD theo profile `/p`) đổi profile hiện hành của AutoCAD làm việc ở lần mở sau → loại.

## Quyết định

1. `PackageContents.xml` trỏ vào **`TPArch.Loader.dll`** (project `src/Host/TPArch.Loader`, không tham chiếu project TP-Arch nào). Loader gọi
   `ExtensionLoader.Load` cho `TPArch.Plugin.dll`: bình thường là bản cạnh nó (trong gói cài) — y như trước; có biến môi trường **`TPARCH_DEV_BIN`** và thư
   mục đó có `TPArch.Plugin.dll` → nạp bản đó và báo "TP-Arch bản thử: …" trên dòng lệnh.
2. `tools/thu-song-song.ps1` (`THU-SONG-SONG.bat`): test Core → build → chép bản build + `standards\` sang `artifacts\thu-song-song\<giờ>` (AutoCAD thử khóa bản
   chép, `artifacts\bin` vẫn build lại được) → đóng AutoCAD thử lần trước theo mã tiến trình + giờ khởi động đã ghi (KHÔNG theo tên cửa sổ) → mở AutoCAD với
   biến `TPARCH_DEV_BIN` chỉ cho tiến trình đó. Máy chưa cài gói → NETLOAD thẳng bản chép; gói cài cũ (chưa có Loader) → dừng, nhắc cài lại một lần.

## Hệ quả

- AutoCAD làm việc mở bình thường không có biến → luôn chạy bản đã cài; tự cập nhật (ADR-0014) không đổi: Plugin vẫn nằm ở `Contents\<năm>\`.
- Plugin chạy từ bản chép (không phải gói cài) → `UpdateService` coi là bản dev, không tự cập nhật trong AutoCAD thử.
- Hai AutoCAD dùng chung `%AppData%\TPArch` (thiết lập, thư viện) và log.
- Chưa kiểm trên máy SECURELOAD = 1 / 2 (máy người dùng = 0): `artifacts\thu-song-song` không nằm trong TRUSTEDPATHS — có thể hiện hộp cảnh báo khi nạp.
- Máy đã cài bản cũ phải cài lại một lần (THU-NHANH / bản phát hành kế tiếp) mới thử song song được.
