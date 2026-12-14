using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Điểm kéo hai đầu trục cos ở MÉP NGOÀI ký hiệu cos (người dùng 14/12: "dời nét đứt cam cũng như điểm kéo của 2 đầu trục ra bằng mép ngoài của kí hiệu"): nét trục cos (Polyline
    /// mang dấu XData <see cref="LevelAxes.CarrierApp"/> — bộ lọc XData, Polyline khác không mở gì) có ba grip: hai đầu (dời ra ngoài đúng phần ký hiệu thò ra, đầu không ký hiệu = đầu
    /// nét) + giữa nét. Kéo grip đầu = kéo ĐỈNH đầu đó cùng khoảng (nét dài / ngắn như kéo grip đỉnh); grip giữa = dời cả nét. Sau lệnh grip, bộ đồng bộ cũ (<see cref="LevelAxisSync"/>)
    /// lo đầu thẳng hàng chạy theo, ký hiệu theo đầu nét — không đổi gì ở đó.
    /// </summary>
    internal sealed class LevelGripOverrule : GripOverrule
    {
        private bool _registered;

        public void Register()
        {
            if (_registered)
            {
                return;
            }

            SetXDataFilter(LevelAxes.CarrierApp);
            AddOverrule(RXObject.GetClass(typeof(Polyline)), this, false);
            Overruling = true;
            _registered = true;
        }

        public void Unregister()
        {
            if (!_registered)
            {
                return;
            }

            _registered = false;
            try
            {
                RemoveOverrule(RXObject.GetClass(typeof(Polyline)), this);
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        public override void GetGripPoints(Entity entity, GripDataCollection grips, double curViewUnitSize, int gripSize, Vector3d curViewDir, GetGripPointsFlags bitFlags)
        {
            if (!(entity is Polyline line) || line.NumberOfVertices != 2 || !(Ends(line) is LevelAxisEnds ends))
            {
                base.GetGripPoints(entity, grips, curViewUnitSize, gripSize, curViewDir, bitFlags);
                return;
            }

            double z = line.Elevation;
            Vector2 a = ends.Line.Start, b = ends.Line.End;
            grips.Add(new LevelGrip(LevelGripKind.Start, ends.Grip(false), a, b, z));
            grips.Add(new LevelGrip(LevelGripKind.End, ends.Grip(true), a, b, z));
            grips.Add(new LevelGrip(LevelGripKind.Body, (a + b) / 2, a, b, z));
        }

        public override void MoveGripPointsAt(Entity entity, GripDataCollection grips, Vector3d offset, MoveGripPointsFlags bitFlags)
        {
            List<LevelGrip> ours = grips.OfType<LevelGrip>().ToList();
            if (ours.Count == 0 || !(entity is Polyline line) || line.NumberOfVertices != 2)
            {
                base.MoveGripPointsAt(entity, grips, offset, bitFlags);
                return;
            }

            var shift = new Vector2(offset.X, offset.Y);
            LevelGrip first = ours[0];
            bool start = ours.Any(g => g.Kind != LevelGripKind.End);
            bool end = ours.Any(g => g.Kind != LevelGripKind.Start);
            // Đỉnh mới = đỉnh LÚC BẮT ĐẦU kéo + khoảng kéo (AutoCAD gọi nhiều lần trong lúc rê với khoảng tính từ chỗ bắt đầu).
            line.SetPointAt(0, Point(start ? first.Start + shift : first.Start));
            line.SetPointAt(1, Point(end ? first.End + shift : first.End));
        }

        /// <summary>Hai đầu + phần ký hiệu thò ra của nét trục cos; không đọc được dữ liệu → null (grip thường của Polyline).</summary>
        private static LevelAxisEnds? Ends(Polyline line)
        {
            if (line.Database is null || line.ObjectId.IsNull || line.ExtensionDictionary.IsNull)
            {
                return null;
            }

            try
            {
                using (Transaction tr = line.Database.TransactionManager.StartOpenCloseTransaction())
                {
                    LevelAxisEnds? ends = LevelAxes.TryRead(tr, line) is LevelAxis axis ? LevelAxes.EndsOf(tr, line, axis) : null;
                    tr.Commit();
                    return ends;
                }
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static Point2d Point(Vector2 p) => new Point2d(p.X, p.Y);

        private enum LevelGripKind
        {
            Start,
            End,
            Body,
        }

        private sealed class LevelGrip : GripData
        {
            public LevelGrip(LevelGripKind kind, Vector2 shown, Vector2 start, Vector2 end, double z)
            {
                Kind = kind;
                Start = start;
                End = end;
                GripPoint = new Point3d(shown.X, shown.Y, z);
            }

            public LevelGripKind Kind { get; }

            /// <summary>Hai đỉnh của nét lúc lấy grip.</summary>
            public Vector2 Start { get; }

            public Vector2 End { get; }
        }
    }
}
