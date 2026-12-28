# Lỗi hay gặp — tra theo triệu chứng

| Triệu chứng | Nguyên nhân thường gặp | Cách xử lý |
| --- | --- | --- |
| Lệnh chạy không lỗi nhưng bản vẽ không đổi | Thiếu `tr.Commit()` | Dùng `db.Run(...)` |
| Entity "biến mất" / lỗi khó hiểu sau khi thêm | Thiếu `AddNewlyCreatedDBObject` | Dùng `tr.AppendToCurrentSpace` |
| Entity đã thêm nhưng không thấy | Layer đang Off/Freeze, hoặc nằm ngoài khung nhìn | Kiểm tra layer; `ZOOM E` |
| `eLockViolation` | Ghi bản vẽ ngoài command context | `doc.RunLocked(...)` hoặc chuyển thành lệnh |
| `eNotOpenForWrite` | Mở ForRead rồi sửa | `UpgradeOpen()` hoặc mở ForWrite |
| `eWasOpenForWrite` | Mở cùng đối tượng ở transaction lồng nhau | Truyền `Transaction` xuống hàm con |
| `eWrongDatabase` | Dùng entity / id của bản vẽ khác | Copy giữa bản vẽ bằng `WblockCloneObjects` |
| NETLOAD im lặng, không có lệnh | Sai phiên bản (net8 vào 2024 hoặc net48 vào 2025) | Build đúng `AcadVersion`, xem `TPA_DIAG` |
| NETLOAD lỗi xung đột phiên bản | DLL AutoCAD bị copy ra output | Xóa `artifacts/`, kiểm tra `Private=false` |
| Lệnh module không có sau khi nạp | DLL module không nằm cạnh TPArch.Plugin.dll, hoặc thiếu `[assembly: CommandClass]` | Xem tab Tổng quan / `TPA_DIAG` |
| Build lỗi "file is in use" | AutoCAD đang giữ DLL | Đóng AutoCAD rồi build lại |
| `MissingMethodException` trên AutoCAD 2021–2023 | Build net48 theo DLL bản mới hơn | Bản net48 phải build theo AutoCAD 2021 (ADR-0003) |
| Binding WPF không hiện dữ liệu | Lỗi binding bị nuốt | Xem Output của Visual Studio khi attach debug |
| Tab ribbon mất sau khi đổi workspace | AutoCAD dựng lại ribbon | Host đã xử lý WSCURRENT; nếu vẫn mất, gõ lệnh bất kỳ để Idle chạy |
| Dữ liệu XRecord mất sau khi lưu | Dictionary mồ côi | Gắn vào Extension Dictionary của entity hoặc NOD |
| Plugin chạy trên 2024 nhưng lỗi trên 2025 | API .NET Framework không còn (vd. `Marshal.GetActiveObject`) | `#if NET8_0_OR_GREATER`, xem versions.md |
| Bundle không tự nạp | XML sai, sai SeriesMin/Max, sai đường dẫn, `APPAUTOLOAD` = 0 | Kiểm tra `deploy/TPArch.bundle/PackageContents.xml`; đặt `APPAUTOLOAD` = 14 |

## Không dùng (dễ gây lỗi)

- Ghi bản vẽ trực tiếp trong click handler của palette.
- Gọi AutoCAD từ luồng nền / `Task.Run` / Dispatcher.
- Mẹo nạp lại DLL khi AutoCAD đang chạy (`Assembly.Load(bytes)`, AppDomain riêng).
- API trong namespace `Autodesk.AutoCAD.Internal` (đổi không báo trước giữa các phiên bản).

## Bài học (Claude ghi thêm khi gặp lỗi mới)

- 2026-12-13 — MOVE một dim (quét chọn cả hình có dim): AutoCAD dựng lại block vô danh `*D…` của dim → `ObjectErased` / `ObjectAppended` báo các BlockReference mũi tên
  (`_ArchTick`…) NẰM TRONG block dim. Đừng coi "block bị xóa" là mô hình đổi: lọc chủ là block vô danh (`!owner.IsLayout && owner.IsAnonymous` — mẫu
  `RoomDeployWatcher.InAnonymousBlock`). Bỏ chọn một vùng chọn lớn (~60 nét) tốn ~0,7 s ngay trong AutoCAD 2021 (đo khi KHÔNG nạp TP-Arch) — đừng tìm thủ phạm trong tool.
<!-- Định dạng: ngày — triệu chứng — nguyên nhân — cách sửa -->

- 2026-10-24 — Dim (RotatedDimension) mới tạo trong một block, rồi trong CÙNG transaction đọc `Bounds` của BlockReference chứa block đó
  (để chép sang bản vẽ kịch bản) → bộ dim bị bỏ qua, bản chép mất dim — nghi do khối hình của dim (*D) chưa dựng → gọi
  `dimension.RecomputeDimensionBlock(true)` sau khi đặt xong thuộc tính; ngoài ra chọn bộ dim theo dữ liệu (gridHandle) thay vì khung bao.
  (Chờ người dùng xác nhận trong AutoCAD — mục F 270.)
- 2026-10-24 — Số dim tự bị đẩy ra ngoài đoạn hẹp (dính số bên cạnh: "100 1083", "200" lệch) — AutoCAD tự đặt số khi số không vừa giữa
  hai đường gióng → `Dimtix = true` (đặt trên từng dim, và trong kiểu dim mới) để số luôn ở giữa; số cần dời → `Dimtmove = 2` + `TextPosition`.
- 2026-10-25 (chưa kiểm chứng — mục F 287–289) — Ghi XRecord vào NOD trong `Database.BeginSave` để mục lục `TPA_INDEX` vào luôn file đang lưu
  (`TPArch.Module.Partner/Services/IndexWriter`). Bọc try/catch, chỉ ghi log; nếu AutoCAD không lưu thay đổi làm trong BeginSave thì chuyển
  sang ghi mục lục sau mỗi lệnh TPA_* (CommandEnded).
- 2026-10-25 — Block động: sau khi đổi tham số, `BlockReference.BlockTableRecord` trỏ tới block ẩn danh `*U…`; tên thật =
  `((BlockTableRecord)tr.GetObject(br.DynamicBlockTableRecord)).Name` (`Fingerprints.EffectiveName`). Tham số động đọc qua
  `br.DynamicBlockReferencePropertyCollection` (bỏ "Origin"). .NET không tạo được tham số / hành động block động (chỉ Block Editor).
- 2026-10-25 — Đọc file khác không mở lên màn hình: `new Database(false, true)` + `ReadDwgFile(path, FileOpenMode.OpenForReadAndAllShare,
  true, "")` + `CloseInput(true)`, transaction của chính database đó (không cần khóa document) — `PartnerScanner`.
- 2026-10-25 — (chưa kiểm chứng trên máy) Đồng bộ sau lệnh AutoCAD thường: `Database.ObjectModified / ObjectAppended / ObjectErased` chỉ ghi
  handle (không mở đối tượng khác trong sự kiện), kiểm tra lúc `Application.Idle` khi `doc.CommandInProgress` rỗng (khóa document +
  OpenCloseTransaction), rồi `SendStringToExecute("_TPA_…_AUTO ")` — lệnh tự gửi tách tên riêng + giữ phạm vi đến khi lệnh chạy (Idle có thể chạy lại trước
  khi lệnh bắt đầu → gửi trùng). Bỏ qua khi lệnh đang chạy là `TPA_*`; `CommandEnded` của U / UNDO / REDO →
  xóa danh sách (không thì U lùi xong lại bị đồng bộ lại). EATTEDIT sửa `AttributeReference` → lấy `OwnerId` (`OpeningSyncWatcher`).
