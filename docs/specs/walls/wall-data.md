# Dữ liệu tường (Wall)

Trạng thái: Đã duyệt · Giai đoạn: P1 · Code: `src/Core/TPArch.Core/Walls/`

## Quyết định

- Một **Wall = một đường đa đoạn** (vẽ liên tục / một polyline). Góc trong cùng một tường nối vát (miter) tự động.
  Khối lượng tính cả tường và từng đoạn (để Excel liệt kê "(tiếp)" ở P4).
- Kiểu dữ liệu nằm trong Core (thuần, có test) thay vì `Domain/` của module, để module Components, thống kê, 3D dùng chung.
- Trên bản vẽ: một **BlockReference ẩn danh** (`*U`) trên layer mép tường, chứa nét tim, mép, nắp đầu, nét trát, hatch.
  Dữ liệu JSON nằm trong Extension Dictionary của BlockReference (`TPA_DATA`, ADR-0002).
- P1 chỉ đoạn thẳng. **G5 (27/10)**: đoạn cung = `bulge` ≠ 0 (tan(góc quét / 4), dương = ngược chiều kim, tâm bên trái đường vẽ) — xem spec
  `docs/specs/project/grid-v2.md` "Ghi chú G5a". Không đổi cấu trúc dữ liệu (trường `bulge` có từ P1) → không tăng version.

## `DataEnvelope("tpa.wall", 1)`

```
Wall {
  id: "guid", name: "T", nameLocked: false,
  materialId: "brick-fired", hatch: true,
  thickness: 110, justification: "left" | "center" | "right",   // đường người dùng vẽ là mép trái / tim / mép phải
  heightMode: "auto" | "manual", height: 3200,                     // height = giá trị đã tính khi vẽ / áp dụng lại
  baseElevation: 0,
  closed: false, path: [ { x, y, bulge } ],                        // bulge của đoạn tới đỉnh sau; 0 = thẳng (cung từ G5)
  finishes: { left, right, top, bottom: { type: "none" | "inner" | "outer", thickness: 15, fullHeight: true, height: 0 } },
  openings: [],                                                    // P2
  joins: {...}, noJoin: false, axisOffset: 0,                      // P2b (wall-joins.md, wall-edit.md)
  levelId: "",                                                     // P2c-3: tầng của tường
  typeId: "",                                                      // R2a: kiểu tường (wall-types.md); rỗng = tường cũ
  shared: [ { id, end: "start" | "end", path: [ { x, y } ], last } ]  // 26/12: đầu này cắt hở ở vách chung, path = đoạn đã bỏ (wall-loose.md "Vách chung"); không có = không ghi
}
```

Trái / phải tính theo chiều vẽ (đi từ điểm đầu tới điểm cuối, tay trái là "trái").

## Hợp lệ

Dày > 0, cao > 0, ≥ 2 điểm khác nhau (bỏ điểm trùng liên tiếp), tường kín cần ≥ 3 điểm; trát: dày ≥ 0, cao ≥ 0.
