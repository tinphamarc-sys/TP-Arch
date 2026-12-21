# 21/12 — Claude — Chỉ trần lượt 3 (mặt cắt nhiều điểm, che nét thấy, cung trơn, thư viện trong panel)

**Yêu cầu**: sau PR #148, người dùng duyệt hai demo (`docs/reference/chi-tran/demo-chi-tran-mat-cat.html`, `demo-thu-vien-chi.html`) rồi "oke bắt đầu code".

**Người dùng chốt qua demo** (chi tiết spec `interior/ceiling-molding.md` mục "Lượt 3"):
- C Mặt cắt vẽ nhiều điểm: góc trần → các góc gấp → điểm cuối, Enter xong; mọi điểm khóa cos điểm đầu (B); đầu Cắt / Thấy / Cụt, C đổi đầu đang kéo; góc gấp hiện hình phào,
  mặc định trụ lồi xen kẽ, F lật góc cuối; U lùi; một điểm + Enter = biên dạng đơn; hình tạm cam nét đứt.
- Chỉ che nét thấy cạnh tường phía sau: hình triển khai của tool tự vẽ lại ẩn nét; nét CAD thường bị cắt + nhớ, xóa chỉ → trả, sửa chỉ → trả rồi cắt lại, Ctrl+Z một bước; nét người
  dùng đã tự sửa → giữ + báo.
- Mặt bằng cung trơn (bulge), nét vát chỉ ở góc thật, bán kính biên dạng giữ là cung.
- Panel + thư viện theo demo v2 (304 px): tiêu đề "Chỉ trần CT1 · Cổ điển" + dòng phụ; [Tự do | Phòng] … [Vát | Vuông]; 5 ô gần đây; Cao / Rộng / 🔒 / Cos; ▸ Thư viện (tìm, bộ,
  chip, lưới 5 cột mở đầu "＋ Từ bản vẽ", bấm là dùng, thông tin + Tên / V.liệu sửa được, ☆ ⧉ ⤓ ⟲ 🗑 📁); Nâng cao giữ [Gân | Viền] + Mã NCC + Giá; không menu chuột phải; không màu
  vàng, ô hình xám trung tính, ô đang dùng cam; không cắt chữ.

**Đã làm**:
- Core: `Interior/MoldingRuns.cs` (`MoldingEnds`, `MoldingRun`, `MoldingRunRules` — FromClicks, Build cắt / thấy / nét hạ, Resync sau MOVE / grip, Cover / TrimEnd);
  `CeilingMoldings.cs` (`MoldingKinds.Run`, trường `run`, `Dense` / `Smooth` / `Corners`, CT1 cung thật, `MoldingLibraryRules` bộ / lọc / ★); `MoldingLibraryStore` theo bộ (thư mục
  con, gốc = "Của tôi"); `DeployMoldings.HideBehind` + gộp khoảng thấy, gọi trong `RoomDeployLayout`. Test mới `MoldingRunTests`.
- Cad: `MoldingEntities` — bulge, điểm dày, bản ghi cắt nét "t:" (`MoldingTrim`).
- Module Interior: `MoldingWriter` viết lại (CreateRun, trả / cắt nét khi ghi, Resync, Erased), `MoldingTrims` (cắt Line / đầu polyline đoạn thẳng, bỏ layer khóa / tắt và nét của tool),
  `MoldingRunJig` (F / C / U), `MoldingCommands.Section` vòng vẽ nhiều điểm, toast "Giữ … nét bạn đã tự sửa"; panel `MoldingQuickViewModel` + `MoldingQuickPanel.xaml` +
  `MoldingPanelHost` viết lại theo demo (bỏ ô sửa biên dạng / menu chuột phải; `SavedNew` thay `ShowSave`).

**Kiểm**: Core test 2763 xanh; build 2021 + 2025 xanh; `XamlResourceTests` xanh. CHƯA thử trong AutoCAD: F 2005–2015 (F 1991–1993 bỏ, thay bằng F 2012–2015).

**Lệch demo / giới hạn** (đã báo người dùng): ô Tên không tự lấy focus (giữ phím cho AutoCAD); tiêu đề Thư viện không có số đếm (số ở cạnh chip); chỉ nhiều điểm vẽ trên hình
triển khai của tool không cắt nét của tool (hình tự vẽ lại mới che); chỉ nhiều điểm theo trục X của WCS (mặt cắt xoay trong Model chưa hỗ trợ).

**Để sau**: che nét thấy cho chỉ nhiều điểm trên hình triển khai của tool khi vẽ lại; cắt nét cung / spline; mặt cắt xoay.