- 2026-10-26 — `Table` kế thừa `BlockReference`: vòng lặp tìm block reference cũng gặp bảng, vân tay /
  `EditSync` / `ToolBlocks.IsCopy` dùng chung được; không gom kiểu "duyệt không gian rồi vẽ lại ngay" khi bước vẽ lại có thể THÊM đối tượng vào
  chính không gian đó (bảng *U cũ → Table mới) — gom danh sách trước (`WallScheduleRenderer.Tables`). Bảng đang có
  thì sửa từng phần (`ToolTableEditor`), không đổ lại từ đầu: đổ lại là mất mọi thứ người dùng đã chỉnh.
- 2026-10-26 — (chưa kiểm chứng trên máy — F 378) Lưu block ĐỘNG ra file thư viện: KHÔNG dùng `db.Wblock(blockId)` + `db.Insert(name, source)` (nổ
  định nghĩa ra Model → mất tham số động). Dùng `db.WblockCloneObjects({blockId}, output.BlockTableId, …)` vào `new Database(true, true)` rồi SaveAs; nạp
  lại: tìm block theo tên trong bảng block của file → `source.WblockCloneObjects({id}, db.BlockTableId, …, DuplicateRecordCloning.Ignore)`
  (`DoorBlocks.ExportDefinition / Ensure`). Đặt tham số động: `DynamicBlockReferenceProperty.Value` phải đúng kiểu (Flip = short, khoảng cách / góc =
  double, góc tính radian) — `Interop/DynamicBlocks.Set`.
- 2026-10-27 — Ctrl+Z phải bấm nhiều lần mới lùi được (người dùng báo khi bật "Theo khung đang xem"): mọi lần `doc.LockDocument()` + transaction ngoài lệnh
  (đọc lúc rảnh, sự kiện palette) AutoCAD ghi một bước UNDO rỗng. Đọc ngoài lệnh dùng `doc.ReadOnly(...)` = `StartOpenCloseTransaction()` không khóa
  (`DatabaseExtensions.ReadOnly`); chỉ khóa khi GHI.
- 2026-10-28 — Phím một chạm trong lệnh (PreTranslateMessage) cướp Tab của Dynamic Input (gõ chiều dài → Tab sang ô góc): đếm ký tự người dùng đang gõ dở
  (chữ / số / dấu, Backspace trừ, Enter / Space / Esc / bấm chuột về 0) — đang gõ dở thì KHÔNG chặn phím nào (`KeyHook._typed`). Ô số WPF mở bằng phím có
  thể bị AutoCAD giành lại focus ngay → bỏ qua `Deactivated` trong ~400 ms đầu, lấy lại focus (`DimInputBox.Show`).
- 2026-10-28 — Jig trả từ khóa (vd. Tab → `_Distance`) là `ed.Drag` đã KẾT THÚC → hình jig biến mất trong lúc hỏi tiếp (ô số modal). Muốn giữ hình: vẽ lại
  bằng entity tạm qua `TransientManager` (`TransientPreview`) trước khi hỏi, Dispose sau — `OpeningPlacementJig.Freeze` dùng chung code vẽ với `WorldDraw`
  qua `ISketch` (WorldGeometry / entity tạm), gọi `ed.UpdateScreen()` để hiện ngay.
- 2026-10-28 — `Application.ShowModalWindow(window)` mặc định NHỚ / KHÔI PHỤC vị trí cửa sổ (khóa theo kiểu `Window` dùng chung) → ô số tự đặt chỗ ở `Loaded`
  bị AutoCAD đè lên góc trên trái. Ô / bảng tự đặt vị trí: `ShowModalWindow(AcApp.MainWindow.Handle, window, false)` + đặt lại ở `ContentRendered`.
- 2026-10-28 — Danh sách mẫu hatch đọc từ acadiso.pat lúc AutoCAD vừa mở có thể rỗng (chưa có bản vẽ làm việc / FindFile lỗi) — KHÔNG nhớ danh sách rỗng
  (`HatchPatternCatalog`, `HatchPreviewCache`), có mẫu dự phòng Core `BuiltInHatchPatterns`.
- 2026-10-28 — `Tpa.CheckBox` có `Margin="2,4"`: đặt `Margin="14,0,0,0"` cho MỘT ô trong hàng là ô đó lệch lên 4 px so với ô bên cạnh. Hàng ô chọn trong bảng: khung cao
  bằng ô nhập (26), mọi ô `Margin="0"` + `VerticalAlignment="Center"`, chia cột bằng Grid thay vì lề.
- 2026-10-28 — Lệnh vẽ lại đối tượng bằng XÓA + TẠO block mới (vd. block cửa riêng) làm lựa chọn sẵn (pickfirst) trỏ vào block đã xóa → bộ theo dõi lựa chọn tưởng
  người dùng bỏ chọn, mini panel tắt. Sau khi vẽ lại: `ed.SetImpliedSelection(new[] { idMới })` (lệnh cần `CommandFlags.UsePickSet | Redraw` hoặc `Redraw`).
  Lệnh tự gửi bằng `SendStringToExecute` ngay sau (vd. cập nhật bảng) cũng xóa lựa chọn nếu thiếu `UsePickSet | Redraw` — và thêm một bước UNDO: làm luôn trong lệnh chính.

- 2026-11-08 — Bộ gom "nét vừa vẽ" (`ViewRenderer._capture`, `Add()` thêm mọi entity vào danh sách) đang bật khi dựng ĐỊNH NGHĨA block lần đầu → nét trong block bị
  gắn XData + lưu handle như nét rời → lần ⟳ sau "xóa nét cũ" xóa luôn nét trong định nghĩa block (ký hiệu chỉ còn chữ thuộc tính). Dựng block definition phải tắt
  bộ gom (`EnsureSymbolBlock`), và mọi chỗ xóa theo handle phải kiểm tra entity nằm thẳng trong layout (`BlockTableRecord.IsLayout` của `OwnerId`).
- 2026-11-09 — Gói `.bundle` đã nạp `TPArch.Plugin.dll` thì NETLOAD một `TPArch.Plugin.dll` khác đường dẫn (bản build mới) bị bỏ qua êm: .NET trả lại assembly
  cùng tên đã nạp, lệnh vẫn là bản cũ. Kiểm bằng cách mở file DLL với `FileShare.None` — bản đang chạy bị khóa (module .NET không hiện trong `Process.Modules`).
  Thử bản build trong AutoCAD thứ hai: cửa vào `TPArch.Loader` + biến `TPARCH_DEV_BIN` (ADR-0019, `tools/thu-song-song.ps1`).
- 2026-11-09 — `BlockTableRecord.GetBlockReferenceIds` KHÔNG thấy block reference tạo trong giao dịch đang mở (cả `forceValidity: true`; `IsNewObject` của block mới cũng
  = false) → hàm "dọn block không ai dùng" chạy cùng giao dịch xóa luôn block vừa tạo, tham chiếu thành mồ côi (`eWasErased` lần mở sau). Lỗi có từ I9: COPY trục báo
  "chép trục → trục mới" nhưng trục mới biến mất. Sửa: `ToolBlocks.Create` nhớ block đã tạo theo giao dịch (`ConditionalWeakTable`), `PurgeUnused / PurgeOrphans` bỏ qua.
  Đo bằng script AutoCAD trong AutoCAD thử (`thu-song-song.ps1 -Script`, LOGFILEMODE ghi dòng lệnh ra file).
  (16/11) KHÔNG `(setvar "LOGFILEPATH" …)` trong script thử: biến lưu trong HỒ SƠ AutoCAD (registry `…\Profiles\<hồ sơ>\Editor Configuration\LogFilePath`) — AutoCAD thử dùng
  chung hồ sơ với AutoCAD của người dùng → log của người dùng đổi chỗ. Đọc file log ở thư mục mặc định (`%LOCALAPPDATA%\Autodesk\AutoCAD <năm>\R<x>\enu`) thay vì đổi.
