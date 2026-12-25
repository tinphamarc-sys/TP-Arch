# Thao tác vẽ nhanh: phím tắt, phím trong lệnh, hình tạm, mini panel (27/10)

Người dùng gửi ảnh tab Tường + đặt cửa (27/10):
- thao tác dùng liên tục nên gán được phím tắt như lệnh tắt AutoCAD;
- kiểu tường nhiều chữ, khó phân biệt — nên có hình cấu tạo;
- nút chính / phụ phải phân rõ bằng màu;
- nét ảo khi vẽ phải khác nét thật;
- phím phải trong tầm tay như CAD / Revit: Space kết thúc; Enter và mũi tên quá xa;
- Tab đổi đường vẽ mà nét ảo không nhảy;
- mini panel nhảy lung tung;
- bước kéo cửa không khớp số trên dim;
- Tab khi đặt cửa = gõ khoảng cách ngay trên dim cạnh nách.

Người dùng yêu cầu chuẩn hóa như chuyên gia và lưu thành quy tắc chung (AGENTS.md "Nguyên tắc giao diện" mục 16–19).

## 1. Hai tầng phím tắt (bảng ⌨ Phím tắt ở đầu palette, lệnh `TPA_SHORTCUTS`)

- **Gõ tắt lệnh** — như AutoCAD:
  - mỗi lệnh có nút ribbon gán được 1–8 chữ / số;
  - mặc định:

    | Gõ tắt | Lệnh | Gõ tắt | Lệnh |
    | --- | --- | --- | --- |
    | TT | vẽ tường | DM | dầm |
    | CC | cửa | SN | sàn |
    | BR1 | tách tường (BREAK) | PG | phòng |
    | J1 | gộp tường (JOIN) | VT | vẽ trục |
    | X1 | tách rời tường (EXPLODE) | | |
    | F1 | bo tường (FILLET) | | |
    | CHA1 | vát tường (CHAMFER) | TR1 | cắt tường (TRIM) |
    | EX1 | kéo dài tường (EXTEND) | O1 | offset tường (OFFSET) |
    | CO1 | chép tường (COPY) | AR1 | mảng tường (ARRAY) |
    | CT | cột | LT / XT | lên / xuống tầng |

  - Ghi vào **acad.pgp** trong một khối riêng có đánh dấu, ở CUỐI file (gõ tắt cuối file thắng), rồi nạp lại (`RE-INIT` 16).
  - Phần của AutoCAD giữ nguyên từng byte (đọc / ghi Latin-1); khối TP-Arch chỉ chữ không dấu.
  - Trùng gõ tắt sẵn của AutoCAD → cảnh báo vàng "đè lệnh …", vẫn lưu được.
  - Trùng nhau / sai dạng → lỗi đỏ, không lưu.
  - Máy mới / vừa nạp hồ sơ dự án (shortcuts.json nằm trong %AppData%\TPArch nên đi theo `.tpaproj`) → lúc khởi động tự ghi lại khối.
- **Phím một chạm trong lệnh**:
  - phím bị chặn trước AutoCAD (`KeyHook`), không cần Enter;
  - mặc định ở vùng tay trái trên bàn phím (tay phải giữ chuột — như vẽ CAD):

    | Thao tác | Phím mặc định | Dùng ở |
    | --- | --- | --- |
    | Đổi mép canh (mép trái → tim → mép phải; sàn: mặt trên ↔ đáy; cửa trên mặt cắt: sát mặt trái → giữa → sát mặt phải tường) | F | tường, cấu kiện trên mặt cắt |
    | Lật bản lề | F | cửa |
    | Mở vào / ra; trên mặt cắt: đổi phía mở; trên mặt đứng: lật | V | cửa |
    | Gõ số trên dim tạm | Tab | tường, cửa, đồ, cấu kiện trên mặt cắt |
    | Xoay 90° / đổi cạnh / dầm cắt ngang ↔ nhìn dọc | R | cửa đứng riêng, đồ, cột, dầm trên mặt cắt |
    | Hút giữa | G | cửa |
    | Thông số riêng | T | cửa |

  - Mũi tên vẫn dùng được cho cửa (thói quen cũ).
  - **Space / Enter = xong, Esc = hủy — không gán được** (giống mọi lệnh CAD).
  - Hai thao tác trong cùng một lệnh không được trùng phím.
- Lưu: `%AppData%\TPArch\shortcuts.json`. Core `TPArch.Core.Shortcuts` (ShortcutSet, ShortcutRules, ToolActions — test `ShortcutTests`); Cad
  `TPArch.Cad.AutoCAD.Shortcuts.ToolShortcuts`; bảng `TPArch.UI.Shortcuts.ShortcutsDialog`.

## 2. Vẽ tường

- Hình tạm = **nét đứt màu cam** (ACI 30, nét 8 px / khe 5 px theo độ phóng — Core `Dashes`), có cả hai đầu tường.
  - Chạy theo con trỏ ngay từ đoạn đầu (trước đây chỉ khi vẽ cung).
  - Vẽ trong PointMonitor (`DrawTentative`).
