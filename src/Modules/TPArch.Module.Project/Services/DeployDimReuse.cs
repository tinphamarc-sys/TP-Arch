using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Giữ lại dim không đổi khi vẽ lại bộ (người dùng 29/11 "đang bị lag, delay khi cập nhật" — đo: ~100 dim chiếm ~635 / 800 ms mỗi lần vẽ, tạo dim của AutoCAD chậm):
    /// dim cũ của bộ (chưa bị sửa tay) trùng đúng hình với dim mới (điểm gióng, đường dim, góc, hệ số đo, kiểu, layer) → không xóa, không tạo lại; chỉ ghi lại thẻ.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        /// <summary>Khóa dim mới → handle dim cũ dùng lại. Gọi TRƯỚC khi xóa nét cũ.</summary>
        private Dictionary<string, long> PlanDimReuse(RoomDeploy deploy, RoomDeployDrawing drawing, Vector2 origin)
        {
            var existing = new Dictionary<string, Queue<long>>(StringComparer.Ordinal);
            foreach (long handle in deploy.Handles)
            {
                if (!_db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || id.ObjectClass.DxfName != "DIMENSION"
                    || !(_tr.GetObject(id, OpenMode.ForRead, false, true) is RotatedDimension dim) || !(DeployRepresentation.Read(dim) is DeployTag tag)
                    || tag.DeployId != deploy.Id || tag.Fingerprint != DeployRepresentation.Fingerprint(dim))
                {
                    continue; // dim người dùng đã sửa / dời giữ theo đường cũ (RemoveLoose)
                }

                string signature = DimSignature(tag.View, new Vector2(dim.XLine1Point.X, dim.XLine1Point.Y), new Vector2(dim.XLine2Point.X, dim.XLine2Point.Y),
                    new Vector2(dim.DimLinePoint.X, dim.DimLinePoint.Y), dim.Rotation, dim.Dimlfac, dim.DimensionStyle, dim.LayerId);
                if (!existing.TryGetValue(signature, out Queue<long>? queue))
                {
                    existing[signature] = queue = new Queue<long>();
                }

                queue.Enqueue(handle);
            }

            var reuse = new Dictionary<string, long>(StringComparer.Ordinal);
            if (existing.Count == 0)
            {
                return reuse;
            }

            ObjectId layer = DeployLayer(DeployLayers.Dim);
            foreach (RoomViewDrawing view in drawing.Views.Where(v => v.Dims.Count > 0))
            {
                double scale = view.Scale > 0 ? view.Scale : drawing.Scale;
                Vector2 at = deploy.ViewOrigin(view.Key, ReferenceEquals(view, drawing.Views[0]), origin, view.Offset);
                ObjectId style = EnsureDimStyle(scale);
                double factor = Math.Abs(view.Magnify - 1) > 1e-9 ? 1 / view.Magnify : 1;
                int index = 0;
                foreach (DimLine line in view.Dims)
                {
                    string key = $"{view.Key}/D/{index++}";
                    Vector2 a = line.A + at;
                    Vector2 b = line.B + at;
                    string signature = DimSignature(view.Key, a + line.Foot, b + line.Foot, (a + b) / 2, (b - a).Angle, factor, style, layer);
                    if (existing.TryGetValue(signature, out Queue<long>? queue) && queue.Count > 0)
                    {
                        reuse[key] = queue.Dequeue();
                    }
                }
            }

            return reuse;
        }

        private static string DimSignature(string view, Vector2 first, Vector2 second, Vector2 onLine, double rotation, double factor, ObjectId style, ObjectId layer)
        {
            double angle = rotation % (2 * Math.PI);
            angle = angle < -1e-6 ? angle + (2 * Math.PI) : angle;
            var direction = new Vector2(Math.Cos(angle), Math.Sin(angle));
            double offset = direction.Cross(onLine - first); // khoảng đường dim cách điểm gióng thứ nhất (có dấu)
            string R(double v) => (Math.Round(v, 2) + 0.0).ToString("0.##", CultureInfo.InvariantCulture);
            return string.Join("|", view, R(first.X), R(first.Y), R(second.X), R(second.Y), R(offset), R(Math.Abs(angle - (2 * Math.PI)) < 1e-4 ? 0 : angle),
                R(factor), style.Handle.ToString(), layer.Handle.ToString());
        }

        /// <summary>Ghi lại thẻ cho dim dùng lại (khóa mới, điểm mốc hiện tại để lần sau còn nhận ra dời nguyên hình).</summary>
        private long RetagDim(long handle, string key, RoomDeploy deploy, string view)
        {
            _db.TryGetObjectId(new Handle(handle), out ObjectId id);
            var entity = (Entity)_tr.GetObject(id, OpenMode.ForWrite, false, true);
            var tag = new DeployTag { DeployId = deploy.Id, View = view, Role = DeployLayers.Dim, SourceKind = DeploySource.None.Kind, SourceId = DeploySource.None.Id, Key = key };
            DeployRepresentation.Write(entity, tag.WithFingerprint(DeployRepresentation.Fingerprint(entity)).WithRef(RefPoint(entity)));
            return handle;
        }
    }
}