- 2026-11-10 — Leader đầu chấm tròn: block mũi tên `_DOT` chỉ có trong bản vẽ khi đã dùng; .NET không có API tạo block mũi tên có sẵn. Cách dùng: đặt tạm
  `Application.SetSystemVariable("DIMBLK", "_DOT")` (AutoCAD tự tạo block) rồi TRẢ LẠI giá trị cũ (rỗng → "." = Closed filled) — `TPArch.Cad.AutoCAD.ArrowBlocks.Get`.
  Chỉ tác động bản vẽ đang mở. Gán `DimStyleTableRecord.Dimldrblk` = id `_DOT`; `Leader.DimensionStyle` gán SAU khi append (SetDatabaseDefaults đặt kiểu hiện hành).
  Leader dùng `Dimasz × Dimscale` cho cỡ chấm (không theo DIMTSZ). Đã thử AutoCAD 2021: ArrowheadType = 3 (Dot), DIMBLK trả lại rỗng.
- 2026-11-10 — Bắt phím ngoài lệnh bằng `Application.PreTranslateMessage`: WM_KEYDOWN của Tab tới đây với cờ "phím đã nhấn trước" (bit 30 lParam) LUÔN bật, kể cả lần
  nhấn đầu (đo bằng ghi vết khi người dùng bấm thật, AutoCAD 2021) → lọc phím lặp bằng bit này làm Tab không bao giờ chạy (AutoCAD nhảy vào dòng lệnh). Chống lặp khi giữ
  phím bằng cách tự theo dõi WM_KEYUP (+ hết hạn 1 s) — `CalloutTabHook`. Kịch bản AutoCAD không mở được mini panel (chọn lúc script chạy → bộ theo dõi bỏ qua; PostMessage
  chuột không được nhận) → thử phím phải nhờ người dùng bấm thật + ghi vết tạm.
- 2026-11-10 — Xóa nét tim tường bằng ERASE rồi Ctrl+Z: lần 1 chỉ hiện vùng tường, lần 2 mới hiện nét tim — lệnh đồng bộ tự chạy (SendStringToExecute lúc rảnh) là
  một bước UNDO riêng. Đo trên AutoCAD 2021: MỌI lệnh đều ghi một bước (cả ID, ZOOM, REGEN, lệnh TPA_ không đổi gì) trừ lệnh có `NoUndoMarker`; Ctrl+Z = `_u`,
  Ctrl+Y = `_mredo 1`; cuộn chuột ghi bước INTELLIZOOM KHÔNG qua sự kiện lệnh / khóa (nhận ra bằng VIEWCTR / VIEWSIZE đổi giữa hai lệnh); hatch liên kết / leader /
  DrawOrderTable được AutoCAD cập nhật SAU CommandEnded (vẫn thuộc bước của lệnh — đừng coi là sửa ngoài lệnh); script chạy trong nhóm UNDO (UNDOCTL bit 8) → U lùi
  cả nhóm. Sửa: lệnh tự chạy gửi bằng `EditSync.SendFollowUp`; `EditSync` + Core `UndoGroups` nhớ thao tác, U lùi bước tự chạy thì gửi thêm U; U / MREDO sửa khác
  điều sổ chờ → quên sổ (không bao giờ lùi quá tay). Leader + hatch liên kết: sau U, AutoCAD có khi báo "Nothing to redo" (cả leader vẽ tay) — không do tool.
- 2026-11-11 — COPY polyline mang XData của tool → bản chép giữ nguyên chuỗi XData (cả handle tool ghi) — cách nhận ra bản sao: ghi handle chính nó vào XData lúc
  vẽ, đọc lại thấy khác handle thật = bản COPY. Mốc XData 1011 (điểm thế giới) đi theo STRETCH chỉ khi cửa sổ chọn bắt đúng đỉnh đó → phép biến đổi suy ra từ hai
  mốc có thể không cứng; kiểm tra trục x / y vẫn đơn vị + vuông góc trước khi dùng. Thử tự động: KHÔNG dùng COM `GetActiveObject("AutoCAD.Application")` — có thể
  bắt vào AutoCAD người dùng đang làm việc thay vì AutoCAD thử; chỉ chạy bằng script (`thu-song-song.ps1 -Script`). Script: dòng trống = Enter = lặp lệnh trước.
- 2026-11-11 — Thử tự động bảng WPF modal của tool (vd. bảng Thay đổi đối tác) khi script AutoCAD đang chạy: script dừng ở bảng; dùng UI Automation
  (`System.Windows.Automation`, lọc theo `ProcessIdProperty` = PID AutoCAD THỬ) đọc dòng `DataItem` + `InvokePattern` bấm nút theo tên. Script .ps1 có chữ tiếng Việt
  chạy bằng Windows PowerShell 5.1 phải lưu UTF-8 CÓ BOM (không thì lỗi cú pháp). Lệnh chọn file (`GetFileNameForOpen`) nhận đường dẫn gõ khi FILEDIA = 0.
- 2026-11-11 — Mini panel tường tắt sau mỗi lần sửa trên panel (bản vẽ có phòng / bộ triển khai): lệnh TỰ CHẠY sau lệnh tường (`TPA_ROOM_UPDATE`,
  `TPA_ROOM_DEPLOY_SYNC`, `TPA_COMPONENT_SCHEDULE_UPDATE`, `TPA_VIEW_UPDATE`) khai báo thiếu `CommandFlags.UsePickSet | CommandFlags.Redraw` → AutoCAD xóa lựa chọn (pickfirst)
  khi lệnh chạy → bộ theo dõi lựa chọn thấy không còn tường → ẩn panel. Mọi lệnh tự gửi (`EditSync.SendFollowUp` / `EditSync.Register`) PHẢI có hai cờ đó (kiểm bằng
  LISP: `sssetfirst` rồi chạy lệnh, `(ssget "I")` còn hay mất).
- 2026-11-11 — Duyệt `DBDictionary` bằng LINQ `Cast<DBDictionaryEntry>()` → InvalidCastException (enumerator không generic trả DictionaryEntry) — dùng `foreach (DBDictionaryEntry e in dict)`.
  `ReleaseExtensionDictionary` khi dictionary còn mục → eContainerNotEmpty — xóa / Remove từng mục trước. REFEDIT chép đối tượng ra Model với handle MỚI (REFCLOSE ánh xạ
  ngược về handle gốc) — quan hệ lưu bằng handle trong JSON đứt trong lúc mở; muốn giữ handle thì `BlockTableRecord.AssumeOwnershipOf`.
- 2026-11-11 — `new ObjectIdCollection(new ObjectId[0])` (mảng rỗng) ném IndexOutOfRangeException — tạo rỗng rồi `Add` từng cái.
- 2026-11-11 — Kiểu dim mẫu cần đầu `_ARCHTICK` mà bản vẽ chưa có block — đặt tạm DIMBLK = "_ARCHTICK" (`ArrowBlocks.Get`) NGAY TRONG giao dịch ⟳ vẫn tạo được block
  (đã thử AutoCAD 2021 trên bản sao đã PURGE), trả DIMBLK cũ trong finally không để override. Dự phòng: không tạo được → DIMTSZ + XData `TPA_DIM_NOARROW`, lần sau
  `DimStyles.Ensure` gắn lại. Xóa kiểu dim hết dùng: `db.Purge(ids)` trong cùng giao dịch đã xóa dim cũ — dim đã Erase không còn giữ kiểu.
