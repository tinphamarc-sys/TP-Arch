using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>
    /// Nét TOOL vẽ trong khối riêng của một đối tượng (dầm…): mỗi nét mang XData <see cref="App"/> ghi số nét của lần vẽ đó + hình của chính nó. Vẽ lại chỉ thay những nét này, nét người dùng thêm vào khối
    /// (BEDIT / REFEDIT) còn nguyên; nét tool mà người dùng kéo, xóa bớt thì nhận ra được để giữ hình của họ (AGENTS mục 29).
    /// </summary>
    public static class BlockParts
    {
        /// <summary>RegApp của dấu; chỉ có nghĩa khi nét còn nằm trong khối (EXPLODE xong là nét của người dùng — <see cref="LayerLinetypeScales.HasToolData"/> không tính).</summary>
        public const string App = "TPA_NET_KHOI";

        /// <summary>Lệch dưới mức này (mm) là sai số tính, không phải người dùng kéo.</summary>
        private const double Same = 0.01;

        /// <summary>Đóng dấu cả lượt nét vừa vẽ (đang mở ghi).</summary>
        public static void Mark(Transaction tr, Database db, IReadOnlyList<Entity> parts)
        {
            if (parts.Count == 0)
            {
                return;
            }

            SymbolTables.EnsureRegApp(tr, db, App);
            foreach (Entity part in parts)
            {
                var values = new List<TypedValue>
                {
                    new TypedValue((int)DxfCode.ExtendedDataRegAppName, App),
                    new TypedValue((int)DxfCode.ExtendedDataInteger32, parts.Count),
                };
                values.AddRange(Numbers(part).Select(n => new TypedValue((int)DxfCode.ExtendedDataReal, n)));
                using (var mark = new ResultBuffer(values.ToArray()))
                {
                    part.XData = mark;
                }
            }
        }

        public static bool Is(Entity part)
        {
            using (ResultBuffer? data = part.GetXDataForApplication(App))
            {
                return data != null;
            }
        }

        /// <summary>Người dùng đã kéo / xóa bớt nét tool ngay trong khối: hình khác lúc vẽ, hoặc thiếu nét so với lần vẽ đó.</summary>
        public static bool Edited(IReadOnlyList<Entity> parts) => parts.Any(part =>
        {
            using (ResultBuffer? data = part.GetXDataForApplication(App))
            {
                if (data is null)
                {
                    return false;
                }

                TypedValue[] values = data.AsArray();
                int total = values.Where(v => v.TypeCode == (short)DxfCode.ExtendedDataInteger32).Select(v => Convert.ToInt32(v.Value, System.Globalization.CultureInfo.InvariantCulture)).FirstOrDefault();
                List<double> drawn = values.Where(v => v.TypeCode == (short)DxfCode.ExtendedDataReal).Select(v => (double)v.Value).ToList();
                return total > parts.Count || !Equal(drawn, Numbers(part), Same);
            }
        });

        /// <summary>Hai nét cùng hình (cùng loại, cùng các con số).</summary>
        public static bool SameShape(Entity a, Entity b, double tolerance) => a.GetType() == b.GetType() && Equal(Numbers(a), Numbers(b), tolerance);

        private static bool Equal(IReadOnlyList<double> a, IReadOnlyList<double> b, double tolerance) =>
            a.Count == b.Count && !a.Where((value, i) => Math.Abs(value - b[i]) > tolerance).Any();

        /// <summary>Hình của nét thành dãy số: đoạn thẳng = hai đầu, polyline = đỉnh + độ cong + kín hay hở, tròn / cung = tâm, bán kính, góc.</summary>
        private static List<double> Numbers(Entity part)
        {
            var result = new List<double>();
            switch (part)
            {
                case Line line:
                    result.AddRange(new[] { line.StartPoint.X, line.StartPoint.Y, line.EndPoint.X, line.EndPoint.Y });
                    break;
                case Polyline polyline:
                    result.Add(polyline.Closed ? 1 : 0);
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        Autodesk.AutoCAD.Geometry.Point3d p = polyline.GetPoint3dAt(i);
                        result.AddRange(new[] { p.X, p.Y, polyline.GetBulgeAt(i) });
                    }

                    break;
                case Arc arc:
                    result.AddRange(new[] { arc.Center.X, arc.Center.Y, arc.Radius, arc.StartAngle, arc.EndAngle });
                    break;
                case Circle circle:
                    result.AddRange(new[] { circle.Center.X, circle.Center.Y, circle.Radius });
                    break;
            }

            return result;
        }
    }
}
