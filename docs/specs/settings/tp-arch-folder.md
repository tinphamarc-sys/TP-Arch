# Thư mục TP Arch + tab Thiết lập + bộ tiêu chuẩn chung

Trạng thái: **Đã chốt 16/12**, sửa **17/12** (người dùng trả lời từng câu trong chat — mục "Đã chốt" và "Sửa 17/12"). ADR-0031.

## Sửa 17/12 — hai nút Áp chuẩn · Bộ chuẩn (thay câu 6 và 7)

Người dùng: "gom chức năng nạp, tiêu chuẩn gốc, tiêu chuẩn khác, lưu vào cùng 1 nút, vì việc nạp lưu các bộ này ít dùng tới … cơ bản là vẫn dùng bộ tiêu chuẩn mặc định
(do người dùng tự soạn … lưu lại với tên tiêu chuẩn chung) … nút này sau khi hợp nhất sẽ nằm ở ngoài cùng (thay cho vị trí nút lưu và áp bản vẽ hiện tại), còn bên cạnh sẽ
thêm 1 nút có chức năng dùng để áp bộ chuẩn vào bản vẽ". Hỏi 4 câu + tên nút:

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| S1 | Lưu / đổi bộ thì bản vẽ có tự đổi? | **Không — bản vẽ CHỈ đổi khi bấm Áp chuẩn.** Bỏ tự đồng bộ các bản vẽ khác (`TPA_SETTINGS_SYNC`, bộ theo dõi sau lệnh) |
| S2 | Áp chuẩn lúc còn sửa chưa lưu thì áp gì? | **Chỉ áp bộ đã lưu** |
| S3 | Còn sửa chưa lưu mà bấm Áp chuẩn | **Hỏi**: Lưu và áp / Áp bản cũ / Hủy (thẻ ngay trên tab, không hộp thoại) |
| S4 | Nút gộp mở ra dạng gì | **Thẻ ngay trên tab** (dùng lại thẻ danh sách bộ); đầu tab còn đúng **2 nút** |
| S5 | Tên nút | **Áp chuẩn** · **Bộ chuẩn** (2 chữ — "Áp", "Bộ" nghe không chuyên nghiệp) |

```
Tiêu chuẩn                      [Áp chuẩn] [Bộ chuẩn]   ← icon; Bộ chuẩn sáng khi có sửa chưa lưu
┌ Bộ chuẩn ──────────────────────────────── ✕ ┐
│ [💾 Lưu (chính)]        [⟲ Gốc]              │  Lưu = ghi đè bộ đang dùng; Gốc = tiêu chuẩn gốc vào nháp
│ ▌Tiêu chuẩn chung                   ✎ 🗑     │  bấm = dùng bộ đó (chỉ đổi bộ, không đụng bản vẽ)
│  Công ty B                          ✎ 🗑     │
│ [Tên bộ mới…            ] [💾 Lưu mới]       │
└──────────────────────────────────────────────┘
```

- **Áp chuẩn** (`TPA_SETTINGS_APPLY`, icon con dấu): áp bộ ĐÃ LƯU lên bản vẽ đang mở — layer, chữ dim, ghi dấu `TPA_STANDARDS_STAMP`; một lệnh = một bước UNDO. Bản vẽ
  trước đó theo bộ / nội dung khác (dấu khác, kể cả bản vẽ chưa có dấu) → vẽ lại đối tượng (⟳ cả bản vẽ); dấu trùng → chỉ đặt lại layer / chữ dim. Còn sửa chưa lưu → thẻ hỏi
  "Lưu và áp" (ghi đè bộ đang dùng rồi áp, nút chính) / "Áp bản cũ" (áp bộ đã lưu, giữ nháp trên tab) / "Hủy". Nút ribbon "Áp chuẩn" cũng gọi lệnh này.
- **Bộ chuẩn** › Lưu / Lưu mới / bấm một bộ / Gốc / đổi tên / xóa: chỉ ghi file trong thư mục TP Arch, KHÔNG đụng bản vẽ. Lưu bấm được khi có sửa chưa lưu (hoặc chưa có bộ
  nào — lần đầu tạo "Tiêu chuẩn chung"). Đổi bộ → thông báo "bấm Áp chuẩn để đổi bản vẽ"; đổi thư mục TP Arch ở tab Thiết lập cũng vậy.
