# TP-Arch — hướng dẫn cho Claude

TP-Arch là bộ plugin AutoCAD **chuyên ngành kiến trúc / nội thất**, viết bằng C# (.NET), dạng module.
Hướng phát triển (ADR-0007, 19/10): MỘT bộ tool khép kín theo QUY TRÌNH chuẩn BIM — thiết lập dự án → trục, cos → dựng tường,
cửa, cấu kiện, nội thất → tạo bản vẽ theo kịch bản → chú thích, thống kê → sắp xếp bản vẽ, danh mục, in. Thanh icon dọc
bên trái, thứ tự icon = thứ tự quy trình (spec `docs/specs/ui/README.md`). Kế hoạch: `docs/plan.md`.
Ảnh sxCAD (`docs/reference/sxcad-ui/`) chỉ còn là tham khảo chức năng, KHÔNG còn là mẫu giao diện phải clone.

## Nguyên tắc giao diện (người dùng chốt 19/10 — áp dụng cho MỌI tính năng mới)

1. **Palette chỉ chứa thông tin LỚN, thiết lập ít sửa** (thông tin dự án, tầng, kiểu tường / cửa, thư viện, kịch bản bản vẽ…).
2. **Vẽ / sửa / điều chỉnh = chuột + phím + mini panel giữa màn hình**, hiện đúng lúc (như đặt cửa kiểu Revit); click đối
   tượng → mini panel sửa nhanh; ESC thoát. Không bắt người dùng quay ra palette giữa lúc vẽ. Mục tiêu: ít thao tác như Revit.
3. **⚙ Tiêu chuẩn chỉ chứa thứ thuộc ISO** (layer, nét, màu, vật liệu + hatch, kiểu chữ / dim, ký hiệu, đặt tên, khung tên) —
   hồ sơ cá nhân / công ty. Thiết lập gắn với một công cụ thì đặt NGAY CẠNH công cụ đó.
