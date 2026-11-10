# 2026-11-10 — Claude Code — Tường nét rời (polyline kín + hatch) — spec

Nhánh `claude/tuong-net-roi` (tách từ `claude/thu-song-song`).

## Việc
- Người dùng: "tường vẽ ra từ tool sẽ là nét polyline kín và hatch, để người dùng không có tool vẫn chỉnh tường dễ dàng — block att như hiện tại rất khó điều chỉnh".
- Hỏi từng câu (AGENTS.md): (1) mỗi lớp một polyline + hatch liên kết; (2) đối tác sửa → hiểu lại thành tường; (3) **gộp tường cùng vật liệu** (người dùng chọn, không
  theo đề xuất "mỗi tường riêng"); (4) vùng gộp bị sửa → dò cạnh → tường; (5) thông số chỉ sửa bằng tool.
- Viết ADR-0021 + spec `docs/specs/walls/wall-loose.md` (chặng W1–W5), dòng W trong plan, glossary. Chưa code — chờ người dùng duyệt kế hoạch.

## Ghi chú cho phiên sau
- Gộp đa giác viết trong Core (không có sẵn; `PolygonClip` chỉ cắt chữ nhật) — dựa vào việc đa giác tường sau `WallJoiner` chỉ chạm cạnh. Cung: chia đoạn + `ArcFit`.
- Phạm vi đổi rất rộng (mọi chỗ coi tường = BlockReference) — xem mục "Hệ quả" ADR-0021.