- Bảng Loại cửa / Ký hiệu tag (bảng riêng, có nút lưu của nó) vẫn ghi vào bộ chung VÀ áp ngay lên bản vẽ đang mở như trước.
- Bỏ: lệnh `TPA_SETTINGS_SYNC`, bộ theo dõi `StandardsSyncWatcher`, `EditSync.LastCommandChanged`. Giới hạn "Ctrl+Z sau Lưu / Nạp" không còn (Lưu / Nạp không đụng bản vẽ).

## Người dùng yêu cầu (16/12)

"Đổi tên nút bánh răng thành tên Thiết lập, trong này sẽ có nơi hiệu chỉnh đường dẫn chứa folder tổng thể tool TP Arch của người dùng … đường dẫn chỉ cần chỉ tới
tên folder thư mục tổng của TP Arch (thư mục này như 1 bộ lưu cá nhân của người dùng với tool, lưu folder này trên Google Drive hoặc chỉ cần copy cả folder này qua máy
khác có tool, vào thiết lập dẫn vào folder là tool có thể nhận có dữ liệu, thư viện bên trong) … bấm vào icon lưu thì các thông tin trên tab tiêu chuẩn sẽ được lưu lại vào
thư mục, thêm một nút cạnh nút lưu là nút load, để có thể load các bộ tiêu chuẩn khác đã được tôi lưu trước đó".

## Đã chốt

