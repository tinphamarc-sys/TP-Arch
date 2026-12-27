using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Dim người dùng bắt điểm vào nét tool vẽ (góc tường…): AutoCAD nhớ SỐ THỨ TỰ cạnh của polyline, không nhớ "góc nào". Tool sửa hình nét mà góc đó đổi số thứ tự (cửa mới chia tường) thì dim
    /// nhảy sang góc khác → gỡ liên kết của đúng các dim đó trước khi sửa (như DIMDISASSOCIATE): dim đứng yên chỗ người dùng đặt; dim bám góc còn đúng số vẫn chạy theo tường.
    /// </summary>
    public static class DimensionLinks
    {
        /// <summary>Điểm của dim cách đỉnh / cạnh không quá mức này (mm) → dim bám chỗ đó.</summary>
        private const double Reach = 0.05;

        /// <param name="same">Đỉnh thứ i sau khi sửa vẫn là góc đó (Core <c>WallRegionReuse.SameCorners</c>).</param>
        /// <returns>Số dim đã gỡ liên kết.</returns>
        public static int Loosen(Transaction tr, Polyline line, IReadOnlyList<bool> same)
        {
            if (tr is null)
            {
                throw new ArgumentNullException(nameof(tr));
            }

            if (line is null || same is null || same.All(s => s))
            {
                return 0;
            }

            List<ObjectId> links;
            using (ObjectIdCollection reactors = line.GetPersistentReactorIds())
            {
                links = reactors.Cast<ObjectId>().Where(id => !id.IsNull && !id.IsErased && id.ObjectClass.Name == "AcDbDimAssoc").ToList();
            }

            int count = 0;
            foreach (ObjectId id in links)
            {
                DBObject link = tr.GetObject(id, OpenMode.ForRead);
                if (Owner(tr, link) is Dimension dimension && Points(dimension) is Point3d[] points && points.All(p => Stays(line, p, same)))
                {
                    continue;
                }

                tr.GetObject(id, OpenMode.ForWrite, false, true).Erase();
                count++;
            }

            return count;
        }

        /// <summary>Dim giữ bản ghi liên kết (bản ghi nằm trong từ điển mở rộng của dim).</summary>
        private static DBObject? Owner(Transaction tr, DBObject link)
        {
            ObjectId id = link.OwnerId;
            for (int depth = 0; depth < 3 && !id.IsNull && !id.IsErased; depth++)
            {
                DBObject owner = tr.GetObject(id, OpenMode.ForRead);
                if (owner is Dimension)
                {
                    return owner;
                }

                id = owner.OwnerId;
            }

            return null;
        }

        /// <summary>Các điểm đo của dim; loại dim khác → null (không biết bám đâu).</summary>
        private static Point3d[]? Points(Dimension dimension)
        {
            switch (dimension)
            {
                case RotatedDimension rotated:
                    return new[] { rotated.XLine1Point, rotated.XLine2Point };
                case AlignedDimension aligned:
                    return new[] { aligned.XLine1Point, aligned.XLine2Point };
                case OrdinateDimension ordinate:
                    return new[] { ordinate.DefiningPoint };
                case Point3AngularDimension angle:
                    return new[] { angle.XLine1Point, angle.XLine2Point, angle.CenterPoint };
                case LineAngularDimension2 lines:
                    return new[] { lines.XLine1Start, lines.XLine1End, lines.XLine2Start, lines.XLine2End };
                default:
                    return null;
            }
        }

        /// <summary>Điểm đo không nằm trên nét này, hoặc nằm ở đỉnh / cạnh không đổi số thứ tự.</summary>
        private static bool Stays(Polyline line, Point3d point, IReadOnlyList<bool> same)
        {
            int n = line.NumberOfVertices;
            for (int i = 0; i < n; i++)
            {
                if (Flat(line.GetPoint3dAt(i)).DistanceTo(Flat(point)) <= Reach)
                {
                    return i < same.Count && same[i];
                }
            }

            for (int i = 0; i < (line.Closed ? n : n - 1); i++)
            {
                if (line.GetBulgeAt(i) == 0 && new LineSegment3d(Flat(line.GetPoint3dAt(i)), Flat(line.GetPoint3dAt((i + 1) % n))).GetDistanceTo(Flat(point)) <= Reach)
                {
                    return i < same.Count && same[i] && (i + 1) % n < same.Count && same[(i + 1) % n];
                }
            }

            return true;
        }

        private static Point3d Flat(Point3d p) => new Point3d(p.X, p.Y, 0);
    }
}
