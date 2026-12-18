using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Walls
{
    /// <summary>
    /// Đọc HỐC TƯỜNG (spec walls/niche.md): block hốc tool đứng riêng (<c>TPA_HOC_…</c>), dữ liệu <see cref="NicheStorage"/> trên chính bản chèn; chỗ đặt = bản chèn (dời / xoay /
    /// lật bằng lệnh AutoCAD là hốc theo). Chỉ đọc — dùng chung cho module Tường (vẽ / mini panel) và module Dự án (mặt bằng / mặt cắt / mặt đứng triển khai).
    /// </summary>
    public static class NicheEntities
    {
        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        /// <summary>Dữ liệu hốc của đối tượng; không phải hốc → null.</summary>
        public static WallNiche? Read(Transaction tr, DBObject? obj)
        {
            if (!(obj is BlockReference reference) || reference.ExtensionDictionary.IsNull)
            {
                return null;
            }

            try
            {
                DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
                return NicheStorage.IsNiche(envelope) ? NicheStorage.Serializer.Unwrap(envelope!) : null;
            }
            catch (System.Exception)
            {
                return null; // dữ liệu hỏng: coi như block thường
            }
        }

        public static WallNiche? Read(Transaction tr, ObjectId id) =>
            id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(ReferenceClass) ? null : Read(tr, tr.GetObject(id, OpenMode.ForRead));

        /// <summary>
        /// Hốc đặt theo bản chèn (toạ độ bản vẽ): gốc = điểm chèn, hướng miệng = trục X của block, vào tường = trục Y. Bản chèn bị MIRROR (trục Y lật) → đổi gốc sang mép kia để
        /// phía trong vẫn bên trái hướng; co giãn (SCALE) → rộng / sâu theo hệ số.
        /// </summary>
        public static PlacedNiche Placed(BlockReference reference, WallNiche niche)
        {
            Matrix3d m = reference.BlockTransform;
            Point3d o = Point3d.Origin.TransformBy(m);
            Vector3d x = Vector3d.XAxis.TransformBy(m);
            Vector3d y = Vector3d.YAxis.TransformBy(m);
            double sx = x.Length;
            double sy = y.Length;
            WallNiche copy = niche.Clone();
            if (sx > 1e-9 && sy > 1e-9 && (Math.Abs(sx - 1) > 1e-6 || Math.Abs(sy - 1) > 1e-6))
            {
                copy.Width *= sx;
                copy.Depth *= sy;
                copy.Shape = copy.Shape?.Select(p => new NichePoint(p.X * sx, p.Y * sy)).ToList();
            }

            var origin = new Vector2(o.X, o.Y);
            var dir = new Vector2(x.X, x.Y);
            dir = dir.Length > 1e-9 ? dir.Normalized() : new Vector2(1, 0);
            bool mirrored = (x.X * y.Y) - (x.Y * y.X) < 0;
            if (mirrored)
            {
                origin += dir * copy.Width;
                dir = -dir;
                if (copy.IsFree)
                {
                    double w = copy.Width;
                    copy.Shape = copy.Shape!.Select(p => new NichePoint(w - p.X, p.Y)).Reverse().ToList();
                }
            }

            return new PlacedNiche(copy, origin, dir, reference.Handle.Value);
        }

        public static PlacedNiche? Placed(Transaction tr, DBObject? obj) =>
            obj is BlockReference reference && Read(tr, reference) is WallNiche niche ? Placed(reference, niche) : null;

        /// <summary>Mọi hốc ở Model + trong block nhóm tầng (<see cref="GroupBlockSpaces.ModelEntities"/>, toạ độ thật).</summary>
        public static List<(ObjectId Id, WallNiche Niche)> All(Transaction tr, Database db)
        {
            var result = new List<(ObjectId, WallNiche)>();
            foreach (ObjectId id in GroupBlockSpaces.ModelEntities(tr, db))
            {
                if (Read(tr, id) is WallNiche niche)
                {
                    result.Add((id, niche));
                }
            }

            return result;
        }

        /// <summary>Mọi hốc đặt theo bản chèn (cho dựng hình triển khai — <see cref="NicheRules.Attach"/>).</summary>
        public static List<PlacedNiche> AllPlaced(Transaction tr, Database db)
        {
            var result = new List<PlacedNiche>();
            foreach ((ObjectId id, WallNiche niche) in All(tr, db))
            {
                if (tr.GetObject(id, OpenMode.ForRead) is BlockReference reference)
                {
                    result.Add(Placed(reference, niche));
                }
            }

            return result;
        }
    }
}
