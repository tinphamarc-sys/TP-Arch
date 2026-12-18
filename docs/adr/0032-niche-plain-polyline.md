# ADR-0032: Hốc tường là polyline thường, tường chứa nó tự khoét

Trạng thái: Chấp nhận (2026-12-18, lượt 6 — thay bản "block đứng riêng" cùng ngày sau khi người dùng thử: "hốc tường tool vẽ ra là nét polyline thường, không phải là block,
phần hốc tường đang bị lỗi lòi ra chút"; spec `docs/specs/walls/niche.md` mục "Bản đã code — lượt 6").

## Bối cảnh

Bản trước: mọi hốc = block `TPA_HOC_…` chứa wipeout che quá mặt tường 20 mm. Thử trong AutoCAD: vùng che lòi ra ngoài mặt tường, người dùng không muốn block. Người dùng chọn
"Polyline thường" và với tường nét CAD: "chọn 1 (cắt nét mặt tường), nhưng tool tự trim hatch tường luôn".

## Quyết định

1. Mỗi hốc = MỘT polyline kín layer nét thấy (đỉnh đầu → đỉnh cuối = hai mép miệng, cạnh khép = miệng), dữ liệu `WallNiche` (`tpa.niche` v1, trường mới `host`) trong từ điển
   + vân tay `BimKinds.Niche` + dấu XData `TPA_HOC` (handle lúc ghi, mã, chỗ gắn, chỗ đã cắt nét, nét cắt / vùng che đã vẽ, hatch đã khoét + vòng khoét) — đọc được cả khi
   polyline đã bị xóa.
2. Hình hốc = chính hình polyline (`NicheRules.FromOutline`): MOVE / ROTATE / MIRROR / grip là hốc theo; bản COPY (handle khác lúc ghi) thành hốc riêng.
3. Chỗ gắn (`NicheHosts`), tìm lại mỗi lần ghi: tường TP-Arch → `WallRenderer` gắn hốc LÚC TÍNH (`NicheRules.Attach`, không ghi vào dữ liệu tường) nên tường tự khoét mép +
   hatch + vữa; nét CAD (Line / Polyline thường) → cắt nét mặt tường ở miệng hốc, nét cắt quanh hốc cùng thuộc tính nét mặt tường (dấu `TPA_HOC_CAT`), thêm vòng khoét vào hatch
   tường CAD; nét trong xref / block → vùng che VỪA KHÍT hốc; không có tường → chỉ polyline.
4. Dời / sửa / xóa hốc (lệnh AutoCAD → `TPA_NICHE_SYNC_AUTO` qua EditSync, hoặc mini panel) → trả nét / hatch chỗ cũ như cũ rồi làm lại chỗ mới, CÙNG một giao dịch.
5. Hình triển khai / mặt cắt / mặt đứng công trình đọc mọi polyline hốc, gắn vào bản chép tường (`SectionSolids.FromWallWithNiches`, `RoomDeployLayout`).

## Hệ quả

- Không còn block / wipeout cho tường tool và nét CAD → hết "lòi ra"; đối tác thấy polyline thường, sửa tự do.
- Tool sửa nét mặt tường và hatch CAD của người dùng (cắt / nối lại) — chỉ ở đúng miệng hốc, nhớ trong XData để trả lại; người dùng sửa nét đó bằng tay thì tool không nối được →
  để nguyên.
- Hatch CAD liên kết bị bỏ liên kết khi khoét (AutoCAD không giữ liên kết khi thêm vòng tay).
- Hốc không đi theo khi dời tường (khác cửa); bản vẽ thử của bản block trước phải đặt lại hốc.
