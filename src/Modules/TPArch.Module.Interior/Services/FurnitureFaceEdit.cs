using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Sửa hình của món trên mặt cắt / mặt đứng (spec ui/draw-any-view.md mục 11): đổi mặt đứng ↔ mặt bên, đưa về đúng cách sàn. Chỉ đụng món đang sửa (AGENTS mục 31).</summary>
    internal static class FurnitureFaceEdit
    {
        /// <summary>Đổi mặt: giữa đáy đứng yên; mặt bên quay lưng vào tường gần hơn, mặt đứng trở về chiều thường.</summary>
        public static void Turn(Transaction tr, Database db, BlockReference reference, Furniture item, FurnitureView next, StandingRoom? room)
        {
            FurnitureModel? model = item.Source == FurnitureSource.File ? FurnitureLibrary.ModelOf(tr, reference.BlockTableRecord) : null;
            if ((item.Source != FurnitureSource.Builtin && model is null) || !(Corners(tr, reference, item) is IReadOnlyList<Vector2> before))
            {
                return; // block thường chỉ có một hình
            }

            Vector2 foot = Foot(before);
            item.View = next;
            reference.BlockTableRecord = FurnitureLibrary.EnsureBlock(tr, db, item, null, model);
            bool mirrored = reference.ScaleFactors.X * reference.ScaleFactors.Y < 0;
            bool wanted = next == FurnitureView.Side && (room is null ? mirrored : room.X1 - foot.X < foot.X - room.X0);
            if (mirrored != wanted)
            {
                reference.TransformBy(Matrix3d.Mirroring(new Plane(foot.ToPoint3d(), Vector3d.XAxis)));
            }

            if (Corners(tr, reference, item) is IReadOnlyList<Vector2> after)
            {
                Shift(reference, foot - Foot(after));
            }
        }

        /// <summary>Vừa gõ cách sàn → đưa đáy món về đúng số đó; vừa dời / đổi cỡ → ghi lại cách sàn thật.</summary>
        /// <param name="room">Phòng chứa món; null (không thấy sàn) → nhích đúng phần chênh so với số cũ.</param>
        public static void Settle(Transaction tr, BlockReference reference, Furniture item, double? elevation, StandingRoom? room)
        {
            if (!(Corners(tr, reference, item) is IReadOnlyList<Vector2> corners))
            {
                return;
            }

            double? real = Elevation(corners, room);
            if (elevation is double wanted)
            {
                Shift(reference, new Vector2(0, wanted - (room is null ? item.Elevation : corners.Min(c => c.Y) - room.Floor)));
                item.Elevation = wanted;
            }
            else if (real.HasValue)
            {
                item.Elevation = real.Value;
            }
        }

        /// <summary>Đáy món cách sàn (mm); không thấy sàn → null.</summary>
        public static double? Elevation(IReadOnlyList<Vector2> corners, StandingRoom? room) =>
            room is null ? (double?)null : Math.Max(0, Math.Round(corners.Min(c => c.Y) - room.Floor, 1));

        public static IReadOnlyList<Vector2>? Corners(Transaction tr, BlockReference reference, Furniture item) =>
            FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord) is FurnitureBox box ? FurnitureSurroundings.Placed(reference, box).Corners : null;

        private static Vector2 Foot(IReadOnlyList<Vector2> corners) => new Vector2((corners.Min(c => c.X) + corners.Max(c => c.X)) / 2, corners.Min(c => c.Y));

        private static void Shift(BlockReference reference, Vector2 by)
        {
            if (by.Length > 1e-6)
            {
                reference.TransformBy(Matrix3d.Displacement(new Vector3d(by.X, by.Y, 0)));
            }
        }
    }
}
