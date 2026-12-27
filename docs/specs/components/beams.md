# Dầm (R3b)

Module `TPArch.Module.Components`, tab **Cấu kiện** (mục Dầm). Core `TPArch.Core.Components/Beams.cs`. Phạm vi: dầm kiến trúc trên mặt
bằng + khối lượng. KHÔNG bố trí thép, KHÔNG tính kết cấu.

## Kiểu dầm

| Trường | Ý nghĩa |
| --- | --- |
| Mã | DM220x400… — tự đề xuất theo b × h (`BeamRules.NextCode`), trùng thì -2, -3 |
| Mô tả | Tự do |
| b, h | mm; h là chiều cao toàn dầm (gồm sàn) |
| Bê tông | Mác (B20…) |

- NOD `TPA_BEAMTYPES` (`tpa.beamtypes` v1). Chưa lưu → bộ tiết diện thông dụng nhà ở, bước 50 mm (người dùng chốt 07/11): DM200x300, DM200x400, DM250x400, DM250x500, DM300x600 (Id `bt-default-…`).
- Bảng `TPA_BEAM_TYPES`: như bảng kiểu cột (danh sách + số dầm dùng, thông số, mặt cắt b × h). Lưu → dầm cùng kiểu vẽ lại + trim lại.

## Dữ liệu dầm (`tpa.beam` v1)

Id, Mark ("B/1-2" = trục B nhịp 1–2; rỗng nếu vẽ tự do), TypeId, X, Y (điểm đầu trục), Angle, Length, Offset (thân dầm dời khỏi trục,
dương = trái chiều vẽ), b, h, bê tông, LevelId, TopElevation (= cos sàn tầng trên khi TopByLevel), TopByLevel; `host` (G2b);
`bulge` (G5b — dầm cong: tan(góc quét / 4) của trục từ điểm đầu tới điểm cuối, dương = ngược chiều kim; không ghi khi 0 → dầm cũ y hệt,
không tăng version). Angle / Length vẫn là dây cung đầu → cuối. Chi tiết: spec `docs/specs/project/grid-v2.md` "Ghi chú G5b".

- BlockReference ĐẶT TẠI ĐIỂM ĐẦU, xoay theo hướng dầm, layer `beam` (MIRROR đổi chiều + đổi phía lệch).
- Mặt bằng: 4 cạnh thân dầm (2 mép + 2 nắp) NÉT ĐỨT `DASHED` (nạp từ acadiso.lin nếu thiếu), dài nét ≈ 3 mm giấy
  (LinetypeScale = 0,25 × tỷ lệ bản vẽ / LTSCALE). Nét nằm trên layer 0 + ByBlock → theo layer, màu của dầm (26/12); mỗi nét tool vẽ có dấu XData `TPA_NET_KHOI`: vẽ lại chỉ
  thay nét của tool, nét người dùng thêm trong khối còn nguyên.

## Trim chỗ giao (không lưu gì)

- Mỗi lần vẽ lại, cạnh của một dầm bị CẮT bỏ phần nằm trong (hoặc trên biên, sai số 0,5 mm) thân các dầm khác và tiết diện cột CÙNG TẦNG
  (`BeamRules.VisibleEdges`, Cyrus–Beck trên đa giác lồi). Kết quả: giao chữ T hở đúng bề rộng dầm nhánh, giao chữ X sạch, dầm liền nhịp
  không có nét nối, dầm vào cột dừng ở mặt cột.
- Trim lại (`BeamRenderer.RetrimAll`) sau: vẽ / sửa / xóa dầm, đặt / sửa / xóa cột, lưu kiểu cột / dầm, ⟳ — bằng lệnh tool hay lệnh AutoCAD. Chỉ dầm chạm chỗ cũ + chỗ mới của thứ
  vừa đổi mới tính lại; hình không khác thì khối không bị đụng tới (AGENTS 31, 33).

## Vẽ dầm

- `TPA_BEAM_DRAW`: bảng nhỏ "Vẽ dầm" (Kiểu, Lệch tim, ⇄ đổi phía, ⊏ bằng mặt = ± b/2). Bấm điểm đầu → điểm kế… mỗi đoạn một dầm, Enter
  xong. Điểm hút: giao trục + tâm cột trong bán kính max(500, 1,5 b) (cyan + tên); ngoài vùng hút dùng bắt điểm / F8 của AutoCAD.
  Tên dầm tự đặt khi hai đầu là giao trục cùng trục ("1-A" → "2-A" = "A/1-2"). Đoạn đã có dầm (trùng hai đầu) → bỏ qua.
  Từ khóa **L**ech (gõ lệch tim), **T**ruc (quét khung → mọi nhịp).
- `TPA_BEAM_GRID`: quét khung → dầm kiểu đang chọn trên mọi nhịp trục có HAI đầu trong khung (`BeamRules.GridSpans`), bỏ nhịp đã có dầm.

## Sửa dầm

- Bấm chọn một / nhiều dầm (không lẫn cột / tường) → bảng nhỏ "Dầm B/1-2": Kiểu (⚙), dòng thông tin (thông thủy, cos đỉnh / đáy, bê tông m³),
  Lệch tim (+ ⇄, ⊏), Dài (giữ điểm đầu), Xóa. Đổi ô = `TPA_BEAM_QUICKEDIT` cho mọi dầm đang chọn + trim lại, một bước UNDO.

## Sửa tự do bằng lệnh AutoCAD (AGENTS 29, 37 — 26/12)

| Người dùng làm | Kết quả |
| --- | --- |
| MOVE, COPY, ROTATE, MIRROR, cắt – dán | Dầm ở đúng chỗ; giao chữ T / X quanh chỗ cũ liền lại, chỗ mới cắt vào. Bản chép là dầm mới |
| Kéo **grip**: hai đầu, giữa | Đầu: dầm dài / ngắn / xoay theo, đầu kia đứng yên (dầm cong giữ độ cong); giữa: dời cả dầm |
| STRETCH trùm một đầu | Đầu đó đi theo; trùm cả hai → dời |
| SCALE | Bề rộng, dài đổi thật; chưa có kiểu cỡ đó → tự tạo |
| ERASE, WBLOCK | Dầm bị nó cắt liền lại ngay; OOPS → cắt lại |
| EXPLODE | Nét của người dùng; dầm cạnh đó liền lại ở lần vẽ lại sau |
| BEDIT: thêm nét | Nét thêm còn nguyên qua ⟳, đi theo dầm |
| BEDIT: kéo / xóa bớt nét dầm | Hình đó giữ tới khi chính dầm này đổi cỡ |
| Đổi layer, màu, kiểu nét, chữ thuộc tính | Giữ |

Grip + STRETCH: `ComponentGripOverrule`, luật kéo ở Core `ComponentStretch.Beam`.

## Khối lượng

- Dài thông thủy = trục dầm (đã lệch) trừ phần nằm trong cột cùng tầng. Bê tông = b × h × thông thủy; ván khuôn = (2h + b) × thông thủy.
  Chưa trừ sàn và giao dầm–dầm (R3c / R3d).

## Kiểm thử

- Core: `tests/TPArch.Core.Tests/Components/BeamTests.cs`.
- AutoCAD: `docs/user-guide/test-autocad-2021.md` mục F dòng 153–166 và mục "Cột, dầm, sàn sửa tự do"; robot `tu-do-cau-kien*.txt`.
