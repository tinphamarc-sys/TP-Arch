# TP-Arch — hướng dẫn cho mọi AI lập trình (Claude, Codex, Gemini, Copilot, Cursor, Jules…)

> File GỐC duy nhất. `CLAUDE.md` và `GEMINI.md` chỉ trỏ về đây — sửa hướng dẫn thì sửa file này.
> Người dùng KHÔNG biết code: giải thích bằng tiếng Việt dễ hiểu, từng bước bấm gì; không bắt người dùng gõ lệnh khi
> có cách bấm trên GitHub. Quy trình của người dùng: `docs/HUONG-DAN-QUY-TRINH.md`.

## BẮT BUỘC mỗi phiên làm việc

Các AI không đọc được cuộc trò chuyện của nhau — **repo là trí nhớ chung duy nhất**.

**Đầu phiên** (trước khi sửa gì):
1. Đọc file này → `docs/HANDOFF.md` (đang làm gì, việc tiếp theo) → phần đầu `docs/plan.md`.
2. Lấy code mới nhất của `main`; làm trên **nhánh mới** tên `<công-cụ>/<việc>` (vd. `codex/g1a-grid-core`).
   Không bao giờ sửa thẳng `main`.
3. **Chức năng / chặng MỚI chưa có spec** (người dùng chốt 07/11, ý `grill-me` của mattpocock/skills): trước khi viết spec, hỏi người dùng TỪNG câu một — mỗi câu
   một lựa chọn thiết kế, kèm phương án đề xuất + lý do, tiếng Việt dễ hiểu (có thể kèm hình phác) — tới khi không còn điểm mơ hồ; ghi các lựa chọn vào spec rồi
   mới code. Sửa nhỏ / sửa lỗi theo ảnh thử thì không hỏi. Dùng từ trong `docs/glossary.md`; người dùng dùng từ mới → thêm vào đó.

**Hai Claude cùng làm** (người dùng chốt 23/12): đọc thêm `docs/HAI-AI.md` — đề xuất → bên kia phản biện → code → soát chéo → gộp vào nhánh `thu-nghiem`. `main` và phát hành vẫn chỉ khi người dùng
nói. AI chạy trên máy người dùng tự thử trong AutoCAD thật bằng `tools/robot/thu-that.ps1` (ADR-0034); chức năng mới viết kèm kịch bản thử.