- F / đổi trên mini panel → hình tạm vẽ lại ngay (dịch con trỏ 1 điểm ảnh).
- Space = xong (không còn chặn Space để lật).
- **29/10 (góp ý ảnh vẽ tường)**: Tab (đường vẽ) và F (lật phía) cũ làm cùng một việc, nút trên mini panel đổi mà hình tạm "lúc nhảy lúc không" →
  - **F = đổi đường vẽ** mép trái → tim → mép phải (bộ phím v6 tự chuyển Tab → F nếu người dùng chưa đổi); nút lật vẫn ở mini panel;
  - **Tab = gõ số trên dim tạm** (spec `docs/specs/walls/temp-dims.md` mục "Khi vẽ tường");
  - sửa lỗi không vẽ lại: `CursorNudge` để con trỏ ĐỨNG ở chỗ mới 1 điểm ảnh (lần sau dịch ngược), gọi sát nhau &lt; 40 ms chỉ tính một — bản cũ dịch đi rồi
    trả lại ngay, gọi hai lần liền → con trỏ về chỗ cũ, Windows gộp tin nhắn chuột, AutoCAD không vẽ lại; bấm nút trên mini panel xong trả phím về bản vẽ.

## 3. Đặt / sửa cửa

- Hình cửa tạm màu cam (khác nét thật).
- Phím: F lật, V vào / ra, G hút giữa, T thông số, **Tab = ô gõ số đè lên dim tạm phía nách gần con trỏ**.
  - Trong ô: Enter áp, Tab sang nách bên kia, Esc thôi.
  - Gửi từ khóa `_Distance` vào lệnh, `DimInputBox.Ask`.
- **Bước kéo làm tròn khoảng cách tới nách GẦN HƠN** — đúng số người dùng đang nhìn (`OpeningPlacementSolver`, test
  `Solve_Rounds_Clearance_To_Nearer_Jamb`).
- Space = xong (sửa cửa: Space = giữ chỗ).

## 4. Mini panel cố định

- Mọi mini panel hiện ở CÙNG một chỗ: chỗ người dùng kéo tới gần nhất (nhớ `ui.json` panelLeft / panelTop).
- Palette TP-Arch nhớ cỡ người dùng kéo (17/12): dock → bề rộng (`paletteDockedWidth`), nổi → rộng × cao (`paletteWidth` / `paletteHeight`), trong ui.json.
  Chỉ nhớ cỡ NGƯỜI DÙNG kéo (19/12): AutoCAD tự đổi cỡ (vào / ra BEDIT, REFEDIT, đổi workspace — không giữ chuột mà đang có lệnh, hoặc ≤ 2,5 s sau khi đổi BLOCKEDITOR /
  REFEDITNAME / WSCURRENT) → không ghi, tool đặt lại cỡ đã nhớ (tối đa 3 lần mỗi đợt, Core `PaletteResizeGuard`).
- Chưa kéo lần nào → lần đầu cạnh con trỏ, rồi đứng yên cả phiên.
- Đang hiện thì không tự dời.

## 5. Giao diện tab (thứ bậc nút)

- `Tpa.Button.Primary` (nền cam đặc) = MỘT thao tác chính mỗi nhóm: Vẽ tường, Đặt cửa.
- `Tpa.Button` = nút phụ (icon + 1–2 chữ).
- `Tpa.IconButton` = thao tác sửa (Tách, Gộp, Bo góc, Trim, Xóa) — tên khi rê chuột.
- `Tpa.Button.Good` không còn chữ xanh.
- Kiểu tường:
  - **hình cấu tạo thu nhỏ** (`WallTypeSwatch`: lõi gạch chéo + trát, cùng tỷ lệ 300 mm = cao ô) + mã + bề dày tổng;
  - mô tả dài chuyển vào chú thích rê chuột;
  - mini panel tường dùng cùng hình.
- Dòng phím trong lúc vẽ dưới tab Tường / Cửa lấy từ bảng Phím tắt.

## Thử tay

F 550–566 (`docs/user-guide/test-autocad-2021.md`).

## Lệnh theo nhịp AutoCAD (người dùng chốt 28/10 — AGENTS.md mục 21)

- Lệnh sửa đối tượng của tool đi đúng nhịp lệnh AutoCAD cùng việc: gõ tắt = gõ tắt AutoCAD + `1`, chọn lần lượt đối tượng, rê chuột lên đối tượng thì nét tim sáng
  cam, xem trước kết quả trước khi bấm; một lệnh = một bước UNDO.
- **Mỗi lệnh tách riêng, có thiết lập riêng NHỚ LẠI** (Core `CommandMemory`, file `%AppData%\TPArch\commands.json`, Cad `ToolCommandMemory`): mặc định như AutoCAD
  (FILLET / CHAMFER = 0 — vẫn chạy được, ra góc vuông); muốn đổi thì gõ MỘT chữ trong lệnh (R bán kính, D khoảng…) rồi nhập số; lần dùng sau lấy luôn số đã nhập,
  KHÔNG hỏi lại sau mỗi lần chọn.
