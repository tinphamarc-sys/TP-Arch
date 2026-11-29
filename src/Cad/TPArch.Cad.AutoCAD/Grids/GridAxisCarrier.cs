using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Geometry;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Nét trục = Polyline mang dữ liệu BIM (người dùng chốt 27/11, spec grid-v2 "Trục = Polyline" — thay block trục của ADR-0012): dấu XData <see cref="App"/> để bộ theo
    /// dõi sửa nhận ra rẻ (không mở dictionary), đọc / ghi đỉnh có bulge.
    /// </summary>
    public static class GridAxisCarrier
    {
        public const string App = "TPA_TRUC";

        /// <summary>Dấu của đường gãy (bóng bị đẩy ra) — Polyline riêng đi kèm nét trục, không mang dữ liệu.</summary>
        public const string LeaderApp = "TPA_TRUC_GAY";

        /// <summary>Đối tượng mang dấu nét trục (chỉ đọc XData — dùng được trong sự kiện sửa).</summary>
        public static bool Is(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return false;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(App))
            {
                return data != null;
            }
        }

        /// <summary>Đường gãy của trục (trích đoạn / kịch bản vẽ lại lưới riêng — không chép).</summary>
        public static bool IsLeader(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return false;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(LeaderApp))
            {
                return data != null;
            }
        }

        public static void Mark(Transaction tr, Entity entity)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, App);
            using (var buffer = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, App),
                new TypedValue((int)DxfCode.ExtendedDataInteger16, 1)))
            {
                entity.XData = buffer;
            }
        }

        /// <summary>Dấu đường gãy + mã chỗ đặt lưới của nó (vẽ lại dọn đường gãy mồ côi — trục bị xóa / bản chép).</summary>
        public static void MarkLeader(Transaction tr, Entity entity, string gridBimId)
        {
            SymbolTables.EnsureRegApp(tr, entity.Database, LeaderApp);
            using (var buffer = new ResultBuffer(
                new TypedValue((int)DxfCode.ExtendedDataRegAppName, LeaderApp),
                new TypedValue((int)DxfCode.ExtendedDataAsciiString, gridBimId ?? string.Empty)))
            {
                entity.XData = buffer;
            }
        }

        /// <summary>Mã chỗ đặt lưới ghi trên đường gãy; không phải đường gãy → null.</summary>
        public static string? LeaderGrid(DBObject? obj)
        {
            if (!(obj is Polyline))
            {
                return null;
            }

            using (ResultBuffer? data = obj.GetXDataForApplication(LeaderApp))
            {
                if (data is null)
                {
                    return null;
                }

                foreach (TypedValue value in data)
                {
                    if (value.TypeCode == (short)DxfCode.ExtendedDataAsciiString)
                    {
                        return value.Value as string ?? string.Empty;
                    }
                }

                return string.Empty;
            }
        }

        public static List<BulgePoint> Read(Polyline polyline, out bool closed)
        {
            closed = polyline.Closed;
            var result = new List<BulgePoint>(polyline.NumberOfVertices);
            for (int i = 0; i < polyline.NumberOfVertices; i++)
            {
                Autodesk.AutoCAD.Geometry.Point2d p = polyline.GetPoint2dAt(i);
                result.Add(new BulgePoint(new Vector2(p.X, p.Y), polyline.GetBulgeAt(i)));
            }

            return result;
        }

        /// <summary>Thay toàn bộ đỉnh (giữ handle, layer, dữ liệu). Polyline mở để ghi.</summary>
        public static void Write(Polyline polyline, IReadOnlyList<BulgePoint> vertices, bool closed)
        {
            if (Same(polyline, vertices, closed))
            {
                return; // không đổi → không đánh dấu sửa (UNDO / đồng bộ nhẹ)
            }

            polyline.Closed = false;
            int keep = polyline.NumberOfVertices;
            for (int i = 0; i < vertices.Count; i++)
            {
                var at = new Autodesk.AutoCAD.Geometry.Point2d(vertices[i].Point.X, vertices[i].Point.Y);
                if (i < keep)
                {
                    polyline.SetPointAt(i, at);
                    polyline.SetBulgeAt(i, vertices[i].Bulge);
                    polyline.SetStartWidthAt(i, 0);
                    polyline.SetEndWidthAt(i, 0);
                }
                else
                {
                    polyline.AddVertexAt(i, at, vertices[i].Bulge, 0, 0);
                }
            }

            for (int i = polyline.NumberOfVertices - 1; i >= vertices.Count; i--)
            {
                polyline.RemoveVertexAt(i);
            }

            polyline.Closed = closed;
            polyline.Plinegen = true;
        }

        private static bool Same(Polyline polyline, IReadOnlyList<BulgePoint> vertices, bool closed)
        {
            if (polyline.NumberOfVertices != vertices.Count || polyline.Closed != closed)
            {
                return false;
            }

            for (int i = 0; i < vertices.Count; i++)
            {
                Autodesk.AutoCAD.Geometry.Point2d p = polyline.GetPoint2dAt(i);
                if (new Vector2(p.X, p.Y).DistanceTo(vertices[i].Point) > 1e-6 || System.Math.Abs(polyline.GetBulgeAt(i) - vertices[i].Bulge) > 1e-9)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