- 2026-11-12 — XCLIP bằng .NET cho bản chèn CẤP NGOÀI CÙNG vừa tạo trong cùng giao dịch: `SpatialFilter` gán `Definition` trước khi vào bản vẽ → dữ liệu DXF đúng nhưng
  không cắt trong phiên (REGEN / entmod không giúp; COPY của nó thì cắt). Gán `Definition` SAU khi bộ lọc vào bản vẽ → AutoCAD tự ghi ma trận ngược của bản chèn (đường cắt
  phải theo toạ độ không gian chứa) và cắt, nhưng AutoCAD 2021 sập thất thường. Cách dùng: XCLIP như cũ (toạ độ định nghĩa, ma trận đơn vị) rồi `db.DeepCloneObjects` một bản
  vào cùng không gian và xóa bản gốc (`DetailRenderer.CloneClipped`). `BlockTableRecord` mới có `Units` = inch → INSERT tay vào bản vẽ mm phóng 25,4: đặt `Units = db.Insunits`.
- 2026-11-16 — `BlockTableRecord.GetBlockReferenceIds` bỏ sót bản chèn tạo trong CÙNG giao dịch → bước "xóa block không dùng" xóa nhầm block vừa tạo. Xác định block còn
  dùng bằng cách quét bản chèn ở mọi BTR (layout + định nghĩa block). Trong REFEDIT, AutoCAD đưa MỌI đối tượng tạo mới (cả do lệnh tool tự chạy) vào block đang sửa —
  kiểm `REFEDITNAME` / `BLOCKEDITOR` trước khi tool tự vẽ lại (`BlockEditState`). LISP `wcmatch`: `@` = một chữ cái, `#` = một số — tìm khóa có "@" phải viết `` `@ `` (dấu huyền trước @).
- 2026-11-17 — Đã ghi một bản ghi NOD (vd. khung công trình) trong giao dịch của lệnh mà còn ĐỌC lại qua dịch vụ dùng `doc.ReadOnly` (OpenCloseTransaction) → bản ghi đang mở ghi:
  có thể lỗi eWasOpenedForWrite hoặc dịch vụ nuốt lỗi rồi trả dữ liệu mặc định. Trong giao dịch, đọc bằng CHÍNH `tr` (`EnvelopeStore.ReadNamed(tr, …)` — thấy cả giá trị vừa ghi), vd. `LevelAnnotationScale`.
- 2026-11-23 — `GeometricExtents` của block reference chứa bản chèn đã XCLIP (trích đoạn) vẫn tính CẢ phần bị cắt → khung bao phình (khung bản vẽ đặt lệch). Tính khung
  bao từ các nét khác trong block, bỏ bản chèn đã cắt. Duyệt định nghĩa block VỪA vẽ lại trong cùng lệnh (đã `Erase` nét cũ) → `GetObject` lỗi eWasErased: kiểm
  `id.IsErased` trước (cả `BlockReference.BlockTableRecord` của bản chèn lồng).
- 2026-11-17 — Bản chép trong block ẩn danh có block ẩn danh CON (nội dung block nhóm chép ra, bộ dim chỉ hình): vẽ lại mà chỉ xóa một tầng → block con mồ côi còn đủ nét + dữ liệu
  BIM, bản chèn trong đó làm `CountLiveReferences` của block khác > 0 (dọn block không được). Dọn đệ quy: block ẩn danh không còn tham chiếu sống → xóa nội dung, rồi xét block con.

- 2026-11-24 — Gán `BlockReference.Position` KHÔNG dời các AttributeReference của nó (chữ ở lại chỗ cũ); `TransformBy(Matrix3d.Displacement(…))` thì dời cả thuộc tính.
  Tính vị trí thuộc tính "trong block" (BlockTransform.Inverse) sau khi gán Position → sai hẳn (chữ văng ra ngoài khung khi đổi tỷ lệ). ATTDEF `LockPositionInBlock = true` →
  thuộc tính không có grip riêng, MOVE không chọn riêng được; `SetAttributeFromBlock` chép cờ này sang bản chèn.
- 2026-11-24 — LISP thử: `ssget "_W"` / `"_C"` theo điểm chỉ chọn trong vùng ĐANG HIỆN trên màn hình → dùng `ssget "X"` rồi lọc theo khung bao. Lệnh tool tự gửi sau lệnh
  (`EditSync.SendFollowUp`) chen vào giữa script → các dòng script sau đó bị bỏ; trong script dời bằng `vla-move` rồi gọi lệnh đồng bộ tường minh.
- 2026-11-24 — `Entity.Clone()` (bản chép KHÔNG nằm trong bản vẽ) để thử "dịch ngược rồi so vân tay": BlockReference chép không có AttributeCollection, hatch có thể không tính được
  GeometricExtents, còn đọc layer / thuộc tính có thể ném InvalidCastException → so sai. Muốn thử biến đổi rồi so: TransformBy tạm ngay trên đối tượng (ForWrite) rồi trả lại.
- 2026-11-25 — Hatch mẫu có sẵn / mẫu riêng (PreDefined / CustomDefined): đặt `PatternAngle` TRƯỚC `SetHatchPattern` trên hatch mới → eInvalidInput (cả góc 0; theo diễn đàn Autodesk + ảnh thử 25/11, chờ kiểm F 966) — mặt cắt phòng mất
  MỌI hatch (bộ vẽ bắt lỗi, xóa hatch dở). Đúng: `PatternScale` → `SetHatchPattern` → (góc ≠ 0) `PatternAngle` → `SetHatchPattern` lần nữa (`EntityFactory.FillHatch`).
- 2026-11-26 — `ObjectId` là STRUCT: `if (F() is ObjectId id && …)` LUÔN đúng kể cả `ObjectId.Null` → `GetObject(Null)` ném eNullObjectId (lỗi tạo / cập nhật mọi phòng). Hàm trả `ObjectId`
  (không nullable) → gán biến rồi xét `!id.IsNull`; chỉ dùng `is ObjectId x` với `ObjectId?`.
- 2026-11-26 — `Editor.SetImpliedSelection` với đối tượng KHÔNG nằm ở không gian hiện tại (vd. trong định nghĩa block — `GroupBlockSpaces.ModelEntities` gồm cả đối tượng trong
  block nhóm) → eInvalidInput ở `SelectionSet.GetAdsName`. Tìm để CHỌN thì chỉ duyệt BlockTableRecord Model thật.
- 2026-11-27 — XCLIP (`SpatialFilterDefinition`) báo eInvalidInput khi đa giác cắt TỰ CẮT NHAU — vd. nới từng cạnh phòng ra ngoài mà có cạnh ngắn (gờ cột 50 mm) nới 275 mm → cạnh
  lật thành nút thắt. Gỡ nút trước khi cắt: Core `Polyline2.RemoveLoops` (đã gắn vào `DeployMarkupRules.OffsetEdges`).
- 2026-11-27 — Chữ tool (DBText / ATTDEF) lấy kiểu chữ HIỆN HÀNH của bản vẽ: file đối tác dùng kiểu gắn font VNI / .Vn / SHX Latin → "MẶT CẮT" ra "M?T C?T". `EntityFactory.ReadableText`
  (gọi trong `AppendTo` / `AppendToCurrentSpace`; chỗ `block.AppendEntity` trực tiếp phải tự gọi) đổi sang kiểu đọc được (`SymbolTables.ReadableTextStyle`, Core `TextFonts`).
- 2026-11-27 — AI thử tự động: COM `Marshal.GetActiveObject("AutoCAD.Application")` bám vào AutoCAD BẤT KỲ đang chạy — người dùng mở AutoCAD của họ là lệnh có thể sang nhầm.
  Chỉ dùng COM khi chắc chỉ có AutoCAD thử; còn lại để mọi bước trong file .scr lúc mở (in PNG bằng `-PLOT` PublishToWeb PNG.pc3, thoát `_.QUIT _Y`). Cửa sổ dòng lệnh đọc
  được qua UI Automation (lớp `FlowDocumentScrollViewer`) khi cửa sổ không thu nhỏ; AutoCAD thu nhỏ → dùng LOGFILEON / LOGFILEOFF.
- 2026-11-28 — Script .scr gõ toạ độ ("110449,110800") vẫn bị OSNAP bắt sang điểm khác (OSNAPCOORD mặc định 2 = "gõ phím thắng OSNAP, TRỪ trong script") → dòng lệnh
  báo "Too many objects selected for INTERSECT" / điểm lệch. Script thử tự động đặt `OSNAPCOORD` = 1 ở đầu.
- 2026-11-28 — `Segment2` / `Vector2` (Core) là `readonly struct`: `ReferenceEquals(a, b)` luôn false (đóng hộp) → bỏ phần tử khỏi danh sách theo VỊ TRÍ hoặc `Equals`, không theo tham chiếu.
- 2026-11-28 — Bấm mục trong menu từ khóa cạnh con trỏ (Dynamic Input, phím ↓) → AutoCAD gửi PHẦN ĐẦU tên hiện như gõ tay: "Cửa sổ (S)" gửi "C" → "Invalid option keyword"; "(S) Cửa sổ" gửi "" = Enter (chọn mục mặc định!). Tên hiện phải bắt đầu bằng chữ tắt: "S Cửa sổ" → dùng `keywords.AddKey(global, "S", "Cửa sổ")` (`PromptKeywords`).
- 2026-11-28 — Hình tạm `TransientDrawingMode.DirectShortTerm` trùng đối tượng ĐANG CHỌN bị hiệu ứng chọn của AutoCAD đè (cam thành tím / xám) → dùng `DirectTopmost`. Thêm hình tạm lúc rảnh: khung vẽ chưa vẽ lại tới lần rê chuột sau → `Application.UpdateScreen()`.
- 2026-11-28 — Hẹn `Application.Idle` từ trong một handler Idle khác: chỉ chạy khi có thông điệp mới (người dùng đứng yên chuột → không chạy) → `PostMessage(AcApp.MainWindow.Handle, WM_NULL)` để đánh thức.
- 2026-11-28 — AI thử AutoCAD khi cửa sổ người dùng che: chuột / phím ảo vào khung vẽ bằng `PostMessage` (WM_MOUSEMOVE / LBUTTON / KEYDOWN tới cửa sổ con lớp `Afx:*:28:*`) — PointMonitor + bấm chọn chạy; panel WPF KHÔNG nhận cú bấm gửi kiểu này. Không chụp màn hình (CopyFromScreen) — chỉ `PrintWindow` cửa sổ AutoCAD thử.
- 2026-11-28 — Cao chữ của DBText / thuộc tính font TrueType = cao chữ HOA (Arial ≈ 0,716 em) → ước bề ngang chữ = Σ độ rộng ký tự (em) × cao / 0,716 × hệ số rộng (`LevelMarkTemplates.TextWidth`); lấy em = cao thì hụt ~30 %.
- 2026-11-28 — AI thử khi người dùng đang dùng máy: lệnh gõ vào AutoCAD thử bằng `PostMessage(WM_CHAR)` tới khung vẽ (`Afx:*:28:*`) chạy như gõ phím; bảng WPF modal không bấm được (SendInput rơi vào cửa sổ của người dùng — KHÔNG dùng) → tắt bảng bằng từ khóa có nhớ (vd. B của TPA_ROOM_DEPLOY) trong .scr và bật lại cuối script (`ToolState` ghi đọc-gộp-ghi theo khóa nên không đè thiết lập khác của người dùng).
- 2026-11-30 — Đọc thiết lập (`doc.ReadOnly` + giải mã JSON) trong `ObjectAppended` / `ObjectModified`: sự kiện chạy cho TỪNG đối tượng, cả lúc đóng đối tượng khi Commit →
  lệnh vẽ ~600 nét treo 14 giây ở bước Commit (code lệnh chỉ 0,7 s nên đo bên trong lệnh không thấy). Sự kiện chỉ ghi `curve.LayerId`; đọc tên layer + thiết lập MỘT lần
  ở `CommandEnded`. Đo bằng Stopwatch bao cả `db.Run` (gồm Commit).
- 2026-11-30 — Block động LỒNG trong định nghĩa block khác (không phải Model): đặt `DynamicBlockReferenceProperty.Value` và đọc `GeometricExtents` của bản chèn đó vẫn được (AI thử 2021, DV4). Đo tham số nào đổi khung bao: đặt thử trong giao dịch rồi `Abort` — block của người dùng nguyên vẹn. `-BEDIT` tên chưa có = TẠO block mới (script thử phải dùng đúng tên).
- 2026-11-28 — Panel giữ lại sau khi sửa (vùng chọn rỗng): Esc trong bản vẽ KHÔNG phát `ImpliedSelectionChanged` → panel không tự đóng. Nghe `Application.PreTranslateMessage` (WM_KEYDOWN VK_ESCAPE, không `Handled`), không lệnh đang chạy → lúc rảnh đóng panel (`QuickPanelWindow.CloseAll`).
- 2026-12-02 — Hình tạm (`TransientManager`, nhất là MText gắn kiểu chữ của bản vẽ) còn sống khi bản vẽ của nó đóng → AutoCAD thoát đột ngột (heap corruption c0000374). Xóa hình tạm trong `DocumentToBeDestroyed`
  (cơ sở dữ liệu còn sống); lệnh Session đóng bản vẽ KHÁC bản vẽ chạy lệnh không phát `CommandWillStart` ở bản vẽ bị đóng nên không dựa vào sự kiện đó.

- 2026-12-04 — `Database.Filename` của bản vẽ ĐANG MỞ sau khi AutoCAD lưu tự động trả file `.sv$` trong thư mục Temp (SAVEFILEPATH), không phải file thật → tính đường dẫn
  tương đối (xref `.\x.dwg`, file cạnh bản vẽ) từ nó là sai ("không thấy …\Temp\x.dwg"). Chỗ file thật = `Document.Name` (`IsNamedDrawing`); file của xref = `BlockTableRecord.GetXrefDatabase(false).Filename`
  (cái AutoCAD đang nạp). Dùng `TPArch.Cad.AutoCAD.Interop.XrefFiles` (`HostPath`, `Locate`).

- 2026-12-07 — **Thuộc tính đã xóa VẪN nằm trong `BlockReference.AttributeCollection`** tới khi lưu / mở lại bản vẽ. `ToolBlocks.SetAttributes` xóa thuộc tính cũ rồi thêm mới
  (đổi block / đổi chữ) → lần duyệt `AttributeCollection` kế tiếp mà mở thẳng từng mã (`tr.GetObject(id, ForRead)`) là `eWasErased` ("Lỗi khi sửa trục cos" / "Lỗi khi đồng bộ
  trục cos" sau khi đổi mẫu ký hiệu — tái hiện bằng AutoCAD thử + script). MỌI vòng duyệt phải bỏ `id.IsErased` hoặc đi qua `ToolBlocks.LiveAttributes(tr, reference)`; so chữ
  thuộc tính dùng `ToolBlocks.SameAttributes`. Test `AttributeLoopRepoTests` quét `src` chặn vòng duyệt thiếu `IsErased`.
- 2026-12-07 — **Từ khóa chữ `L` ở lời nhắc `GetEntity` / chọn đối tượng = "Last" của AutoCAD** (lấy đối tượng vẽ sau cùng), từ khóa của tool không bao giờ tới (dòng lệnh
  ghi "Expects a point or Last/…"). Lỗi `[L Làm lại]` của 5 bước chuẩn hóa có từ X2, chỉ thấy khi chạy script trong AutoCAD thử. Ở lời nhắc chọn đối tượng KHÔNG dùng chữ tắt
  L (Last), và tránh các chữ AutoCAD hiểu sẵn ở lời nhắc chọn (P Previous, W / C / F / A / R / U của GetSelection) — kiểm bằng cách GÕ từ khóa trong AutoCAD thử.
- 2026-12-07 — **`DrawOrderTable.MoveToTop / MoveToBottom(ids)` KHÔNG xếp theo thứ tự của `ids`**: các đối tượng giữ thứ tự tương đối đang có (đối tượng vừa chuyển sang block
  khác thì theo handle) → hatch nổi lên trên nét sau một lần chuyển vào / ra block. Gọi thêm `order.SetRelativeDrawOrder(ids)` (mẫu `GroupBlockSpaces.Reorder`).
- 2026-12-07 — **Lệnh `CommandFlags.Session` mà khóa bản vẽ + ghi thì để lại HAI bước UNDO** (U đầu lùi một bước rỗng — vi phạm quy tắc 20). Việc ghi bản vẽ đặt ở lệnh thường
  của bản vẽ; lệnh Session (cần mở / chuyển file) chỉ chuyển việc bằng `EditSync.SendFollowUp` (sổ `UndoGroups` gộp hai lệnh thành một lần Ctrl+Z) — mẫu `TPA_XREF_NORMALIZE`
  → `TPA_BLOCK_OPEN`. Lệnh Session không ghi gì vẫn để lại một bước UNDO rỗng trong bản vẽ (đúng như sổ `UndoGroups` giả định).
- 2026-12-07 — **Thử bằng script (.scr) trong AutoCAD thử**: (a) toạ độ gõ trong script bị OSNAP đang bật bắt lệch → thêm `_non` trước mỗi điểm; (b) `GetEntity` không nhận ename
  LISP và bấm bằng toạ độ không tin được khi cửa sổ thu nhỏ → chọn sẵn `(sssetfirst nil (ssadd ename))` + lệnh có `UsePickSet`, layer mẫu thì gieo sẵn vào state.json (sao lưu / trả
  lại file thật); (c) chép dòng lệnh ra file: `(setvar "LOGFILEMODE" 1)` đầu script, trả lại cuối script; (d) **`SendStringToExecute` gửi trong lúc script đang chạy bị bỏ** →
  lệnh theo sau (`EditSync.SendFollowUp`) không chạy trong script: muốn thử chuỗi lệnh theo sau thì cho script kết thúc bằng `(vla-PostCommand doc "LỆNH\n")` và dùng
  `vlr-command-reactor` (:vlr-commandEnded) ghi kết quả + gửi bước kế.
- **Dim thẳng (`RotatedDimension`) — vân tay "người dùng đã sửa chưa"** (08/12, V8a): AutoCAD tự TRƯỢT `DimLinePoint` dọc đường dim (về phía gốc gióng thứ hai) sau
  `RecomputeDimensionBlock` / lưu mở lại → không so thẳng toạ độ điểm này; lấy khoảng cách NGANG đường dim tới gốc gióng thứ nhất. `TextPosition` chỉ có nghĩa khi
  `UsingDefaultTextPosition == false`. So layer / kiểu dim bằng HANDLE (RENAME / LAYTRANS đổi tên không phải sửa tay). Mẫu: `ViewRenderer.DimState`.
- **ROTATE / MIRROR dim thẳng** (08/12, đo trong AutoCAD 2021): ROTATE cộng đúng góc xoay vào `Rotation` của MỌI dim → mọi dim lệch cùng một góc = cả cụm bị xoay. MIRROR quanh
  trục đứng đổi `Rotation` thành π − góc cũ (dim ngang và dim đứng lệch nhau khác góc) → không nhận nhầm là xoay. Người dùng quét chọn hay SÓT vài dim nhỏ khi xoay / lật cả hình
  (dim 200 mm ở mức zoom toàn bản vẽ) → luật nhận biết phải theo PHẦN LỚN, không đòi "tất cả" (Core `DimRegionRules.BulkChange`).
- **`UpgradeOpen()` trên đối tượng nằm ở layer KHÓA ném `eOnLockedLayer`** (08/12): đối tượng tool cần sửa / xóa dù layer khóa → `tr.GetObject(id, OpenMode.ForWrite, false, true)`
  (tham số cuối = forceOpenOnLockedLayer), không mở đọc rồi `UpgradeOpen`.
- **`EditSync.Mark` bỏ qua lệnh `TPA_*`** (08/12): thứ phải theo cả sửa bằng lệnh AutoCAD LẪN lệnh tool (mini panel tường, đặt cửa…) cần bộ theo dõi riêng — mẫu
  `Services/DimRegionWatcher`: sự kiện Database chỉ ghi handle `Curve` / `BlockReference` + `OwnerId` của `Xrecord` vừa ghi (dữ liệu đối tượng đổi mà hình chưa đổi), sau
  `CommandEnded` → `Idle` → `doc.ReadOnly` chạy thử → `EditSync.SendFollowUp`. Bỏ qua lệnh của chính mình và U / UNDO / REDO / MREDO (bản vẽ lẫn sổ đã lùi cùng nhau). Sửa ngoài
  lệnh (bảng Properties, LISP `entmod`) KHÔNG có `CommandEnded` → đếm lệnh đang chạy, sự kiện đến lúc đếm = 0 thì hẹn `Idle`; bộ đếm tự đặt lại lúc rảnh (AutoCAD có thể không
  báo "lệnh xong").
- **Thử bằng script (.scr)** (08/12, bổ sung bài 07/12): dòng CUỐI của file .scr phải có xuống dòng, không thì dòng đó được gõ mà không Enter (script đứng). Chọn trong lệnh
  truyền được biểu thức LISP: `(ssadd ename)`, `(ssget "X" …)`, hoặc hàm tự viết trả selection set — KHÔNG dùng `(ssget "_C" …)` cho đối tượng nhỏ (ô chọn theo màn hình, sót
  dim nhỏ khi zoom xa). `TPA_GRID_PLACE` + Enter + `_non 0,0` đặt được lưới mẫu đầu tiên của người dùng (chỉ đọc). `TPA_WALL_FROMCURVE` + `(ssget "X" '((8 . "LAYER")))` + Enter
  tạo tường từ nét. Sửa không qua lệnh để thử đường ⟳: `(entmod …)`.
- 2026-12-08 — Khung cắt (XCLIP) tự gắn bằng .NET: ngăn `ACAD_FILTER` tạo bằng `new DBDictionary()` mặc định liên kết LỎNG (`TreatElementsAsHard = false`, DXF 280 = 0) →
  COPY trong cùng bản vẽ (deep clone) vẫn chép bộ lọc nhưng Ctrl+C / Ctrl+V sang bản vẽ khác và WBLOCK (wblock clone) BỎ bộ lọc `SPATIAL` → bản chèn dán sang hiện cả bản vẽ
  (thử `Database.Wblock` trên bản sao: lỏng → ngăn rỗng, chặt → đủ 28 đỉnh). Đặt `filters.TreatElementsAsHard = true` như lệnh XCLIP của AutoCAD — dùng
  `TPArch.Cad.AutoCAD.ClipFilters.Attach`; dấu vết mất khung = ngăn `ACAD_FILTER` còn mà thiếu `SPATIAL` (`ClipFilters.IsLost`).
- 2026-12-08 — Dán (PASTECLIP / INSERT tách rời) đối tượng tool từ bản vẽ khác: dữ liệu JSON trong đối tượng vẫn mang TOẠ ĐỘ + HANDLE của bản vẽ cũ (handle cũ có thể trỏ tới
  đối tượng KHÁC của bản vẽ đích); vân tay có handle (mũi tên `Leader.Dimldrblk`, `MLeader.ArrowSymbolId`) đổi. Nhận lại = dời dữ liệu theo độ dời của neo + ánh xạ handle
  cũ → đối tượng dán cùng, KHÔNG tin handle cũ (mẫu `ViewRenderer.AdoptPasted`).
- 2026-12-08 — AI thử bằng script AutoCAD: `(setvar "FILEDIA" 0)`, `LOGFILEPATH`, `SDI` được AutoCAD LƯU vào hồ sơ trên máy (`FixedProfile\General Configuration\FileDialog`,
  `Profiles\<<Unnamed Profile>>\Editor Configuration\LogFilePath`, `Drawing Window\SDIMode`) — kể cả khi AutoCAD thử bị đóng ngang → AutoCAD của người dùng mở sau bị đổi.
  Tránh đặt các biến này; nếu đặt, trả lại trong registry sau lần chạy. COPYCLIP trong script ghi đè clipboard của người dùng — thử dán bằng WBLOCK + `-INSERT "*file"`.
  `(command "_.EXPLODE" …)` ngay sau `-INSERT` khối có xref cắt trong bản vẽ chưa lưu làm AutoCAD 2021 văng (Access Violation, cả khi không nạp TP-Arch) — chèn tách rời `*` thay.
- 2026-12-11 — `Document.Database` trả MỘT wrapper .NET MỚI mỗi lần gọi (đo: `ReferenceEquals(doc.Database, doc.Database) == false`). Bộ nhớ đệm / từ điển theo
  `Database` (ConditionalWeakTable, Dictionary theo tham chiếu) không bao giờ trúng → khóa theo `db.UnmanagedObject` (IntPtr) và xóa mục ở `DatabaseToBeDestroyed` (mẫu
  `TPArch.Cad.AutoCAD.Interop.XrefModels.ReadShared`).
- 2026-12-09 — Ctrl+V (PASTECLIP) dán vào một BLOCK TẠM, tách ra Model rồi xóa block tạm, trong CÙNG một lệnh: `Database.ObjectAppended` báo cả nét trong block tạm. Sau lệnh, nét đó
  CHƯA bị xóa (`id.IsErased == false`) nhưng block chủ đã xóa → `tr.GetObject(entity.OwnerId, OpenMode.ForRead)` ném `eWasErased`. Lọc danh sách "vừa thêm" bằng
  `GetObject(ownerId, mode, openErased: true)` + `!owner.IsErased && owner.IsLayout` (mẫu `TPArch.Module.Project.Services.DeployOwners.InLayout`); một đối tượng hỏng không được làm
  hỏng cả lần xét (try/catch từng đối tượng). `-INSERT "*file"` KHÔNG qua block tạm → không tái hiện được; giả Ctrl+V trong script bằng MỘT biểu thức LISP:
  `-INSERT "file"` (thành block) → `EXPLODE (entlast)` → `-PURGE _B "file" _N` (không có lúc rảnh ở giữa). PASTECLIP thật trong AutoCAD thử chạy ngầm không dán được gì.
- 2026-12-14 — XREF LỒNG XREF: file tổng có xref A, trong A có xref B → bảng block file tổng có block xref "B" (`IsFromExternalReference`), nhưng `GetBlockReferenceIds(true, false)`
  của "B" trả về bản chèn NẰM TRONG DATABASE CỦA A (`reference.Database != db`, chủ = Model của A — `IsLayout = true`, không phải Model file tổng). Đi tiếp lên: tìm block xref
  "A" của file tổng có `GetXrefDatabase(false) == reference.Database` (so `UnmanagedObject`), nhân biến đổi các chỗ đặt của "A" với `reference.BlockTransform`. `tr.GetObject` của
  giao dịch file tổng mở được đối tượng đó (chỉ đọc). Mẫu `TPArch.Cad.AutoCAD.Interop.XrefModels.PlacementsOf` / `XrefHosts`.
- 2026-12-14 — XATTACH / `-XREF _Attach` tự nhân tỷ lệ theo ĐƠN VỊ hai file (INSUNITS: file tổng mm, xref inch → ×25,4; mm ↔ m → ×0,001), dù gõ tỷ lệ 1. Bộ đọc cấu kiện xref chỉ đọc bản
  chèn tỷ lệ 1 (`XrefModelRules.Readable`) → xref như vậy bị bỏ qua cả; báo người dùng bằng `XrefModels.Scaled` + `XrefModelRules.ScaleNote`. Thử trong script: đặt INSUNITS các file
  thử giống nhau (hoặc 0 ở file tổng) trước khi gắn xref.
- 2026-12-16 — **`Table` mới tạo chưa có block hình**: sau `AppendEntity` + `GenerateLayout`, `table.BlockTableRecord` vẫn là `ObjectId.Null` tới lần vẽ màn hình → đọc tên block
  (vân tay `Fingerprints.EffectiveName`) ném `eNullObjectId` — bảng thống kê không tạo được trên bản vẽ mới. Gọi `table.RecomputeTableBlock(true)` trước khi đọc / đóng vân tay
  (`ToolTables.Create`); hàm đọc tên block chặn `id.IsNull || id.IsErased`.
- 2026-12-16 — **Đối tượng vừa xóa mở bằng `openErased: true`**: entity đọc được nhưng extension dictionary / Xrecord của nó cũng đã xóa → `GetObject(dict)` ném `eWasErased`. Bộ
  theo dõi sau lệnh (mở id trong danh sách "vừa đổi" — có cả đối tượng vừa xóa) phải kiểm `entity.IsErased` trước khi đọc dữ liệu; `EnvelopeStore.ReadKey` trả null khi từ điển /
  bản ghi đã xóa. XData (`GetXDataForApplication`) vẫn đọc được trên đối tượng đã xóa.
- 2026-12-16 — **`TransientManager.CurrentTransientManager` lúc đóng AutoCAD** ném `InvalidOperationException` (module `Terminate` xóa hình tạm) → `TransientPreview.Clear` không
  có gì thì không lấy manager; lỗi → chỉ `Dispose` entity.
- 2026-12-16 — **Tìm bản chèn của một loại block**: `BlockTableRecord.GetBlockReferenceIds(directOnly: true, forceValidity: false)` trên các định nghĩa đúng tên nhanh hơn duyệt
  cả Model (12 bộ triển khai: 9–17 ms ↔ 9–95 ms lúc mới mở file), nhưng trả cả bản chèn trong block khác / Paper space / đã xóa → lọc `OwnerId == ModelSpace` + `IsErased`.
- 2026-12-16 — **AI thử bằng script trên file thật**: (a) hộp thoại "Proxy Information" lúc mở file chặn script → bộ chạy thử đóng hộp thoại `#32770` của ĐÚNG tiến trình thử
  bằng `PostMessage(WM_CLOSE)`; (b) cửa sổ AutoCAD thử thu nhỏ thì bảng WPF của tool không hiện (treo) — đặt cửa sổ NGOÀI màn hình (`ShowWindow(SW_SHOWNOACTIVATE)` +
  `SetWindowPos(-2600, 0, …, SWP_NOACTIVATE)`) thì không che việc người dùng mà hộp thoại vẫn chụp được bằng `PrintWindow`; (c) lệnh không có trong bản build cũ gõ trong .scr
  sau `(load …)` có thể làm script đứng — bản so sánh "trước" chỉ gõ lệnh có thật; (d) treo mà CPU 5 giây ≈ 0 = đang chờ nhập (bảng / lời nhắc), không phải tính lâu.
- 2026-12-17 — Ô nhập (TextBox) đặt TRONG ContextMenu / Popup mở từ palette: trong AutoCAD gõ không vào (người dùng báo "không cho nhập số"); đặt focus Win32 (`SetFocus`
  cửa sổ menu) cũng không đủ — ContextMenu / Popup không bao giờ được kích hoạt nên phím chạy ra dòng lệnh. Cách dùng: menu có ô gõ = `TPArch.UI.Controls.MenuWindow`
  (Window riêng, `ShowActivated` + `Activate()`, chủ = cửa sổ gốc của palette, bấm ra ngoài = Deactivated → đóng; lượt 7); ô gõ nổi khác → `QuickPanelWindow` (`Activate()` trước khi
  focus ô); hoặc ô gõ ngay trên palette (`KeepFocus` nhận phím). TextBox bind OneWay: code đặt `Text =` sẽ XÓA binding — giả lập gõ dùng `SetCurrentValue`.
- 2026-12-21 — **ContextMenu có `ItemContainerStyle` = `Tpa.MenuItem`** (style `Tpa.ContextMenu`): thêm `<Separator />` vào menu → WPF áp style MenuItem cho Separator →
  `InvalidOperationException` lúc mở menu. Menu dùng style này không đặt Separator (hoặc đặt ItemContainerStyleSelector riêng).
- 2026-12-21 — **Icon `Tpa.Icon` trong ToggleButton không hiện**: style lấy `Stroke` từ `Foreground` của Button cha (`AncestorType=Button`) — ToggleButton / CheckBox không phải Button →
  nét trống. Đặt `Stroke="{Binding Foreground, RelativeSource={RelativeSource AncestorType=ToggleButton}}"` trên Path.
- 2026-12-24 — **`Editor.TraceBoundary`** (đo bằng người máy, AutoCAD 2021): điểm theo UCS; chỉ xét nét đang THẤY trên màn hình; trả polyline ngoài bản vẽ (tự `Dispose`); đi men theo cánh + cung
  cửa vẽ bằng nét. Tôn trọng layer vừa tắt và `Entity.Visible = false` trong giao dịch CHƯA commit (chỉ cần `QueueForGraphicsFlush`) → tắt layer không phải biên, dò, rồi `Abort`: bản vẽ, màn
  hình, UNDO không đổi (`LayerMute`). Tắt layer của block chỉ ẩn nét layer 0 bên trong → block phải ẩn bằng `Visible`. `FlushGraphics` không có ở `Database.TransactionManager`.
  `accoreconsole` không có lệnh `-BOUNDARY` → phần dò biên chỉ thử được trong AutoCAD đầy đủ.
- 2026-12-24 — Chọn bằng LISP `(sssetfirst nil …)` hiện grip nhưng KHÔNG gọi `ImpliedSelectionChanged` → mini panel không hiện. Kịch bản thử phải bấm chuột thật.
- 2026-12-21 — **Xem thử XAML mini panel ngoài AutoCAD**: DLL module có `[assembly: CommandClass]` → `InitializeComponent` (ResourceManager đọc thuộc tính assembly) đòi nạp
  accoremgd → lỗi. Cách được: chương trình WPF net8.0-windows nạp TPArch.Core / TPArch.UI / module bằng `Assembly.LoadFrom`, tạo ViewModel thật, đọc file .xaml, bỏ `x:Class`,
  `x:Shared`, thuộc tính sự kiện (Click, LostKeyboardFocus…) rồi `XamlReader.Parse` + `RenderTargetBitmap` ra PNG.
- 2026-12-24 — **Hatch mới: đặt `PatternAngle` / `PatternSpace` / `PatternDouble` trước `SetHatchPattern` → `eInvalidInput`** (cả với `UserDefined "_USER"`; đo trong AutoCAD 2021). Thứ tự chạy được:
  `SetHatchPattern` → khoảng cách, nét đôi, góc → `SetHatchPattern` lần nữa cho hình dựng lại. Vì lỗi này mặt bằng lát sàn / trần từng không có ô gạch mà chỉ ghi log.
- 2026-12-24 — **WPF `DrawingContext.PushOpacity`** tạo một lớp vẽ tạm: trên giao diện sáng nền quanh hình lệch màu một chút và vẽ chậm hơn. Muốn mờ thì pha alpha vào brush.
- 2026-12-24 — **Người máy rê chuột lên bảng WPF**: gửi sự kiện `MouseEnter` không bật `IsMouseOver` (nút ẩn trong thẻ không hiện). Gọi `MouseDevice.ChangeMouseOver(phần tử, thời điểm)` bằng reflection thì
  đúng như chuột thật (đầu dò robot, `VirtualHands.Hover`). Gõ chữ vào dòng lệnh: chữ hoa gửi dạng `WM_CHAR`, chữ thường dạng phím thì sai thứ tự — có chữ hoa / dấu thì gửi cả chuỗi dạng chữ.
- 2026-12-24 — **ERASE một polyline là biên của hatch liên kết**: AutoCAD báo `ObjectModified` cho polyline VỪA XÓA một lần nữa SAU `CommandEnded` (gỡ liên kết hatch). Bộ gộp UNDO (`EditSync`, Core `UndoGroups`)
  coi đó là thay đổi ngoài lệnh nên quên nhóm → Ctrl+Z một lần chỉ trả hatch, thiếu nét viền. Từ `CommandEnded` tới lần rảnh kế: mọi thay đổi trên `Curve`, `Hatch`, `MLeader` là đuôi của chính lệnh đó.
- 2026-12-24 — **EXPLODE chép XData của polyline sang từng LINE / ARC**: bộ theo dõi nhận nhầm mảnh vỡ là đối tượng của tool và gửi đồng bộ sau mỗi lần sửa. Gặp LINE / ARC mang dấu của tool → gỡ dấu một
  lần (`SectionSync.IsDebris`).
- 2026-12-24 — **Đối tượng phụ thêm sau OOPS / COPY nằm trên cùng** (hatch, lớp trát che nét viền) → sắp lại bằng `DrawOrderTable` trong cùng lần đồng bộ (`SectionWriter.Order`).
- 2026-12-24 — **AutoCAD bỏ qua tin nhắn chuột gửi tới khung vẽ khi cửa sổ chính chưa từng được kích hoạt** (mở lúc người dùng đang ở ứng dụng khác, Windows không cho lên trước): lệnh vẫn chạy nhưng rê / bấm không
  ăn. Từ ngoài không đánh thức được mà không giành cửa sổ; trong tiến trình thì gửi `WM_ACTIVATEAPP`, `WM_NCACTIVATE`, `WM_ACTIVATE` cho chính cửa sổ chính rồi `SetFocus` khung vẽ (đầu dò robot,
  `VirtualHands.Wake`). Biết chuột có ăn hay không: đếm sự kiện `Editor.PointMonitor`.
- 2026-12-28 — **WPF: đổi giao diện sáng / tối không gọi lại `OnRender`** của phần tử lấy màu chữ thừa hưởng (brush `Tpa.*` chỉ đổi `Color` bên trong, phần tử con không được báo). Màu tự tính lúc vẽ rồi giữ (vd. nét
  phụ nhạt hơn) sẽ kẹt màu cũ và chìm vào nền. Brush phụ phải là binding tới `Color` của brush gốc + `Opacity` (`ToolIconView.Fade`). Thử bằng cách đổi giao diện khi bảng ĐANG MỞ, không chỉ mở sẵn ở giao diện đó.
- 2026-12-28 — **Số vừa gõ tới jig sau Enter vài tin nhắn**: `WM_MOUSEMOVE` chen vào đúng lúc đó mà xóa cờ "vừa gõ" thì số bị nắn như điểm rê (gõ 4000 ra 4015). Dùng Core `TypedPoint` (giữ cờ 400 ms sau Enter).
  Hàm nghe `PreTranslateMessage` phải bỏ qua tin nhắn đã `Handled`: nơi khác giữ lại rồi, AutoCAD không nhận. Thử bằng bước `rung co` của robot (`go-so-rung-tay`).
