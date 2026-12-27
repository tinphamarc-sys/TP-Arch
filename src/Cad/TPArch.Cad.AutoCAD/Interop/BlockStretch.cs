using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Kéo đầu, kéo cạnh một bản chèn (tay nắm, STRETCH): chỉ đổi chỗ, góc, độ giãn của nó, không đụng nét trong khối; chữ thuộc tính đi theo. Cỡ thật tính lại ở bước đồng bộ ngay sau
    /// lệnh. Phép kéo ở Core <see cref="ComponentStretch"/>.
    /// </summary>
    public static class BlockStretch
    {
        /// <summary>Kéo một hoặc hai đầu của thứ nằm dọc trục X của khối, dài <paramref name="length"/> (dầm, đường cắt).</summary>
        public static void Line(BlockReference reference, double length, bool moveStart, bool moveEnd, Vector3d offset)
        {
            if (moveStart && moveEnd)
            {
                reference.TransformBy(Matrix3d.Displacement(offset));
                return;
            }

            Vector2 start = reference.Position.ToVector2();
            Vector2 end = new Point3d(length, 0, 0).TransformBy(reference.BlockTransform).ToVector2();
            if (ComponentStretch.Beam(start, end, moveStart, moveEnd, new Vector2(offset.X, offset.Y)) is { } pull)
            {
                Matrix3d before = reference.BlockTransform;
                Scale3d scale = reference.ScaleFactors;
                reference.Position = new Point3d(pull.Start.X, pull.Start.Y, reference.Position.Z);
                reference.Rotation += reference.Normal.Z < 0 ? -pull.Turn : pull.Turn;
                reference.ScaleFactors = new Scale3d(scale.X * pull.Factor, scale.Y, scale.Z);
                CarryAttributes(reference, before);
            }
        }

        /// <summary>Kéo các cạnh <paramref name="edges"/> của khung chữ nhật trong khối (cột, vùng trích): bản chèn giãn theo hai trục của nó, cạnh đối diện đứng yên.</summary>
        /// <param name="edges">Đánh số như <see cref="ComponentStretch.SectionEdges"/>.</param>
        /// <param name="origin">Gốc của khối.</param>
        /// <param name="step">Lớn hơn 0 → cỡ tròn tới bội số này (mm).</param>
        /// <param name="round">Khung là hình bao của hình tròn: tâm đứng yên.</param>
        public static void Box(BlockReference reference, Vector2 min, Vector2 max, IReadOnlyList<int> edges, Vector3d offset, Vector2 origin = default, double step = 0, bool round = false)
        {
            Matrix3d before = reference.BlockTransform;
            Vector3d inside = offset.TransformBy(before.Inverse());
            var pull = new Vector2(inside.X, inside.Y);
            if (edges.Count == 0
                || !((round ? ComponentStretch.Round(min, max, edges[0], pull, step) : ComponentStretch.Section(min, max, edges.ToList(), pull, step)) is { } to))
            {
                return;
            }

            double x = (to.Max.X - to.Min.X) / (max.X - min.X), y = (to.Max.Y - to.Min.Y) / (max.Y - min.Y);
            Scale3d scale = reference.ScaleFactors;
            var at = new Vector2((origin.X * x) + to.Min.X - (min.X * x), (origin.Y * y) + to.Min.Y - (min.Y * y)); // chỗ mới của điểm chèn, theo toạ độ khối cũ
            reference.Position = new Point3d(at.X, at.Y, 0).TransformBy(before);
            reference.ScaleFactors = new Scale3d(scale.X * x, scale.Y * y, scale.Z);
            CarryAttributes(reference, before);
        }

        /// <summary>Đặt thẳng chỗ, góc, lật, độ giãn cho bản chèn (đang mở ghi).</summary>
        public static void SetPose(BlockReference reference, BlockPose pose)
        {
            Matrix3d before = reference.BlockTransform;
            reference.Normal = Vector3d.ZAxis;
            reference.Position = new Point3d(pose.At.X, pose.At.Y, reference.Position.Z);
            reference.Rotation = pose.Turn;
            reference.ScaleFactors = new Scale3d(pose.ScaleX, pose.ScaleY, Math.Abs(pose.ScaleY));
            CarryAttributes(reference, before);
        }

        /// <summary>Đổi thẳng chỗ, góc, độ giãn của bản chèn thì thuộc tính nằm lại chỗ cũ → đưa chúng theo (không thì lần vẽ lại sau tưởng người dùng đã dời chữ).</summary>
        private static void CarryAttributes(BlockReference reference, Matrix3d before)
        {
            if (reference.ObjectId.IsNull || reference.AttributeCollection.Count == 0 || Math.Abs(before.GetDeterminant()) < 1e-12)
            {
                return;
            }

            Matrix3d change = reference.BlockTransform * before.Inverse();
            using (Transaction tr = reference.Database.TransactionManager.StartOpenCloseTransaction())
            {
                foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference).ToList())
                {
                    Point3d from = attribute.Justify == AttachmentPoint.BaseLeft ? attribute.Position : attribute.AlignmentPoint;
                    tr.ForWriting(attribute).TransformBy(Matrix3d.Displacement(from.TransformBy(change) - from));
                }

                tr.Commit();
            }
        }
    }
}
