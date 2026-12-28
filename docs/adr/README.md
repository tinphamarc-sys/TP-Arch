# Architecture Decision Records

Mỗi quyết định kỹ thuật quan trọng là một file `NNNN-ten-ngan.md`: Bối cảnh → Quyết định → Hệ quả.
Muốn đổi một quyết định: viết ADR mới thay thế, ghi "Thay thế ADR-xxxx", không sửa ADR cũ.

| ADR | Quyết định |
| --- | --- |
| [0001](0001-autocad-dotnet-plugin.md) | Plugin AutoCAD .NET (C#) dạng module, kiến trúc 5 lớp |
| [0002](0002-data-json-xrecord.md) | Dữ liệu JSON có schemaVersion trong XRecord, serializer có sẵn của .NET |
| [0003](0003-build-per-acad-version.md) | Build theo thuộc tính AcadVersion; net48 tham chiếu DLL AutoCAD 2021 |
| [0004](0004-minimal-dependencies.md) | Tối thiểu thư viện ngoài; không DI container; MVVM tự viết |
| [0005](0005-settings-in-drawing.md) | Cài đặt dự án lưu trong bản vẽ (NOD), mặc định từ standards/ |
| [0008](0008-acad-refs-nuget-release.md) | DLL tham chiếu AutoCAD từ NuGet; GitHub Actions phát hành TPArch-<phiên bản>.zip |
| [0009](0009-grid-groups-anchors.md) | Lưới trục v2: nhóm trục lưu tường minh, gắn vào nút / trục; cấu kiện gắn theo cặp mã trục + độ lệch tâm |
| [0010](0010-symbols-attribute-blocks.md) | Ký hiệu của tool là block có thuộc tính đặt riêng ngoài Model (sửa được khi không có TP-Arch) |
| [0012](0012-grid-axis-blocks.md) | Mỗi trục lưới là một block riêng có thuộc tính; block lưới làm neo chỗ đặt |
| [0013](0013-user-shortcuts-pgp.md) | Phím tắt người dùng: gõ tắt ghi vào khối riêng cuối acad.pgp; phím trong lệnh chặn ở PreTranslateMessage, không chặn Space / Enter / Esc |
| [0014](0014-auto-update-public-releases.md) | Tự cập nhật: bản cài đăng sang repo công khai TP-Arch-releases; tool báo bản mới, tải, cài khi người dùng tắt AutoCAD |
| [0015](0015-room-deploy-shared-model.md) | Triển khai phòng dùng mô hình BIM chung; mặt bằng phòng + 4 mặt đứng nội thất là khung nhìn sinh lại (`tpa.roomdeploy`) |
| [0016](0016-room-deploy-loose-entities.md) | Bộ triển khai phòng = block neo + đối tượng rời có thẻ nguồn XData `TPA_REPR`; ⟳ giữ nét sửa tay; bấm nét → cấu kiện gốc |
| [0017](0017-ui-design-system-v2.md) | Quy chuẩn UI v2: một nguồn màu có test tương phản, control dùng chung, thông báo nhỏ + tiến độ, trạng thái trống, gợi ý lần đầu |
| [0019](0019-bundle-loader-thu-song-song.md) | Gói cài nạp qua cửa vào TPArch.Loader; biến TPARCH_DEV_BIN cho AutoCAD thử song song nạp bản vừa build |
| [0020](0020-grid-bubble-blocks.md) | Bóng trục là block riêng 1:1 mm giấy (Scale = tỷ lệ, Uniform), sửa chữ bóng = đổi tên trục; block trục chỉ còn nét |
| [0022](0022-deploy-group-blocks.md) | Mặt bằng gốc = block nhóm có tên (Tường / Hệ trục / Vật dụng mỗi tầng); trích đoạn = bản chèn của chính block đó + XCLIP; sửa bằng tool = mở block tại chỗ |
| [0023](0023-block-names-project-code.md) | Tên block tool mang mã dự án thay "TPA" (kể cả thư viện); ⟳ / đổi Mã dự án tự đổi tên; chỉ nhận mã đã biết — không đụng block người dùng |
| [0024](0024-grid-axis-polyline.md) | Nét trục lưới = Polyline mang dữ liệu (thay block trục); grip tool giữ nguyên; sửa thành hình khác → giữ hình, lưới theo hai đầu nét |
| [0025](0025-free-drawing.md) | Vẽ tự do, vẽ nhanh: vẽ trước định nghĩa sau, thông tin dự án chỉ là gợi ý, tab = nút tạo / mini panel = sửa, thanh icon 7 ô (chặng V) |
| [0028](0028-kieu-c-command-tiles.md) | Giao diện kiểu C: nút lệnh chữ nhật có ô icon màu nhóm + chữ ngắn, tên nhóm màu, màu nhóm là token theo theme, Tiêu chuẩn sau Dự án, logo compa |
| [0029](0029-deploy-model-snapshot.md) | Bộ triển khai phòng: tìm bộ qua block neo (không quét cả Model), đọc mô hình MỘT lần cho mọi bộ trong vòng xét / vẽ lại; lệnh `TPA_PERF` đo tốc độ |
| [0030](0030-deploy-content-keys-draft-tolerance.md) | Món hình triển khai khóa theo nội dung (sửa tay chỉ chặn món cùng khóa, nhớ món đã xóa), sai số bản vẽ 4 mm dùng chung, dim người dùng tách / gộp được nhường |
| [0031](0031-tp-arch-folder-shared-standards.md) | Thư mục TP Arch (thư viện, mẫu, tiêu chuẩn, thiết lập cá nhân — đổi ở tab Thiết lập, copy / Google Drive sang máy khác) + MỘT bộ tiêu chuẩn chung cho mọi bản vẽ (thay NOD `TPA_SETTINGS`) |
| [0032](0032-niche-plain-polyline.md) | Hốc tường là polyline thường (dữ liệu + XData), tường TP-Arch tự khoét lúc vẽ lại, nét / hatch tường CAD bị cắt ở miệng hốc và trả lại khi dời / xóa |
| [0033](0033-edit-selected-spread-button.md) | Bỏ nút gạt Đồng bộ ǀ Riêng: sửa chỉ đổi món đang chọn, lan bằng nút "Áp cho N … khác" (ký hiệu, cos, ghi chú, dim, tag cửa, đồ nội thất) |
| [0034](0034-ai-self-test-robot.md) | AI tự thử trong AutoCAD thật bằng chuột + phím (`tools/robot`): chỉ chạy khi người dùng rời máy, thư mục giả, chỉ đụng AutoCAD do nó mở |
| [0035](0035-picture-tabs.md) | Tab đi theo thứ tự làm hồ sơ, mẫu bấm là làm, khung tên gõ thẳng (nút hình to, hàng "vẽ ngay": thay bằng 0037) |
| [0037](0037-icon-tabs.md) | Nút icon nét mảnh (kiểu F), một tab Vẽ, đổi mặt bằng / cắt / đứng bằng M / C / D ở dòng lệnh; tab chỉ có nút, không có hàng chọn hình, không có hàng kiểu |