4. **Kiểu đối tượng có tên** (T110, T220, D1…) như Revit; thông số lẻ chỉ sửa ở mini panel.
5. Tên tab ngắn (Tường, Cửa, Cấu kiện…). Mọi màu dùng `DynamicResource` (có chế độ sáng / tối).
6. Thiết lập lớn có nhiều số (tầng, lưới…) → bảng giữa màn hình có xem trước, không nhồi vào palette.
7. **Bản vẽ đặt và in trên MODEL** (khung bản vẽ + bảng bộ bản vẽ, bấm → zoom vừa khung); layout / viewport để sau bản 1.
8. Thanh icon mở rộng ĐÈ lên nội dung (palette hẹp). Màu: xám trung tính + nhấn cam đỏ (tối #F2603D, sáng #BF4426) —
   dùng brush `Tpa.*` (TpaPalette, đổi sáng / tối lúc chạy); trong Style / Template LUÔN `DynamicResource` (StaticResource làm
   WPF freeze brush dùng chung → đổi theme lỗi). Không viết cứng màu trừ ô xem trước bản vẽ (#1E1E1E).
9. Tab mới: `new PaletteTabRegistration(PaletteTabIds.X, "Tên ngắn", "mô tả 1 dòng", PaletteStage.Y, order, () => view)`;
   ô thanh icon + icon theo mã (`TPArch.UI.Shell.ShellIcons`). Trang tab KHÔNG tự vẽ tiêu đề (khung đã có tên + mô tả).

Phạm vi: tường, cửa, cột, dầm, sàn, móng, cọc, cầu thang, mái, 3D — ở mức **đối tượng kiến trúc**
(đủ cho mặt bằng, mặt cắt, khối lượng). **Không làm**: thép/cốt thép, bố trí thép, tính toán kết cấu.

## Lệnh thường dùng (PowerShell, chạy ở thư mục gốc repo)

```powershell
dotnet test tests/TPArch.Core.Tests                      # test Core — chạy sau MỌI thay đổi ở src/Core
dotnet build TPArch.sln -p:AcadVersion=2025              # build cho AutoCAD 2025 (mặc định)
dotnet build TPArch.sln -p:AcadVersion=2021              # build cho AutoCAD 2021–2024 (net48)
./tools/build.ps1 -AcadVersion all                       # build mọi phiên bản
./tools/start-acad.ps1 -AcadVersion 2025                 # mở AutoCAD và tự NETLOAD bản vừa build
./tools/pack-release.ps1 -Version 0.2.0                  # gói cài cho người dùng (GitHub tự làm khi đẩy tag v*, ADR-0008)
```

Output của mọi project chạy trong AutoCAD: `artifacts/bin/<Debug|Release>/acad<năm>/`.
AutoCAD không gỡ được DLL đã nạp → sau mỗi lần build phải **đóng AutoCAD rồi mở lại**.
Vì vậy: đặt logic vào Core và test bằng xUnit trước, chỉ mở AutoCAD để kiểm tra phần giao diện / bản vẽ.

## Kiến trúc (chi tiết: docs/architecture.md)

| Lớp | Project | Được tham chiếu AutoCAD? |
| --- | --- | --- |
| Core | `src/Core/TPArch.Core` — hình học, khối lượng, đặt tên, lưu dữ liệu | **KHÔNG** |
| Abstractions | `src/Core/TPArch.Core.Abstractions` — ITpaModule, ITpaHost | **KHÔNG** |
| Cad adapter | `src/Cad/TPArch.Cad.AutoCAD` — lớp duy nhất gọi AutoCAD API | Có |
| UI | `src/UI/TPArch.UI` — theme tối, MVVM tự viết | Không (chỉ WPF) |
| Host | `src/Host/TPArch.Plugin` — nạp module, palette, ribbon, TPA_DIAG | Có |
| Modules | `src/Modules/TPArch.Module.*` — mỗi module một DLL | Có |

Host tự tìm `TPArch.Module.*.dll` trong thư mục output → module mới KHÔNG cần sửa Host.

## 10 quy tắc bất biến

1. Core không tham chiếu `Autodesk.*`; mọi hàm Core có unit test.
2. Ghi bản vẽ: dùng `db.Run(tr => ...)` / `doc.RunLocked(tr => ...)` (TPArch.Cad.AutoCAD) — luôn có Commit; entity mới qua `tr.AppendToCurrentSpace(db, entity)`.
3. Ngoài command context (palette, sự kiện) phải khóa document; nút palette/ribbon **chỉ gọi lệnh** `TPA_*` qua `ICommandSender` (`host.Commands`).
4. Không luồng nền nào đụng AutoCAD; không dùng `Autodesk.AutoCAD.Internal`.
5. Chỉ lưu `ObjectId`/handle, không giữ Entity qua transaction. Dữ liệu JSON (DataEnvelope trong XRecord) là nguồn chuẩn; hình vẽ sinh lại từ dữ liệu.
6. Đổi cấu trúc dữ liệu → tăng `schemaVersion` + viết migration + test migration.
7. ViewModel không gọi AutoCAD API; gọi service qua interface.
8. `try/finally` khôi phục biến hệ thống đã đổi; luôn giải phóng đối tượng COM (Excel).
9. Không thêm gói NuGet ngoài danh sách trong `Directory.Packages.props` khi chưa có ADR (`docs/adr`).
10. Mỗi phiên một tính năng: spec (`docs/specs`) → duyệt → code → test xanh → commit. Học được gì mới về AutoCAD API → ghi vào `docs/api-cheatsheet/`.

## Quy ước

- Lệnh AutoCAD: tiền tố `TPA_`, chữ HOA, khai báo hằng trong `<Module>CommandNames.cs`.
- Đơn vị: mm. Góc: radian trong code, độ khi hiển thị.
- Chuỗi hiển thị cho người dùng: tiếng Việt có dấu. Tên biến, class: tiếng Anh.
- Namespace = đường dẫn thư mục. Mỗi lệnh một file trong `Commands/`.
- Sai số hình học: dùng `TPArch.Core.Geometry.Tolerance`, không viết số cứng.

## Tìm kiến thức ở đâu (đọc đúng file, không đọc cả repo)

- Mẫu code AutoCAD API đã kiểm chứng + lỗi hay gặp: `docs/api-cheatsheet/`
- Quyết định kiến trúc và lý do: `docs/adr/`
- Ảnh tab palette gốc cần clone: `docs/reference/sxcad-ui/` (mở bằng Read khi dựng giao diện)
- Giá trị mặc định (vật liệu, loại cửa, layer, cao độ, tỷ lệ): `standards/*.json` — không viết cứng trong code
- Đặc tả từng tính năng: `docs/specs/<module>/`
- Ngữ cảnh riêng module: `src/Modules/<Module>/CLAUDE.md`
- Quy trình lặp lại: skill `new-module`, `new-command` trong `.claude/skills/`