- Lời nhắc ngắn, từ khóa một chữ dạng `chữ Tên` để AutoCAD tự ghép cuối lời nhắc: `Bán kính 0 · uốn tường — chọn tường thứ nhất hoặc [R Bán kính/T Bo đặc/M Nhiều góc]:` — mọi từ khóa sáng, bấm chuột được ở dòng lệnh lẫn menu cạnh con trỏ (28/10: viết tay ngoặc trong lời nhắc thì chỉ chữ đầu sáng; 28/11: dạng cũ "Bán kính (R)" bấm menu gửi "B" → sai từ khóa). Thêm bằng `keywords.AddKey(global, chữ, tên)` (`TPArch.Cad.AutoCAD.PromptKeywords`).
- Mỗi lệnh có icon trên tab lớn (Tường) — người không nhớ gõ tắt vẫn bấm được; rê chuột hiện "Tên lệnh · gõ tắt" theo bảng ⌨ Phím tắt đang dùng
  (`ShortcutRules.Tooltip`, module `WallCommandTips`; XAML `ToolTip="{Binding Tips[TPA_…]}"`).

| Lệnh tool | Gõ tắt | Giống AutoCAD | Thiết lập nhớ (phím đổi) | Nhịp |
| --- | --- | --- | --- | --- |
| `TPA_WALL_FILLET` | F1 | FILLET | bán kính, mặc định 0 (R); kiểu uốn tường / bo đặc (T); M nhiều | tường 1 → tường 2 → bo ngay. Chưa chạm → tự kéo / cắt; R0 = góc vuông; góc đã vát → bo lại |
| `TPA_WALL_CHAMFER` | CHA1 | CHAMFER | khoảng vát, mặc định 0 (D); kiểu uốn / vát đặc (T); M nhiều | như FILLET; góc đã bo (cung) → bỏ cung, vát lại |
| `TPA_WALL_SPLIT` | BR1 | BREAK | xóa đoạn giữa hay giữ thành tường riêng (X) | chọn tường = điểm cắt 1 → điểm cắt 2 (F chọn lại điểm 1, Enter cắt đôi); C cả cạnh |
| `TPA_WALL_MERGE` | J1 | JOIN | — | tường gốc hoặc nhiều tường → (một thì chọn thêm) → nối mọi tường chạm đầu |
| `TPA_WALL_EXPLODE` | X1 | EXPLODE | — | chọn tường (nhiều một lúc, hoặc chọn sẵn) → mỗi đoạn của tường gấp khúc thành một tường riêng (29/10) |
| `TPA_WALL_TRIMCAD` | TR1 | TRIM (chế độ nhanh) | — | bấm phần cần bỏ (giữa hai tim tường cắt qua / tới đầu tường), bấm tiếp, Enter xong. Rê chuột → phần sẽ bỏ tô đỏ |
| `TPA_WALL_EXTEND` | EX1 | EXTEND | — | bấm gần đầu tường → kéo tới tim tường gần nhất phía trước; bấm tiếp, Enter xong |
| `TPA_WALL_OFFSET` | O1 | OFFSET | khoảng tim → tim, mặc định 1000 (D) | chọn tường → bấm phía → tường mới cùng kiểu (không cửa); lặp, Enter xong |
| `TPA_WALL_COPY` | CO1 | COPY | nhiều bản / một bản (O ở bước điểm gốc) | chọn tường → điểm gốc → điểm đến (xem trước); bản chép có cả cửa |
| `TPA_WALL_ARRAY` | AR1 | ARRAYRECT | số cột 3 (C), số hàng 1 (R), khoảng 3000 × 3000 (S) | chọn tường → xem trước mảng → Enter / Space tạo |

- `TPA_WALL_TRIM` (cũ) vẫn là **trim giao** (tính lại chỗ nối) — khác `TPA_WALL_TRIMCAD`.
- Ranh giới cắt / kéo tới = TIM tường khác (tim tường cắt kéo thêm nửa bề dày tường bị cắt — tường chữ T vẽ tới mặt tường chính vẫn tính). Logic Core `WallEdits`.
- Chưa làm (bản sau): Shift khi chọn của TRIM / EXTEND (đổi qua lại), tường cong ở EXTEND / OFFSET, M1 dời, MI1 đối xứng (MOVE / MIRROR của AutoCAD đã đồng bộ được).
- Đổi gõ tắt mặc định → `ShortcutSet.CurrentVersion` tăng + migration bộ đã lưu (v2 28/10: BG → F1 nếu người dùng chưa đổi; thêm BD. v3 28/10: thêm CHA1, TR1,
  EX1, O1, CO1, AR1 cho lệnh chưa có gõ tắt, nếu gõ tắt còn trống. v4 28/10: TC → BR1, GT → J1 nếu chưa đổi và còn trống; bỏ BD — bo góc đặc thành tùy chọn T. v5 29/10: thêm X1 nếu còn trống).