| # | Câu hỏi | Chốt |
| --- | --- | --- |
| 1 | Xếp bên trong thư mục | 3 nhánh **Thư viện / Tiêu chuẩn / Mẫu**, tên **có dấu** (+ nhánh Thiết lập ở câu 7) |
| 2 | Thư viện cũ trong `%AppData%\TPArch` (lưới, cao độ, dự án, triển khai, ký hiệu, nội thất, hatch) | **Chuyển hết luôn** — lần đầu tự chép vào, không xóa bản cũ |
| 3 | Chưa chọn / đổi thư mục | Lần đầu tự tạo `Documents\TP Arch` + chép cái đang có. Đổi sang thư mục **đã có** dữ liệu TP Arch → dùng luôn; thư mục **trống** → hỏi có chép dữ liệu hiện tại sang không. Không bao giờ xóa thư mục cũ |
| 4 | Tiêu chuẩn lưu ở đâu | Người dùng: "từ giờ thông tin của bảng trong tool chỉ nhận đúng 1 đường dẫn được chọn làm thiết lập chung, mở ở bất cứ dự án nào thì tool cũng là độc lập, không lưu riêng từng dự án nữa" → **MỘT bộ tiêu chuẩn chung** trong thư mục TP Arch cho mọi bản vẽ |
| 5 | Bản vẽ cũ có tiêu chuẩn riêng bên trong | **Bỏ qua** (không đọc, không báo) |
| 6 | Nút Lưu / Load | 💾 **ghi đè bộ đang dùng**; 📂 **danh sách bộ** trong `Tiêu chuẩn\`: bấm = dùng bộ đó, ô "Lưu thành bộ mới", đổi tên, xóa. **Không** hiện tên bộ trên tab chính |
| 7 | Bộ chung đổi → bản vẽ cập nhật khi nào | **Bản vẽ đang mở: ngay** (như nút Lưu cũ, Ctrl+Z lùi được). **Bản khác: lần đầu tool vẽ / cập nhật vào** (không sửa file chỉ vì mở ra xem) |
| 8 | Tab bánh răng | Tên **Thiết lập**: khối **THƯ MỤC TP ARCH** trên cùng, khối **PHIÊN BẢN** (nội dung Trợ giúp cũ) giữ bên dưới. Thư viện cửa bỏ ô chọn thư mục riêng |
| 9 | Thiết lập cá nhân nào theo thư mục | **Tất cả**: phím tắt / gõ tắt, thông số lệnh, lựa chọn lần trước, giao diện, vị trí panel |

## Cây thư mục

```
TP Arch\                         ← người dùng chọn (mặc định Documents\TP Arch)
├─ tparch.json                   ← dấu nhận thư mục + bộ tiêu chuẩn đang dùng
├─ Thư viện\
│  ├─ Cửa\                       ← TP_Doors cũ: 1 Mat bang · 2 Mat dung · 3 Mat cat · 4 Bo cua · _Block
│  ├─ Ký hiệu\                   ← ký hiệu cos, tag, hướng nhìn / trích đoạn (.json + .dwg)
│  ├─ Nội thất\
│  └─ Hatch\                     ← mẫu .pat người dùng thêm
├─ Tiêu chuẩn\                   ← <tên bộ>.json (ProjectSettings, có schemaVersion)
├─ Mẫu\
│  ├─ Lưới trục\  ├─ Cao độ\  ├─ Triển khai\
│  └─ Dự án\  (+ Sao lưu\)       ← template .tpaproj
└─ Thiết lập\                    ← state.json, ui.json, commands.json, shortcuts.json, recent-folder.txt
```

Ở lại từng máy (không phải dữ liệu người dùng): `%AppData%\TPArch\root.txt` (đường dẫn thư mục TP Arch — thứ duy nhất phải biết trước khi tìm được thư mục),
bộ nhớ đệm thư viện cửa `door-library-cache.json` (đường dẫn tuyệt đối của máy), `thu-song-song.txt` (script thử), nhật ký lỗi, gói cập nhật.

Tên thư mục có dấu: tool tìm thư mục con theo tên đã chuẩn hóa Unicode (dựng / tổ hợp) — thư mục tạo trên máy khác (macOS, Google Drive) vẫn nhận.

## Hành vi

### Thư mục

- `TpaFolder` (Core `Persistence`) giữ đường dẫn; mọi kho (ToolState, ShellPreferences, phím tắt, thông số lệnh, thư viện, mẫu) đọc đường dẫn qua đây, không tự ghép `%AppData%`.
- Lần đầu (chưa có `root.txt`): dùng `Documents\TP Arch`; thư mục chưa có dữ liệu → tạo cây + chép dữ liệu cũ (`%AppData%\TPArch\…`, thư viện cửa ở chỗ đang chọn
  `walls.doorLibrary.root` hoặc `Documents\TP_Doors`). Chép **không ghi đè** file đã có ở đích; nguồn giữ nguyên.
- Đổi thư mục (tab Thiết lập, nút 📁): thư mục có `tparch.json` hoặc một nhánh đã biết → dùng luôn; thư mục trống → dòng hỏi ngay trong tab "Thư mục trống — chép dữ liệu
  hiện tại sang?" [Chép] [Không chép] [Hủy]. Đổi xong: thư viện / mẫu / tiêu chuẩn / lựa chọn lần trước / phím tắt nạp lại ngay; giao diện sáng-tối và chỗ đặt palette theo
  thư mục mới từ lần mở AutoCAD sau. Bản vẽ đang mở cập nhật theo bộ tiêu chuẩn của thư mục mới (như Load).
- Thư mục không mở được (ổ Google Drive chưa chạy, ổ USB rút): khối Thư mục báo đỏ, một thông báo lúc mở AutoCAD; tool vẫn chạy với tiêu chuẩn gốc của tool, thư viện trống,
  thay đổi trong phiên không ghi được. Không tự tạo lại thư mục ở chỗ khác.

### Tiêu chuẩn

- Bộ đang dùng = `Tiêu chuẩn\<tên>.json`, tên ghi trong `tparch.json`. Chưa có bộ nào → dùng tiêu chuẩn gốc của tool (`standards/*.json`); lần Lưu đầu tạo bộ **"Tiêu chuẩn chung"**.
- Mọi chỗ đọc tiêu chuẩn (`ISettingsService.GetCurrent`) trả về bộ chung — không đọc `TPA_SETTINGS` trong bản vẽ nữa (câu 5). Bộ nhớ đệm trong phiên; file đổi bên ngoài
  (máy khác ghi qua Google Drive) → đọc lại khi ngày sửa file đổi (kiểm tối đa 2 giây / lần).
- **Từ 17/12 các mục Lưu / Load / Gốc / Bản vẽ khác dưới đây theo mục "Sửa 17/12" ở đầu file** (Lưu / Nạp không áp lên bản vẽ; bỏ tự đồng bộ) — giữ lại để biết lịch sử.
- 💾 Lưu (`TPA_SETTINGS_SAVE`): kiểm hợp lệ → ghi file bộ (ghi file tạm rồi thay) → áp lên bản vẽ đang mở như trước (layer, chữ dim, vẽ lại khi đổi thật) + ghi dấu bộ đã áp.
- 📂 Load: mở thẻ "Bộ tiêu chuẩn" ngay trên tab (không cửa sổ nổi; sắp theo tên, bộ đang dùng sáng màu nhấn). Bấm một bộ → `TPA_SETTINGS_LOAD` đổi bộ đang dùng + áp lên bản vẽ đang mở. Ô "Lưu thành bộ mới" (tên + Enter)
  chép bản nháp đang có trên tab thành bộ mới rồi dùng nó. ✎ đổi tên, 🗑 xóa (bộ đang dùng không xóa được; xóa = vào Thùng rác Windows).
  Bản nháp chưa lưu: bấm lại bộ đang dùng = bỏ nháp, nạp lại bộ; bấm bộ khác = vẫn đổi, báo nháp bị bỏ.
- ⟲ Gốc: nạp tiêu chuẩn gốc của tool vào bản nháp (icon Lưu sáng, thông báo nhỏ) — chưa ghi gì; bấm Lưu mới ghi đè bộ đang dùng. Không còn hỏi Có / Không ở dòng lệnh.
- Bảng Loại cửa / Ký hiệu tag ghi thẳng vào bộ chung (trước ghi vào bản vẽ).
- Nạp template / gói dự án có nhóm ⚙ Tiêu chuẩn → ghi đè bộ đang dùng (`SaveShared`; như bấm Lưu), không ghi `TPA_SETTINGS` vào bản vẽ.
- **Bản vẽ khác** (câu 7): mỗi bản vẽ ghi dấu bộ đã áp (`TPA_STANDARDS_STAMP` trong NOD: tên + dấu nội dung). Một lệnh TP-Arch chạy xong trên bản vẽ mà dấu khác bộ chung
  → lệnh theo sau `TPA_SETTINGS_SYNC` (qua `EditSync.SendFollowUp`, Ctrl+Z lùi chung với lệnh vừa chạy) áp layer + chữ dim + ghi dấu. Chỉ sau lệnh TP-Arch
  ĐÃ đổi bản vẽ (`EditSync.LastCommandChanged`); lệnh chỉ đổi giao diện (palette, chọn…) và mở / xem bản vẽ không ghi gì. Dấu đọc một lần lúc rảnh, nhớ theo bản vẽ (U / UNDO / REDO xóa nhớ).
- Giới hạn đã biết: Ctrl+Z sau Lưu / Nạp chỉ lùi BẢN VẼ (file bộ giữ bản mới) → lệnh TP-Arch kế tiếp áp lại bộ; gói chia sẻ dự án vẫn mang `TPA_SETTINGS` (thừa, không hại);
  đổi thư mục: giao diện (sáng / tối, chỗ palette) theo thư mục mới sau khi mở lại AutoCAD; chép dữ liệu sang thư mục mới chạy liền một lần (chưa có thanh tiến trình).
- Bản vẽ cũ / gói dự án vẫn có thể mang `TPA_SETTINGS` — tool không đọc; không xóa (đối tác / bản cũ của tool vẫn thấy).

### Tab Thiết lập

```
⚙ Thiết lập
THƯ MỤC TP ARCH ─────────────────────── ▾
[ G:\My Drive\TP Arch              ] [📁] [↗]
Cửa 42 mẫu · Tiêu chuẩn 3 bộ · Lưới 5 · Cao độ 2 · Ký hiệu 12      (chữ mờ)
(dòng hỏi khi thư mục trống / dòng đỏ khi không mở được)

PHIÊN BẢN ────────────────────────────── ▾
(nội dung tab Trợ giúp cũ: phiên bản, cập nhật, có gì mới, module, nhật ký)
```

- 📁 chọn thư mục (mở sẵn ở thư mục đang dùng); ↗ mở thư mục trong Explorer. Ô đường dẫn chỉ đọc (đổi bằng 📁 để đi qua bước kiểm / hỏi chép).
- Bảng Thư viện cửa: bỏ nút đổi thư mục, giữ đường dẫn mờ + nút mở thư mục.

## Ca thử (F)

Xem `docs/user-guide/test-autocad-2021.md` F 1826–1838.