**Tận dụng cái đã làm trước khi làm mới** (người dùng chốt 28/11: "những gì đã làm trước đó phải tận dụng lại trước khi làm mới… các chức năng của tool phải tận dụng qua lại
chức năng, tài nguyên, thư viện đã làm được từ trước"): chức năng mới / nhánh mới của chức năng cũ (vd. triển khai phòng trên nền đối tác) PHẢI đi qua đúng đường đã có
(cùng bộ dựng hình Core, cùng quy chuẩn mục 29–32, cùng kiểu tường / vật liệu / layer theo bảng ⚙ Tiêu chuẩn, cùng mini panel) — chỉ thêm phần thật sự khác (vd. đọc nét
đối tác thay dữ liệu BIM). Trước khi viết hàm mới: tìm hàm / luật / control đã có (grep tên việc, `docs/api-cheatsheet/`, CLAUDE.md của module); kết quả của nhánh mới phải
GIỐNG nhánh cũ đã được người dùng duyệt (so ảnh / dữ liệu hình cùng loại). Không tự đặt giá trị riêng khi bảng thiết lập đã có (layer, vật liệu, hatch…).

**Trước khi báo xong** (người dùng chốt 07/11, ý từ superpowers — sau khi THU-NHANH phải sửa 3 lần):
1. **Chạy thử thật, đủ trường hợp** rồi mới báo xong: Core → `dotnet test`; script `tools/*.ps1` / `.bat` → chạy bằng `pwsh` trên Linux
   (`dotnet tool install --global PowerShell`) với thư mục giả lập (máy đã clone, tải ZIP lần đầu, lần chạy sau khi lần trước hỏng…; bước build / cài chỉ chạy được
   trên Windows). Phần chỉ kiểm được trong AutoCAD → NÓI RÕ "chưa kiểm", kèm mục F để người dùng thử.
2. **Sửa lỗi = tìm gốc trước**: đọc code liên quan, tái hiện / đo (vd. đo màu điểm ảnh trong ảnh chụp) trước khi sửa, không vá từng triệu chứng. Một lỗi phải sửa
   lần thứ hai → dừng, liệt kê mọi trường hợp còn lại, sửa một lần cho hết. Lưu ý: script cũ trên máy người dùng chạy TRƯỚC khi lấy bản sửa về.

**Cuối phiên** (kể cả khi làm dở):
1. Cập nhật `docs/HANDOFF.md` (trạng thái, việc tiếp theo, chỗ chờ người dùng thử) và bảng chặng trong `docs/plan.md`. Thêm 1–3 dòng NGẮN cho người dùng tool
   vào mục `## Chưa phát hành` của `docs/CHANGELOG.md` — đây là "có gì mới" hiện trong bảng cập nhật trên máy người dùng (ADR-0014). Đã có tag phát hành mới
   mà mục đó chưa đổi thành phiên bản (main khóa, workflow không đẩy được) → đổi tay trong PR.
2. Viết `docs/sessions/<YYYY-MM-DD>-<công-cụ>-<việc>.md` theo `docs/sessions/README.md`.
3. Quyết định kỹ thuật mới → ADR trong `docs/adr/`; người dùng chốt điều gì trong chat → ghi vào spec / plan / ADR
   (không ghi = AI sau không biết).
4. Commit, push nhánh, tạo **pull request** vào `main`; báo người dùng **tên nhánh** (để chạy `THU-NHANH.bat` trên PC:
   lấy nhánh → build → cài vào AutoCAD), link PR + checklist thử trong AutoCAD. Người dùng hiện vibe code trên web
   (claude.ai), không có AI trên PC — mọi thay đổi phải nằm trên GitHub.
   Kiểm tra `release` của PR build đủ 3 bản AutoCAD và tạo gói thử (Artifacts) — xanh mới được merge.
   Tiết kiệm phút GitHub Actions (19/12 — repo riêng tư từng hết phút miễn phí): PR chỉ sửa `docs/` / `*.md` KHÔNG chạy kiểm tra (không có dấu nào là bình thường);
   gộp nhiều sửa vào một lần đẩy, tránh đẩy lặt vặt lên PR (mỗi lần đẩy ≈ 10 phút máy Windows, tính gấp đôi).
5. Không tự phát hành: người dùng tự bấm Actions → release → Run workflow (`docs/HUONG-DAN-QUY-TRINH.md`). Phát hành → tool trên máy người dùng tự báo bản mới
   (ADR-0014, cần secret `RELEASES_TOKEN` — `docs/user-guide/cap-nhat-tu-dong.md`).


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
8. Thanh tab bên trái: chỉ icon, nút ở góc phải đầu khung hiện / ẩn tên tab (28/12). Màu: xám trung tính + nhấn cam đỏ (tối #F2603D, sáng #BF4426) —
   dùng brush `Tpa.*` (TpaPalette, đổi sáng / tối lúc chạy); trong Style / Template LUÔN `DynamicResource` (StaticResource làm
   WPF freeze brush dùng chung → đổi theme lỗi). Không viết cứng màu trừ ô xem trước bản vẽ (#1E1E1E).
9. **Tab công cụ kiểu F** (28/12, ADR-0037, spec `docs/specs/ui/icon-tabs.md`): tab theo thứ tự làm hồ sơ — Dự án · Trục & Cos | Vẽ | Bản vẽ · Ghi chú · Thống kê · Tiêu chuẩn |
   Hồ sơ · Đối tác; nút = icon nét mảnh + chữ ngắn; tab KHÔNG chia mặt bằng / mặt cắt / mặt đứng (đổi bằng M / C / D trong lệnh). **Nút lệnh mới = MỘT dòng trong bảng Core
   `TPArch.Core.Palette.CommandPlacements`** (lệnh, nhóm, tên, chữ ngắn) **+ MỘT icon trong `ToolIcons`** (nét mảnh trên khung 20 × 20, vẽ đúng thứ sẽ có
   trên bản vẽ) — Host tự dựng nút (`TPArch.UI.Shell.CommandBar`), module KHÔNG tự vẽ nút; lệnh không có nút → ghi chỗ của nó vào `Elsewhere` (test
   `CommandPlacementsRepoTests` đỏ khi lệnh thiếu chỗ / hai chỗ / icon thiếu). Phần có danh sách → `ITpaHost.AddPaletteSection` (khối có tên + ▾, nhớ đóng / mở); nút chỉ sáng khi
   có việc → `ITpaHost.AddCommandState`. Tab riêng của module (Dự án, Trục & Cos, Xuất bản…): `new PaletteTabRegistration(PaletteTabIds.X, "Tên ngắn", string.Empty, PaletteStage.Y, order,
   () => view)` — không dòng mô tả; trang tab KHÔNG tự vẽ tiêu đề.
10. **Ký hiệu tool chèn vào bản vẽ = BLOCK CÓ THUỘC TÍNH, đặt riêng ngoài Model** (ADR-0010) — là một phần của nguyên tắc cốt lõi
   "Tương thích đối tác" ngay dưới.
11. **Nhiều hình, ít chữ, nhìn vào là vẽ được ngay** (người dùng chốt 27/10, nhấn lại 24/12: "trực quan, tinh tế, gọn gàng, nhiều hình, icon, ít chữ … thao tác nhanh để vẽ nhanh được ngay"):
   lựa chọn có hình thì hiện bằng HÌNH bấm được (nút, kiểu, mẫu, nội dung), không phải danh sách chữ; kiểu chọn bằng ô hình trên bảng nhỏ lúc đang vẽ, tab chỉ có nút, không có hàng kiểu (người dùng 28/12). Nút nhỏ ưu tiên icon (`Tpa.IconButton` + `Tpa.Icon.*` trong `Dark.xaml`), kèm tối đa
   1–2 chữ khi icon chưa đủ rõ; tooltip 2–5 chữ; mô tả 1 dòng ngắn. Lời nhắc / thông báo dòng lệnh cũng ngắn. KHÔNG chép nguyên văn
   lời người dùng gợi ý vào giao diện — viết lại như chuyên gia UI/UX cho phần mềm kiến trúc chuyên nghiệp (vd. "Gốc", không phải
   "Về mặc định của tool"). Không thêm nút ít tác dụng (đã bỏ "Bỏ thay đổi"). Nhãn / chữ nhắc viết như câu: **hoa chữ cái đầu** ("Bỏ chọn",
   "Sửa kích thước"); chữ nhắc phải tự giải thích, không viết tắt khó hiểu ("gõ số dim", "đổi ô = áp ngay" — người dùng không hiểu, đã bỏ).
   Icon thẳng hàng giữa với chữ cạnh nó (icon vẽ trên lưới 20 × 20 cân giữa, không `Stretch` lệch).
12. **Thao tác chính của tab đặt trên đầu, cạnh tên tab** (vd. icon Lưu) qua `TPArch.UI.Shell.TabHeader.Actions` — không đặt
   thanh nút ở đáy tab. Icon Lưu tô màu nhấn khi có thay đổi chưa lưu, mờ khi không có gì để lưu.
13. **Hộp chọn file mở sẵn đúng thư mục**: thư mục dùng lần trước (nhớ trong %AppData%\TPArch) → thư mục bản vẽ; khi mở file thì
   chọn sẵn file mới nhất. Người dùng không phải đi tìm.
14. **Ngữ cảnh làm việc luôn thấy, không bắt quay lại tab** (chốt 27/10): thông tin ngữ cảnh (vd. đồng bộ dự án, block tầng đang sửa) ở đầu khung palette qua
   `ITpaHost.AddPaletteHeaderItem`. Ô "tầng đang vẽ" + ô thanh trạng thái đã BỎ ở V2 (06/12 — spec free-drawing câu 4 "gán tầng khi cần"); tầng vẫn tự theo khung mặt
   bằng đang xem; lệnh LT / XT đã BỎ ở V4 (06/12).
15. **Không để control mặc định của Windows lạc tông**: thanh cuộn, ô chọn, danh sách… dùng style `Tpa.*` trong `Dark.xaml` (thanh cuộn mảnh tự áp
   cho mọi view merge theme; ComboBox dùng `Tpa.ComboBox`).
16. **Thao tác vẽ nhanh như CAD / Revit** (chốt 27/10, spec `docs/specs/ui/shortcuts.md`) — áp cho MỌI lệnh vẽ / sửa mới:
   - tay phải giữ chuột, phím trong lệnh ở vùng tay trái (Tab, chữ Q–G, Z–V); **Space / Enter = xong, Esc = hủy** (không chặn Space cho việc khác);
     không dùng mũi tên / phím xa làm phím chính;
   - phím một chạm đăng ký qua `KeyHook` + `ToolActions` (gán lại được ở bảng ⌨ Phím tắt) — không viết cứng mã phím;
   - đổi thông số trong lúc vẽ (phím, mini panel) → hình tạm vẽ lại NGAY, không bắt rê chuột;
   - mỗi lệnh mới có nút ribbon → tự có trong bảng Phím tắt (gõ tắt ghi vào acad.pgp);
   - **Tab = gõ số trên dim tạm** (như Revit — chốt 29/10): hình tạm có dim tới đối tượng bên cạnh, Tab mở ô số đè lên dim, Tab trong ô = dim kế; mỗi phím
     MỘT việc, không hai phím làm cùng việc (vẽ tường: F đổi đường vẽ, Tab dim).
17. **Hình tạm khác hẳn nét thật**: nét đứt / màu cam `TransientPreview.TentativeColor` (Core `Dashes`); không dùng màu trùng nét bản vẽ.
18. **Mini panel đứng yên**: mọi mini panel hiện ở chỗ người dùng kéo tới gần nhất (`QuickPanelWindow`, nhớ ui.json); đang hiện thì không tự dời.
19. **Thứ bậc nút**: mỗi nhóm MỘT nút chính `Tpa.Button.Primary` (cam đặc); nút phụ `Tpa.Button` có icon; thao tác nhỏ `Tpa.IconButton`; xóa = icon thùng
   rác. Màu chỉ để phân nút chính / nút xóa. Danh sách kiểu đối tượng ưu tiên **hình** (vd. `WallTypeSwatch` cấu tạo tường) hơn chữ — thứ tự
   mã → hình (khung đủ 4 cạnh) → số; mô tả dài vào chú thích rê chuột. Số người dùng thấy trên dim tạm phải khớp bước kéo (làm tròn theo nách gần).
   Tóm tắt / số tính ra là chữ MỜ (`Tpa.Text.Muted`), không tô màu nhấn. **Bảng giữa màn hình** (mẫu: bảng Tầng & cao độ, 29/10): nhãn thẳng cột + đơn vị,
   ví dụ / giải thích vào chú thích rê chuột (tối đa một dòng nhắc ngắn), thao tác bảng = icon trên thanh công cụ, cột số căn phải, chú giải màu nằm TRONG ô xem
   trước, chân bảng = một dòng nhắc (lỗi thay chỗ) + Hủy + một nút chính.
20. **KHÔNG xung đột với AutoCAD mặc định** (người dùng chốt 27/10 sau lỗi Ctrl+Z phải bấm nhiều lần) — tool chỉ THÊM, không làm hỏng / đổi cách AutoCAD
   vốn chạy:
   - đọc bản vẽ ngoài lệnh (sự kiện, palette, Idle, bộ theo dõi) chỉ bằng `doc.ReadOnly(...)` (OpenCloseTransaction, KHÔNG `LockDocument`, KHÔNG
     `RunLocked`) — khóa + transaction ngoài lệnh tạo bước UNDO rỗng; `RunLocked` chỉ để GHI và chỉ khi thật cần;
   - không chặn phím / chuột ngoài lúc lệnh TP-Arch đang chạy (trừ khi người dùng đang sửa đối tượng của tool); không chặn Space / Enter / Esc / Ctrl+…;
   - đổi biến hệ thống → trả lại trong `finally`; không đè lệnh / gõ tắt AutoCAD mà không cảnh báo;
   - việc chạy nền lúc rảnh phải nhẹ, có giới hạn tần suất, lỗi chỉ ghi log — không làm chậm, không in rác ra dòng lệnh;
   - lệnh tool TỰ gửi ngay sau thao tác người dùng (đồng bộ, cập nhật bảng, áp grip…) → gửi bằng `EditSync.SendFollowUp` (không `SendStringToExecute` trần) để
     Ctrl+Z / Ctrl+Y MỘT lần lùi / làm lại cả thao tác (người dùng chốt 10/11);
   - tính năng mới nào chạy tự động (sự kiện / Idle): thử U, Ctrl+Z, REDO, ESC, Space, Tab, chọn đối tượng, grip ngay sau đó — phải y như không có TP-Arch.
21. **Lệnh sửa đối tượng của tool đi ĐÚNG NHỊP lệnh AutoCAD tương ứng** (người dùng chốt 28/10: "thao tác vẽ tường như đang vẽ nét trong AutoCAD" — người
   quen CAD dùng ngay, không phải học lại; spec `docs/specs/ui/shortcuts.md` mục "Lệnh theo nhịp AutoCAD"):
   - gõ tắt = gõ tắt AutoCAD + `1`: **F1** fillet, **CHA1** chamfer, **TR1** trim, **EX1** extend, **O1** offset, **CO1** copy, **AR1** array, **BR1** break (tách),
     **J1** join (gộp), **X1** explode (tách rời tường gấp khúc) (lệnh sau theo cùng cách: M1 move, MI1 mirror…) — khai báo ở `ShortcutRules.DefaultAliases` (đổi được ở ⌨ Phím tắt; đổi gõ tắt mặc định → tăng `ShortcutSet.CurrentVersion` + migration);
   - **mỗi thao tác là MỘT lệnh riêng, có thiết lập riêng NHỚ LẠI** (người dùng chốt 28/10): mặc định như AutoCAD (FILLET bán kính 0 — vẫn bo được, ra góc vuông);
     muốn đổi thì gõ MỘT chữ trong lệnh như AutoCAD (R bán kính, D khoảng…) → nhập số; lần sau lệnh dùng luôn số đã nhập, KHÔNG hỏi lại mỗi lần. Lưu bằng
     `TPArch.Cad.AutoCAD.Shortcuts.ToolCommandMemory` (Core `CommandMemory`, khóa + mặc định khai ở đó). Không gộp hai lệnh AutoCAD khác nhau vào một lệnh tool;
     biến thể của cùng một thao tác là TÙY CHỌN có nhớ của lệnh đó, không thành lệnh riêng (vd. bo góc đặc = phím T của F1 / CHA1, như Trim mode của FILLET;
     xóa đoạn giữa = phím X của BR1); thao tác trên kết quả cũ như AutoCAD (CHA1 trên góc đã bo → bỏ cung, vát lại);
   - cùng thứ tự hỏi như AutoCAD: chọn đối tượng thứ nhất → thứ hai → làm ngay; từ khóa một chữ, hiện dạng `[R Bán kính/T Bo đặc/M Nhiều góc]` (CHỮ TẮT ĐỨNG ĐẦU — 28/11: menu cạnh con trỏ gửi phần đầu tên mục, "Bán kính (R)" bấm ra "B" sai) do AutoCAD tự ghép (mọi từ khóa sáng, bấm chuột được ở dòng lệnh lẫn menu — không tự viết ngoặc trong lời nhắc); MỌI từ khóa hiện thêm bằng `keywords.AddKey(global, "R", "Bán kính")` (`TPArch.Cad.AutoCAD.PromptKeywords`, Core `KeywordLabels`), không `Keywords.Add(…, "Tên (X)")`;
   - rê chuột lên đối tượng → nét tim / nét đặc trưng của nó SÁNG LÊN (hình tạm cam nét đứt, mục 17) trước khi bấm; chọn xong đối tượng đầu thì xem trước kết quả
     theo con trỏ;
   - đối tượng chưa chạm nhau → tự kéo / cắt như AutoCAD (giữ phần chứa chỗ bấm); một lệnh = một bước UNDO; logic ở Core, có test;
   - mỗi lệnh có **icon trên tab lớn** (người không nhớ / không muốn gõ tắt vẫn bấm được); rê chuột vào icon hiện **"Tên lệnh · gõ tắt"** theo bảng Phím tắt đang dùng
     (`ShortcutRules.Tooltip`; XAML `ToolTip="{Binding Tips[TPA_…]}"`, vd. `WallCommandTips`).

22. **Mọi thiết lập người dùng NHỚ trên máy** (người dùng chốt 02/11): mọi lựa chọn khi dùng tool — bước nhỏ lúc vẽ (đường vẽ, lệch, bước nhảy, cửa lần
   trước…), kiểu đang chọn, ô trên tab / mini panel / bảng giữa màn hình, nhóm thu gọn, chỗ đặt mini panel… — ghi NGAY khi đổi vào **thư mục TP Arch** và đọc lại
   khi mở AutoCAD. **Cách vẽ / nhánh lệnh đang dùng cũng nhớ** (người dùng chốt 21/12: "đang vẽ chỉ mặt cắt thì khi bấm lệnh lại vẫn nhớ là đang vẽ ở chế độ mặt cắt"):
   lệnh có nhiều cách vẽ (từ khóa N / P / C…) → gọi lại lệnh vào THẲNG cách lần trước, lời nhắc đầu của mỗi cách có từ khóa đổi sang cách khác (đổi = nhớ luôn), Enter / Esc ở
   lời nhắc đầu là xong lệnh; tùy chọn trong lúc vẽ (lật, kiểu đầu, phía…) cũng nhớ — mẫu: Chỉ trần `MoldingDrawState.Mode` + `MoldingModeKeys`. KHÔNG có thiết lập "chỉ nhớ trong phiên". Dùng `TPArch.UI.State.ToolState` (Core `UserState`, file `state.json`, khóa
   `<module>.<việc>.<thông số>`), hoặc kho riêng đã có (`ShellPreferences` ui.json, `ToolCommandMemory` commands.json, `ToolShortcuts`, thư viện cá nhân). Cập
   nhật phiên bản KHÔNG được xóa / ghi đè thư mục này; đổi ý nghĩa một khóa → khóa mới (khóa cũ bỏ qua), không làm hỏng thiết lập cũ. Kiểu đối tượng (tường, cửa…)
   vẫn lưu trong bản vẽ — `ToolState` chỉ nhớ lựa chọn của người dùng.
   **Thư mục TP Arch** (người dùng chốt 16/12, ADR-0031, spec `settings/tp-arch-folder.md`): MỌI dữ liệu người dùng (thư viện, mẫu, bộ tiêu chuẩn, thiết lập cá nhân) nằm
   trong một thư mục người dùng chọn ở tab Thiết lập (mặc định `Documents\TP Arch`; copy / Google Drive sang máy khác là mang theo hết). Kho mới lấy đường dẫn qua Core
   `TpaFolder` (`SettingsFile(...)`, `DoorsFolder`, `StandardsFolder`…, nhánh mới → thêm vào `TpaFolderLayout`) — KHÔNG tự ghép `%AppData%` (chỉ còn `root.txt` + bộ nhớ
   đệm riêng máy). ⚙ Tiêu chuẩn là MỘT bộ chung cho mọi bản vẽ (`Tiêu chuẩn\<tên>.json`, không đọc NOD `TPA_SETTINGS`); đổi tiêu chuẩn = ghi bộ chung qua lệnh
   (`TPA_SETTINGS_SAVE` / `ISettingsService.SaveShared`) — KHÔNG đụng bản vẽ; bản vẽ chỉ theo bộ chung khi người dùng bấm **Áp chuẩn** (`TPA_SETTINGS_APPLY`, chốt 17/12).

**Quy chuẩn UI v2** (người dùng chốt 06/11 sau khi xem demo — ADR-0017, chi tiết + checklist BẮT BUỘC đọc: `docs/specs/ui/design-system.md`):

23. **Chỉ dùng token / style `Tpa.*` và control dùng chung** — nền 4 cấp (Background → Surface → SurfaceAlt → Overlay), màu báo Good / Warn / Danger / Info + nền dịu
   `*Soft`, thang chữ / khoảng cách / bo góc, `Tpa.Field.*` / `Tpa.Panel.*` / `Tpa.TypeItem` / `Tpa.ListItem`. Không chép style vào từng file, không màu hex trong view
   (ô xem trước: `Tpa.Preview.*` / `PreviewColors`). Test `XamlResourceTests` chặn key thiếu / hex / brush palette dùng StaticResource.
24. **Mọi việc làm thay đổi bản vẽ có phản hồi trong palette**: thông báo nhỏ `TPArch.UI.Feedback.Toasts` (xong / cảnh báo / lỗi / gợi ý; chuỗi lệnh dùng chung `group`)
   NGOÀI dòng lệnh; lệnh lặp cả bản vẽ có `TPArch.Cad.AutoCAD.Feedback.CadProgress`. Không MessageBox cho việc bình thường, không DoEvents.
25. **Tab / danh sách có thể trống → `EmptyState`** (icon, một câu, nút bắt đầu); thao tác khó đoán → **`HintBar`** một dòng, tắt được, nhớ trên máy (`hints.<id>`).
26. **Bảng giữa màn hình dùng chân bảng chuẩn** `Tpa.Dialog.Footer` (dòng nhắc / lỗi thay chỗ · Hủy `Tpa.Dialog.Cancel` · MỘT `Tpa.Button.Primary`); lỗi theo ô dùng
   `FieldError` (viền đỏ + icon + câu ngắn — không chỉ đổi màu).
27. **Bàn phím có viền chọn** (`Tpa.FocusVisual`, sẵn trong style) cho bảng giữa màn hình; palette / mini panel / thông báo / chip KHÔNG lấy focus (quy tắc 20).
   Lệnh chỉ đổi giao diện / vùng chọn: `NoUndoMarker | NoHistory`.
28. **Chuyển động nhẹ, có ý nghĩa** (`TPArch.UI.Controls.Motion`, 100–150 ms: chuyển tab, thông báo); tắt theo Windows. Mini panel mới chỉ cần `QuickPanelWindow` là tự có
   dòng ngữ cảnh dưới tên tab + chip "Chỉ chọn" khi chọn nhiều loại; mở tab từ code bằng `ITpaHost.ShowPaletteTab`.

**Tự do vẽ + quy chuẩn dim** (người dùng chốt 24/11 — "đưa thành quy chuẩn chung cho việc vibe code tool"; áp cho MỌI tính năng mới và khi sửa tính năng cũ):

29. **Tool KHÔNG khóa, KHÔNG hoàn lại thao tác của người dùng** ("tự do move … không được khóa hoặc tự phục hồi thao tác làm cứng nhắc trong việc vẽ"). Người dùng dời / sửa
   bằng lệnh AutoCAD (MOVE, grip, Properties…) bất cứ đối tượng nào tool vẽ — nét, dim, viền, chữ, thuộc tính trong block, khung bản vẽ — thì tool GIỮ đúng như vậy:
   - vẽ lại (⟳, đồng bộ sau lệnh, đổi tỷ lệ / khổ) không đặt lại chỗ người dùng đã dời: nét sửa tay giữ theo vân tay (TK6 `RemoveLoose`); thuộc tính đã dời giữ độ lệch so
     với ATTDEF (`ToolBlocks.MovedAttributes` → `SetAttributes(…, moved)`, đọc TRƯỚC khi đổi block / Scale); chỉ vẽ lại phần người dùng VỪA chủ động đổi (vd. đổi kiểu
     nét đứt → viền theo kiểu mới);
   - ATTDEF hiện mà người dùng có thể muốn dời: `LockPositionInBlock = false` (kéo grip từng ô được). Dời bản chèn có thuộc tính bằng `TransformBy(Displacement)`, KHÔNG gán
     `Position` (thuộc tính không đi theo);
   - đối tượng "đi theo" đối tượng khác (khung bản vẽ theo hình…) chỉ đổi chỗ khi CHÍNH nó phải đổi cỡ, và giữ độ lệch người dùng đã tạo; người dùng dời cái này không kéo
     cái kia (dời cả mặt bằng → khung đứng yên; dời khung → hình đứng yên) — mẫu: Core `SheetRules.PlaceKeepingUserOffset`;
   - **bố cục bản vẽ do người dùng sắp** ("việc move để sắp xếp bố cục, nội dung bảng vẽ phải được tự do… tool không được phép ràng buộc"): tool chỉ tự xếp lúc TẠO; dời một hình
     không kéo hình khác (dời mặt bằng → mặt cắt đứng yên); người dùng dời NGUYÊN một hình (đa số nét — từ 3/4 — lệch cùng một vectơ so với điểm mốc lúc vẽ; 11/12: đòi MỌI nét thì vài chữ lệch theo font làm cả hình kẹt bản cũ) → tool ghim hình ở chỗ mới và vẽ
     lại nó ở đó (vẫn cập nhật theo mô hình); xoay / phóng / sửa riêng vài nét → giữ như nét sửa tay — mẫu: `DeployTag.Ref`, Core `DeployViewShifts`, `RoomDeploy.ViewOrigin`;
   - **thay đổi người dùng làm trên MỘT đối tượng chỉ ảnh hưởng đối tượng đó** ("khi tôi thay đổi khung tên tôi chọn, tôi không muốn các khung tên khác cũng tự động vẽ lại làm
     lệch khung"): đổi khổ / tỷ lệ một khung → các hình / khung khác giữ nguyên khổ, tỷ lệ, chỗ (`RoomDeploy.KeepOtherSheets`; hình đã vẽ được ghim chỗ). NGOẠI LỆ (người dùng
     chốt 27/11): khung của MỘT bộ triển khai là một hàng — đổi khổ / tỷ lệ một khung → cả hàng xếp lại thẳng đáy, cách đều "Khoảng cách khung", kể cả khung đã dời, hình đi theo
     khung (`SheetsCommands.Arrange`, Core `SheetRules.ArrangeRow`); quét chọn nhiều khung → mini panel nút Sắp xếp (spec room-deploy "Sắp xếp khung tên thẳng hàng");
   - **Tự do tuyệt đối** (người dùng chốt 02/12: "các đối tượng do tool vẽ ra người dùng có thể điều chỉnh tự do tuỳ ý … tool không được chặn, tự động undo"): MOVE / ROTATE / MIRROR / SCALE / COPY / STRETCH / grip /
     BEDIT / xóa — tool NHẬN LẠI đúng đối tượng vừa đổi (hình chuẩn → tự tạo kiểu + tên, hình xô lệch → thông tin tự do, không cần tên); không nhận được → GIỮ nguyên hình / chữ, báo ngắn — không trả về như cũ,
     không xóa bản chép. ⟳ chỉ đụng đối tượng đổi; block người dùng sửa (kể cả thành block động) không bị thay (mẫu: `WallRegionFree`, `WallRenderer.HandEdited` / `KeepDoor`, `ComponentShapes`);
   - không dùng khóa layer / khóa vị trí / tự hoàn tác (UNDO, đặt lại toạ độ trong sự kiện) để "bảo vệ" hình của tool. Chỗ dữ liệu tool lệch hình người dùng sửa → đọc lại
     sửa đó (ADR-0011) hoặc báo, không ghi đè im lặng;
   - mỗi tính năng mới vẽ hình phải có ca thử: MOVE / grip / Properties đối tượng của nó rồi ⟳, đồng bộ sau lệnh, đổi tỷ lệ — phải còn nguyên chỗ người dùng sửa.
30. **Quy chuẩn dim chung cho MỌI dim tool vẽ** (dim tự động 24/10, triển khai phòng 24/11 — chi tiết `docs/specs/project/annotations.md` mục "Dim", `room-deploy.md` câu 8–9 mục B6c):
   dim AutoCAD thật (`RotatedDimension`, kiểu dim mẫu `M-Dim_1.<tỷ lệ>`), **chân đường gióng = 1 khoảng hàng về phía hình** (gốc gióng không nằm trên đường dim: hàng đầu
   chạm viền / mặt ngoài, hàng sau chạm hàng trước); hàng từ trong ra **chi tiết → trục → tổng** (tổng = trục đầu → trục cuối; chỉ 2 trục → bỏ tổng = 2 hàng; không trục →
   mặt ngoài → mặt ngoài); các lớp cách đều theo dimspace (7 mm giấy × tỷ lệ); thứ tự từ tường ra **viền (nếu có) → các hàng dim → bóng trục**, đầu nét trục (chỗ gắn bóng)
   cách hàng dim ngoài cùng **½ dimspace** (24/11); **tường có lớp vữa → dim tới MẶT LỚP VỮA (mặt hoàn thiện), không dim lõi tường** (24/11 — khối dim
   `SectionSolids.FromWallFinished`, mặt bằng phòng `RoomDeployRules.FinishInset`); số dim luôn giữa đoạn
   (`Dimtix`). Dim mới ở chỗ khác (mặt cắt, trích đoạn…) dùng lại luật Core có sẵn (`AnnotationRules`, `RoomDeployRules.DimRows`), không tự đặt luật riêng.
   MẶT CẮT cũng vậy (24/11 — "nâng cấp toàn diện mặt cắt theo các quy chuẩn đã thống nhất"): viền bao PHẦN HÌNH (+ ghi chú lớp) → hàng dim → bóng; dim đứng: chi tiết (sàn ·
   bậu · đầu cửa · trần · dầm · sàn trên) → cos tầng (sàn → sàn trên) → tổng; cos đặt ngoài viền bên phải; ghi chú lớp chữ 2,5 mm giấy, căn trái, NẰM TRÊN gạch ngang, né cửa.
   Mặt cắt (người dùng 24/11, lượt 2): viền = CÙNG nét đứt bao phòng như mặt bằng phòng (cách mặt ngoài tường / sàn "cách tường"), nét ra ngoài viền cắt bỏ; nét lên ĐÚNG layer
   bảng ⚙ Tiêu chuẩn theo cấu kiện (sàn / dầm / cột → layer kết cấu, cửa → layer cửa, viền → A_Border — `DeployLine.Role`); lớp vữa / hoàn thiện / trần KHÔNG hatch; sàn chỉ vẽ
   chỗ mô hình có sàn; tường cắt qua cửa → hở + lanh tô + khung / kính (cửa sổ) hoặc khuôn + cánh (cửa đi), bậu / đầu cửa vào dim chi tiết; có trục cao độ (sàn tầng này + tầng trên);
   trần thạch cao = tấm + nét khung xương 30 + hatch ty treo (ANSI31 xoay 45°); cấu kiện CẮT lên layer cấu kiện, cấu kiện NHÌN THẤY phía sau = nét thấy (25/11).
   Ghi chú vật liệu hoàn thiện trên mặt cắt = Leader (đầu chấm, layer ký hiệu) + chữ một dòng (layer chữ) như ký hiệu trích đoạn, chữ RA NGOÀI viền theo phía gần điểm chỉ (trái ngoài dim đứng, phải ngoài cos), đầu ngoài thẳng cột; người dùng dời tự do,
   tool giữ điểm bắt (đầu chấm theo cấu kiện) nhưng không kéo chữ về (25/11, spec room-deploy câu 17). Leader như ký hiệu trích đoạn: chữ NẰM TRÊN vai, trần / sàn móc vuông góc,
   tường thấy móc thẳng. **Dim ĐỦ 4 PHÍA** cho mặt bằng phòng lẫn mặt cắt (25/11); hàng chi tiết trong cùng dim MỌI mép tường gấp khúc, nét thấy, cửa — mỗi thứ ở phía GẦN nó hơn (cao cửa trái / phải theo phía cửa, ô gần trần lên hàng trên — 04/12); ô cửa của mô hình = ô HOÀN THIỆN (vữa bọc nằm ngoài, dim bậu / cao cửa = số của cửa);
   thứ tự nét chồng: vữa → gạch → bê tông (vẽ sau nằm trên); tường không có dầm bên trên vẽ tới đáy sàn (chỉ hình cắt); tường thấy không vẽ lanh tô nét đứt (spec câu 18). Không ghi cos trần, không dim đáy dầm; má ô cửa sau mặt cắt = nét thấy (spec câu 20). Nét cửa trên mặt cắt = POLYLINE liền mạch (ô cửa / khung kín, cánh mở gãy một lần — 28/11:
   "các nét cửa yêu cầu là pline liền mạch / kín"), không vẽ bậu cửa sổ; nét thấy của tường chỉ ở mép THẤY được (mặt nhìn thấy hai bên mép khác chiều sâu — `RoomDeployRules.SeenEdge`); theo quy luật hình chiếu (04/12): cột / dầm sau tường bị tường che (`SectionCutter.Build(occluders:)`), nét thấy dừng ở đáy trần (trần che; không trần → đáy sàn trên); khối cắt che mọi thứ phía sau + lớp sàn / trần dừng ở mặt tường cắt, nét khuất mặc định bỏ, bật nét đứt ở panel viền (`HideBehindCuts`); nét thẳng hàng cùng cấu kiện gộp một nét. **Mỗi khối cắt (tường, sàn, dầm, cột,
   lanh tô, lớp sàn, lớp trần, vữa) = MỘT polyline kín** (28/11: "đối tượng vẽ ra phải là polyline kín, chứ không phải các nét rời"; `AddRect` / `AddShape`, cạnh đo được giữ khóa
   đo từng cạnh), xếp vữa → gạch → bê tông (`OrderSectionLines`). **KHÔNG tạo nét trùng nhau** (28/11: "nghiêm cấm tool tạo ra các nét trùng nhau"): nét rời trùng nét khác / nằm
   trên cạnh polyline bằng hoặc đậm hơn → bỏ (`RoomDeployRules.RemoveDuplicateLines`, gọi cuối mọi hình triển khai); một chỗ trên tường một ô cửa; hai polyline kín kề nhau dùng
   chung cạnh là đúng.

31. **Ký hiệu đồng bộ giữa các bản vẽ** (người dùng chốt 24/11: "kí hiệu giữa các bảng vẽ trước mắt phải được đồng bộ giống nhau trước, rồi nâng cao thì click vào kí hiệu để
   chọn kiểu / thiết lập riêng"): cùng một loại ký hiệu / tên / tag (hướng nhìn, tag phòng, bóng trục, cos, tên hình…) hiện ở bản vẽ nào cũng là CÙNG block (hoặc cùng bố cục +
   thuộc tính + chữ) với bản gốc trên mặt bằng, chỉ cỡ theo tỷ lệ bản vẽ (block mm giấy × tỷ lệ). Không vẽ ký hiệu riêng cho từng loại bản vẽ. Mẫu: hướng nhìn mặt bằng phòng
   = `DeployMarkupRules.ElevationSymbol` / ký hiệu tự vẽ của bộ; tag phòng = bố cục `InteriorObjects.TagLayout` + `RoomRules.TagLines`.
   **Cùng CHỨC NĂNG, đồng bộ hai chiều** (người dùng chốt 24/11: "các kí hiệu, hay bất cứ thứ gì phải có chức năng đồng bộ nhau"; thay phần nút gạt bằng quy tắc 23/12 dưới đây):
   ký hiệu ở bản vẽ nào cũng có CÙNG mini panel / phím (Tab…) / đọc ngược sửa tay như bản gốc (cùng thẻ nguồn — phân biệt bằng thẻ hình). Dời chỗ vẫn tự do từng bản vẽ (mục 29).
   **SỬA CHỈ ĐỔI MÓN ĐANG CHỌN, LAN BẰNG NÚT** (người dùng chốt 23/12: "rất dễ khiến người dùng mất kiểm soát, tool dễ thay đổi đối tượng khác khi vô tình bị dính đồng bộ" → "có bỏ
   nút gạt"; ADR-0033): KHÔNG có nút gạt Đồng bộ | Riêng. Đổi kiểu / chữ / số / tỷ lệ trên mini panel → chỉ đối tượng đang chọn; sau đó panel hiện nút **"Áp cho N … khác"** (rê chuột → các
   món sẽ đổi hiện khung vàng mảnh; bấm = một bước UNDO; đổi đúng thông số vừa sửa, giữ thông số khác của từng món; không còn món nào khác thì ẩn). Đối tượng chưa ai sửa vẫn tự theo MÔ HÌNH
   (tên phòng, cos tầng, tường, cửa…); món đã sửa có ↺ để theo lại. Dùng chung: UI `QuickPanel.SpreadOffer` + `SpreadButton`, module Dự án `Services/SpreadControl<T>` — loại đối tượng mới
   làm đủ ngay từ đầu, không tự vẽ nút riêng. CHƯA đổi (chờ người dùng chốt): nút gạt của panel **Cửa** (kiểu cửa), **Lưới trục**, và Cùng phía | Riêng của bóng / ký hiệu hai đầu trục. Ký hiệu cao độ (25/11, spec room-deploy câu 22): mẫu tool tam giác (mặt cắt) / tròn chia 4 (mặt bằng), thuộc tính COS + TEN, mini panel
   mẫu · số cos · tên · phía — C1 mặt cắt phòng xong; 07/12 trục cos + mặt cắt / mặt đứng công trình dùng chung block và một mẫu CHUNG, nút lan ở panel nào cũng đổi mọi nơi (`LevelMarkSharing`); còn C2 phần Ghi cos mặt bằng.

**Chỉnh trực quan bằng mini panel** (người dùng chốt 25/11: "tôi muốn tool phát triển theo hướng vẽ và chỉnh sửa nhanh tiện nhất cho người dùng, tiết kiệm thao tác bằng
cách có thể điều chỉnh, thiết lập thông số… trực quan tất cả các đối tượng tool vẽ ra bằng minitab" — AI trước hay để "sau" phần này):

32. **MỌI đối tượng tool vẽ ra đều có mini panel**: bấm chọn đối tượng (không có lệnh đang chạy) → `QuickPanelWindow` đúng loại hiện ngay với thông số hay sửa — ẩn / hiện
   từng phần (tên, diện tích, cos…), mẫu / kiểu, tỷ lệ riêng, chữ, nút "Áp cho N … khác" (mục 31). Đổi ô = áp ngay lên bản vẽ, không bắt mở palette, bảng giữa màn hình hay gõ lệnh.
   - Tính năng mới vẽ loại đối tượng nào thì làm mini panel cho loại đó TRONG CÙNG lượt (không để "chặng sau"); phần nào chưa kịp → ghi rõ vào `docs/plan.md` + HANDOFF.
   - **Hai lớp** (V3, người dùng chốt 06/12): lớp ngoài = ô hay đổi (kiểu ⚙, số đo chính, nút "Áp cho N … khác", Lật / Xóa); ô ít đổi vào `TPArch.UI.QuickPanel.PanelMore`
     ("▸ Nâng cao", nhớ đóng / mở). Panel lúc VẼ và lúc CHỌN cùng bố cục — bảng lớn mở lúc vẽ qua `TPArch.Cad.AutoCAD.CommandResume` (đóng bảng là vẽ tiếp). Lệnh sửa theo
     nhịp AutoCAD (mục 21) chỉ ở hàng Sửa của tab Vẽ, KHÔNG lặp lại trong panel; kiểu / bảng của một loại đối tượng chỉ ở panel của nó (không nút trên tab — ngoại lệ người dùng chốt 14/12: nút **Mã cửa** cạnh Đặt cửa, spec door-codes).
   - Hình chép của mô hình (mặt bằng / mặt cắt triển khai, trích đoạn) cũng vậy: bấm cấu kiện trên hình (tường, sàn, dầm, cửa, lanh tô…) → mini panel của cấu kiện, sửa
     thẳng MÔ HÌNH, mọi hình cập nhật (dữ liệu là nguồn chuẩn — quy tắc bất biến 5).
   - Ký hiệu điều khiển hình (đường cắt, hướng nhìn, viền trích đoạn…) là "tay cầm" của hình: dời / sửa ký hiệu → hình đi theo (vd. dời ký hiệu cắt → mặt cắt cắt lại
     đúng chỗ mới), không chỉ là chữ vẽ đè.
   - Thiết lập trên mini panel nhớ theo mục 22; mini panel không lấy focus của AutoCAD (mục 27), Esc / bấm ra ngoài là đóng — Esc trong BẢN VẼ cũng đóng, kể cả panel đang
     giữ sau khi sửa (Host `PanelEscWatcher` chỉ NGHE phím, không chặn; 28/11: "điều chỉnh đối tượng xong, esc không thoát").
   - **KHÔNG làm sáng đối tượng được chọn** (người dùng 30/11, thay quy định 28/11: "khi chọn vào các đối tượng do tool vẽ có nét đứt mờ màu cam làm cho tool bị lag,
     nên tôi muốn bỏ đi hết ở toàn bộ tool"): KHÔNG vẽ nét đứt cam / khung sáng quanh vùng chọn hay thứ đang sửa bằng mini panel. `SelectionGlow.Enabled = false` (Focus /
     Refresh không làm gì), Host không khởi động `PanelGlowWatcher`. Tính năng mới KHÔNG thêm lại kiểu sáng nổi này; hình tạm trong lúc vẽ (xem trước, dò) vẫn giữ nhẹ nhất (nét
     chính hoặc khung bao, không bung block, có trần số nét). NGOẠI LỆ DUY NHẤT (người dùng chốt 01/12): tường đang chọn hiện TIM nét đứt cam mảnh (`WallAxisGlow`) — nét tim
     thật nằm trên layer tắt sẵn `A_Wall_Center` và là đối tượng KHÔNG HIỂN THỊ (02/12: bật layer cũng không hiện — ADR-0021 bổ sung 02/12).

**Tốc độ là yêu cầu bắt buộc** (người dùng chốt 30/11: "phải tối ưu hóa được việc vẽ của tool … chỉ thay đổi những chỗ nào mới vẽ lại, còn lại không thay đổi thì đừng vẽ
lại hết … có thể ẩn các hiển thị, hoặc động tác thừa đi miễn sao tool xử lí nhanh nhất, không có hiện tượng giật lag"). Áp cho MỌI tính năng mới và khi sửa tính năng cũ:

33. **Vẽ / cập nhật nhanh nhất có thể, không giật lag:**
   - **Chỉ vẽ lại chỗ đổi**: đối tượng không đổi và chưa bị sửa tay thì GIỮ NGUYÊN — không xóa, không tạo lại, không mở ghi (mẫu: `TPArch.Module.Project` `Services/DeployReuse`
     + Core `DeployItemSignature`). Hình mới sinh theo dữ liệu đi qua đường này hoặc làm tương tự;
   - **sự kiện AutoCAD chỉ GHI NHỚ** (ObjectAppended / Modified / Erased, PointMonitor, grip…): lưu mã đối tượng / layer rồi thôi — KHÔNG mở transaction, KHÔNG đọc thiết lập /
     dữ liệu, KHÔNG duyệt bản vẽ; xử lý MỘT lần khi lệnh xong. Sự kiện chạy cho mọi đối tượng, kể cả lúc người dùng dán hàng nghìn nét;
   - dữ liệu (thiết lập, tường, phòng…) đọc một lần cho cả lệnh, không đọc trong vòng lặp từng đối tượng;
   - chọn / xem không bao giờ vẽ lại; việc không cần ngay thì chờ người dùng bấm cập nhật; được bỏ hiển thị phụ, thao tác thừa để đổi lấy tốc độ;
   - **đo trước khi báo xong**: ghi thời gian từng bước vào log (`Services/RedrawTimer`), đo CẢ LỆNH kể cả bước ghi giao dịch (commit) chứ không chỉ phần code của mình;
     mục tiêu một lần cập nhật dưới 1 giây trên bản vẽ thử — vượt thì tìm nguyên nhân trước khi giao.

**Vẽ tự do, vẽ nhanh** (người dùng chốt 05–06/12: "tool không được phép ràng buộc bất cứ thao tác nào của người dùng, tool chỉ là công cụ để vẽ … kiểu vẽ trước, định nghĩa sau,
nếu không định nghĩa thì vẫn vẽ tiếp được"; ADR-0025, spec `docs/specs/ui/free-drawing.md` — chặng V). Áp cho MỌI tính năng mới và khi sửa tính năng cũ:

34. **Vẽ trước, định nghĩa sau — mỗi chức năng một chỗ:**
   - mọi nút vẽ / triển khai chạy được trên bản vẽ TRỐNG (không tầng, lưới, kiểu, khung bản vẽ) và trên đối tượng CHƯA chuẩn tool (nét CAD, block, xref): thiếu thông tin
     → mặc định / số lần trước + gõ tay trong lệnh; KHÔNG BAO GIỜ "phải tạo … trước", từ chối hay tự hoàn tác. Vẽ ra được (dù thiếu thông số) là được; chuẩn hóa là tùy chọn;
   - tầng, cos, lưới, thông tin dự án chỉ là GỢI Ý: đối tượng chỉ theo khi người dùng cho nó theo trên mini panel của nó (vd. "Theo bảng" của trục cos — mục 31); đối tượng mới không tự gắn tầng (gán khi
     cần — lúc quét mặt bằng để triển khai, hoặc trên mini panel);
   - **tab = nút TẠO** (icon nhỏ, không đoạn mô tả, không lăn chuột); **mini panel = mọi chỉnh SỬA** (lớp ngoài: ô dùng liên tục; ▸: chuyên sâu; nhớ lần trước); **dòng lệnh =
     tùy chọn khi vẽ**, dạng `[Lưới/Nét/Cao]` — 1–2 chữ, chữ cái đầu là phím. Một chức năng KHÔNG có ở hai nơi (bảng lệnh → chỗ bấm có test chặn); thứ không giúp vẽ nhanh
     (vd. Quy trình) thì không làm;
   - đặt nút mới đúng tab, đúng nhóm theo mục 9 (spec `icon-tabs.md` mục 1): công cụ của cùng một loại đối tượng nằm cạnh nhau, nút lấy từ nét / block có sẵn vào nhóm Chuẩn hóa;
   - dời / gọn giao diện KHÔNG đổi logic lệnh, lệnh `TPA_*` giữ tên; dùng lại thuật toán đã có (triển khai phòng, mặt cắt, chuẩn hóa xref…), không viết lại.

35. **Tool cho nhiều người, nhiều công ty — hồ sơ mẫu chỉ để tham khảo** (người dùng chốt 24/12, sau khi gửi hồ sơ thật: "các hồ sơ trên chỉ là tham khảo … có đủ mọi công cụ để tạo ra các
   bản vẽ trên nhanh nhất, tiện nhất, linh hoạt nhất … chứ không phải coppy y chang vậy, công cụ giúp nhiều người, nhiều công ty, khác nhau sử dụng để vẽ nhanh mọi thứ"):
   - mỗi NỘI DUNG trên bản vẽ (tường, thang, gạch, ghi chú, ký hiệu, bảng, khung…) có một công cụ nhanh, dùng riêng được ở bản vẽ bất kỳ, kể cả chỉ có nét CAD. Công cụ ra cả bộ (bộ tờ, cả
     căn…) chỉ là lối tắt ghép các công cụ đó, không phải đường duy nhất;
   - không viết cứng cách trình bày của một công ty (khung tên, kiểu số hiệu, tên + thành phần loại tờ, ký hiệu, bảng): tool kèm mẫu gốc trung tính, người dùng lấy mẫu từ bản vẽ của mình rồi lưu;
   - hồ sơ người dùng gửi dùng để KIỂM ĐỘ PHỦ (thứ gì trên đó cũng vẽ nhanh được bằng tool, trình bày theo ý người dùng), không dựng lại y như hồ sơ. Bảng nội dung × công cụ:
     `docs/de-xuat/2026-12-24-ho-so-mau.md`.

36. **Vẽ được ở MỌI hình của bản vẽ** (người dùng chốt 24/12: "mọi công cụ đều có thể giúp người dùng tạo nhanh các cấu kiện nhanh một cách tự do ở mọi diện của bảng vẽ, mặt bằng, cắt, đứng … ví dụ
   có thể vẽ dầm, sàn … tự do ở mặt cắt chẳng hạn"): công cụ vẽ cấu kiện / đồ / hoàn thiện có đủ ba cách vẽ mặt bằng · mặt cắt · mặt đứng, chạy được trên bản vẽ trống, nhớ cách vẽ lần trước (mục
   22). Công cụ mới làm đủ ba mặt ngay từ đầu (mẫu: Chỉ trần, Len tường, Đặt đồ); công cụ cũ thiếu mặt nào thì bổ sung. Đổi hình = từ khóa M / C / D ở lời nhắc đầu của lệnh vẽ, không có nút trên tab (người dùng 28/12, Core `DrawViews`); sàn,
   dầm, tường, cột trên mặt cắt: spec `ui/draw-any-view.md` — món mới dùng lại `SectionScene` / `SectionSteering` / `SectionSync`.
37. **Thử "tự do" là điều kiện giao hàng** (người dùng chốt 24/12: "phải cho người dùng thao tác sau đó với các đối tượng 1 cách tự do ở mọi phương thức … tool không được ngăn cản, hoặc undo, hay
   chặn"): mỗi loại đối tượng tool vẽ, cũ lẫn mới, phải qua kịch bản robot MOVE · COPY · ROTATE · MIRROR · SCALE · STRETCH · grip · ERASE / OOPS / U · đổi màu, layer · EXPLODE · cắt dán — kết quả
   ngay sau lệnh và sau khi tool chạy xong phải như nhau (mục 29). Lệch là lỗi phải sửa trước khi giao.

## Nguyên tắc cốt lõi: tương thích đối tác (người dùng chốt 25/10 — ADR-0011, spec `docs/specs/interop/README.md`)

Đối tác KHÔNG cài TP-Arch dùng AutoCAD thường vẫn quản lý, chỉnh được dễ dàng MỌI thứ tool tạo ra. Người có TP-Arch nhận lại file thì
tool đọc lại thay đổi, chuẩn hóa về BIM, liệt kê ở tab Thay đổi, rồi vẽ tiếp. Mọi tính năng mới / sửa phải theo:

1. Chỉ dùng đối tượng AutoCAD chuẩn (block, thuộc tính, block động, polyline, hatch, dim, MText, Table) — không custom object / proxy.
2. Mỗi đối tượng BIM = MỘT block reference cấp ngoài cùng trong Model, block CÓ TÊN dễ đọc (không `*U` cho thứ đối tác cần sửa).
   Thông tin chia 4 lớp:
   - thuộc tính hiện (chữ trên bản vẽ);
   - thuộc tính ẩn (thông số BIM đối tác hay sửa: MA_KIEU, RONG, CAO…);
   - tham số động (đồ thư viện: rộng cửa, hướng mở, lật…);
   - JSON trong XRecord (id, quan hệ, lịch sử) + dấu vân tay lúc tool ghi.
3. Mỗi thông số BIM khai báo một chỗ trên bản vẽ (bảng ánh xạ `ParamMap`); đọc / ghi hai chiều qua bảng đó.
4. KHÔNG ghi đè im lặng sửa của đối tác. Người dùng chọn file đối tác gửi lại → tool so 3 chiều (gốc / đối tác / file đang mở) →
   bảng thay đổi: áp từng mục / áp hết. Xung đột → cảnh báo, không áp. Mỗi mục một giao dịch, lỗi thì hoàn tác; không bao giờ để file
   hoặc đối tượng mất thông tin BIM.
5. Tên block, layer, thuộc tính: chữ không dấu theo ⚙ Tiêu chuẩn; lời nhắc thuộc tính tiếng Việt có dấu. Tên block tool mang MÃ DỰ ÁN thay "TPA" (27/11, ADR-0023):
   code viết tên gốc `TPA_<loại>_…`, tạo / tìm / nhận block chỉ qua `ToolBlocks.Create` / `Real` / `Find` / `Is` (loại mới → thêm vào `ToolBlockNames.Kinds`).
6. Thư viện = DWG block (block động vẽ bằng Block Editor — .NET API không tạo được tham số động) + file ánh xạ thông số.
7. Mọi đối tượng đang có được nâng cấp theo chuẩn này ngay (chặng I1 → I8, trước G1b). Mỗi đối tượng tool vẽ phải được **đóng vân tay**
   (`TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp`).

Đang chuyển (chặng I trong `docs/plan.md`). Tag tường / cửa, cửa / cửa sổ (I3), tường (I4), cột / dầm / sàn (I5), phòng / nội thất (I6), ký hiệu cos / tên bản vẽ / khung tên (I7a), đường cắt / khung mặt cắt / trích đoạn (I7b), lưới trục (I7c; I9 — block lưới là neo, ADR-0012; từ 27/11 mỗi trục là MỘT Polyline mang dữ liệu, ADR-0024), bảng thống kê / danh mục (I7d — AutoCAD Table, `TPArch.Cad.AutoCAD.Interop.ToolTables`), cửa block động (I8a — bảng ánh xạ `DoorBlockMap`, `TPArch.Cad.AutoCAD.Interop.DynamicBlocks`), nhận nuôi block thư viện / nét tim tường (I8b — `TPArch.Cad.AutoCAD.Interop.Adopters`, lệnh `TPA_ADOPT`), đồ nội thất / ký hiệu cos block động (I8c — vẽ lại KHÔNG được gán lại định nghĩa gốc của block động: mất tham số) ký hiệu mặt cắt block động công ty (I8d — `SectionCutBlockMap`, lệnh `TPA_SECTION_SYMBOL`) đã theo chuẩn. Phần chung block có tên + thuộc tính:
`TPArch.Cad.AutoCAD.Interop.ToolBlocks`. Đồng bộ sau khi sửa bằng lệnh
AutoCAD: đăng ký với `TPArch.Cad.AutoCAD.Interop.EditSync`; bộ áp file đối tác: `PartnerAppliers.Register`. Khi sửa một loại đối tượng, đọc
spec interop trước.

Phạm vi: tường, cửa, cột, dầm, sàn, móng, cọc, cầu thang, mái, 3D — ở mức **đối tượng kiến trúc**
(đủ cho mặt bằng, mặt cắt, khối lượng). **Không làm**: thép/cốt thép, bố trí thép, tính toán kết cấu.

## Lệnh thường dùng (PowerShell, chạy ở thư mục gốc repo)

```powershell
dotnet test tests/TPArch.Core.Tests                      # test Core — chạy sau MỌI thay đổi ở src/Core
dotnet build TPArch.sln -p:AcadVersion=2025              # build cho AutoCAD 2025 (mặc định)
dotnet build TPArch.sln -p:AcadVersion=2021              # build cho AutoCAD 2021–2024 (net48)
./tools/build.ps1 -AcadVersion all                       # build mọi phiên bản
./tools/start-acad.ps1 -AcadVersion 2025                 # mở AutoCAD và tự NETLOAD bản vừa build (máy chưa cài gói)
./tools/thu-song-song.ps1                                # = THU-SONG-SONG.bat: AutoCAD thử riêng nạp bản vừa build, AutoCAD đang làm việc giữ nguyên (ADR-0019)
./tools/thu-song-song.ps1 -SkipTest -Script thu.scr      # AI thử tự động: script AutoCAD chạy lệnh + ghi kết quả ra file (LISP), không lưu file thử
./tools/pack-release.ps1 -Version 0.2.0                  # gói cài cho người dùng (GitHub tự làm khi đẩy tag v*, ADR-0008)
```

Output của mọi project chạy trong AutoCAD: `artifacts/bin/<Debug|Release>/acad<năm>/`.
AutoCAD không gỡ được DLL đã nạp → sau mỗi lần build phải **đóng AutoCAD rồi mở lại** (hoặc `THU-SONG-SONG.bat`: chỉ đóng / mở AutoCAD thử).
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
5. Chỉ lưu `ObjectId`/handle, không giữ Entity qua transaction. Dữ liệu JSON (DataEnvelope trong XRecord) là nguồn chuẩn; hình vẽ sinh lại từ dữ liệu
   — nhưng phải QUÉT thay đổi của đối tác trước khi sinh lại (ADR-0011; tới khi có bộ quét I1 thì giữ cách cũ).
6. Đổi cấu trúc dữ liệu → tăng `schemaVersion` + viết migration + test migration.
7. ViewModel không gọi AutoCAD API; gọi service qua interface.
8. `try/finally` khôi phục biến hệ thống đã đổi; luôn giải phóng đối tượng COM (Excel).
9. Không thêm gói NuGet ngoài danh sách trong `Directory.Packages.props` khi chưa có ADR (`docs/adr`).
10. Mỗi phiên một tính năng: spec (`docs/specs`) → duyệt → code → test xanh → commit → pull request. Học được gì mới về AutoCAD API → ghi vào `docs/api-cheatsheet/`.

## Quy ước

- Lệnh AutoCAD: tiền tố `TPA_`, chữ HOA, khai báo hằng trong `<Module>CommandNames.cs`.
- Đơn vị: mm. Góc: radian trong code, độ khi hiển thị.
- Chuỗi hiển thị cho người dùng: tiếng Việt có dấu. Tên biến, class: tiếng Anh.
- Namespace = đường dẫn thư mục. Mỗi lệnh một file trong `Commands/`.
- Sai số hình học: dùng `TPArch.Core.Geometry.Tolerance`, không viết số cứng.

## Tìm kiến thức ở đâu (đọc đúng file, không đọc cả repo)

- Trạng thái hiện tại + việc tiếp theo: `docs/HANDOFF.md`; lịch sử các phiên: `docs/sessions/`
- Thuật ngữ (người dùng nói ↔ tên trong code ↔ spec): `docs/glossary.md`
- Quy tắc chi tiết theo loại file (đọc trước khi sửa): `.claude/rules/cad-api.md` (src/Cad, Host, Modules),
  `core-purity.md` (Core, tests), `data-schema.md` (Domain, Persistence), `wpf-mvvm.md` (XAML, ViewModels, UI)
- Quy chuẩn giao diện (token, control dùng chung, phản hồi, checklist): `docs/specs/ui/design-system.md` (ADR-0017)

- Mẫu code AutoCAD API đã kiểm chứng + lỗi hay gặp: `docs/api-cheatsheet/`
- Quyết định kiến trúc và lý do: `docs/adr/`
- Ảnh tab palette gốc cần clone: `docs/reference/sxcad-ui/` (mở bằng Read khi dựng giao diện)
- Giá trị mặc định (vật liệu, loại cửa, layer, cao độ, tỷ lệ): `standards/*.json` — không viết cứng trong code
- Đặc tả từng tính năng: `docs/specs/<module>/`
- Ngữ cảnh riêng module (đọc trước khi sửa module đó): `src/Modules/<Module>/CLAUDE.md`
- Quy trình tạo module / thêm lệnh (làm đúng các bước): `.claude/skills/new-module/SKILL.md`,
  `.claude/skills/new-command/SKILL.md`
- Phát hành, cài đặt: ADR-0008, `tools/pack-release.ps1`, `.github/workflows/release.yml`, `deploy/installer/`;
  thử nhánh trên PC: `THU-NHANH.bat` → `tools/thu-nhanh.ps1` → `tools/dev-install.ps1` của nhánh đó
