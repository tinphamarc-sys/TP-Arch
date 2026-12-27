using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Tường + cửa của bản vẽ cho MỘT lần chạy lệnh vẽ chỉ trần / len: đọc khi cần, giữ tới hết lệnh (trong lệnh vẽ tường không đổi; người dùng bấm P qua nhiều phòng liền — file có xref
    /// đọc mỗi lần ~0,4 s, AGENTS mục 33).
    /// </summary>
    internal sealed class DrawWalls
    {
        private readonly Database _db;
        private List<Wall>? _walls;
        private List<SkirtingGap>? _gaps;
        private (List<Segment2> Lines, double Extend)? _faces;

        public DrawWalls(Database db)
        {
            _db = db;
        }

        /// <summary>Khúc cửa đi len phải dừng: cửa trên tường tool (kể cả tường trong xref) + cửa tool đặt trên tường chỉ là nét CAD (cửa tự do).</summary>
        public List<SkirtingGap> DoorGaps(Transaction tr) => _gaps ??= SkirtingRules.DoorGaps(Walls(tr).Concat(FreeDoorWalls(tr, _db)));

        /// <summary>Biên phòng theo mặt tường tool cùng tầng đang vẽ — đúng biên mà Đặt phòng lấy; tường tool không khép quanh điểm → null.</summary>
        public List<Vector2>? Boundary(Transaction tr, Vector2 point)
        {
            _faces ??= RoomRenderer.FaceLines(tr, _db, InteriorRuntime.CurrentLevel().Id, Walls(tr));
            return _faces.Value.Lines.Count > 0 ? RoomRules.FindBoundary(_faces.Value.Lines, _faces.Value.Extend, point) : null;
        }

        private List<Wall> Walls(Transaction tr) => _walls ??= RoomRenderer.AllWalls(tr, _db);

        private static IEnumerable<Wall> FreeDoorWalls(Transaction tr, Database db) => FreeDoorEntities.All(tr, db).Where(d => FreeDoors.IsPlan(d.Door))
            .Select(d => FreeDoorEntities.PlacedWall((BlockReference)tr.GetObject(d.Id, OpenMode.ForRead), d.Door));
    }
}
