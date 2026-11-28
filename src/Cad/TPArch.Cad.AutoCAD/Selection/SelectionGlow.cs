using System;
using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Colors;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TransientDrawingMode = Autodesk.AutoCAD.GraphicsInterface.TransientDrawingMode;
using TransientManager = Autodesk.AutoCAD.GraphicsInterface.TransientManager;
using TPArch.Core.Selection;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Selection
{
    /// <summary>
    /// Sáng nổi đối tượng đang sửa bằng mini panel (người dùng 28/11): nét cam dày (<see cref="GlowRules"/>) đè lên đối tượng bằng hình tạm — KHÔNG ghi bản vẽ, không bước UNDO
    /// (AGENTS.md mục 20). Mặc định sáng vùng chọn hiện tại; module có thể chỉ định phần cần sáng (<see cref="Focus"/>) khi thứ đang sửa nằm TRONG một block (cửa trong block mặt cắt
    /// triển khai…) — sáng đúng phần đó thay vì cả block. Host gọi <see cref="Refresh"/> lúc rảnh khi vùng chọn / mini panel / khung nhìn đổi.
    /// </summary>
    public static class SelectionGlow
    {
        private static readonly List<Entity> Items = new List<Entity>();

        private static Document? _focusDoc;
        private static string _focusOwner = string.Empty;
        private static Func<Transaction, IEnumerable<(ObjectId Id, Matrix3d Transform)>>? _focus;

        /// <summary>Phần chỉ định vừa đổi → Host làm mới nét sáng lúc rảnh.</summary>
        public static event EventHandler? FocusChanged;

        /// <summary>Đang có nét sáng trên màn hình.</summary>
        public static bool IsShown => Items.Count > 0;

        /// <summary>
        /// Phần cần sáng do module chỉ định (thay cho vùng chọn) cho bản vẽ <paramref name="doc"/>: <paramref name="shapes"/> trả các đối tượng (kể cả nằm trong định nghĩa block) +
        /// phép biến đổi ra toạ độ thật; gọi lại mỗi lần làm mới (đối tượng vẽ lại → sáng theo hình mới). <paramref name="owner"/> = ai đặt (chỉ người đó gỡ).
        /// </summary>
        public static void Focus(Document doc, string owner, Func<Transaction, IEnumerable<(ObjectId Id, Matrix3d Transform)>> shapes)
        {
            _focusDoc = doc;
            _focusOwner = owner ?? string.Empty;
            _focus = shapes;
            FocusChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>Gỡ phần chỉ định của <paramref name="owner"/> (của người khác thì giữ).</summary>
        public static void ClearFocus(Document? doc, string owner)
        {
            if (_focus != null && string.Equals(_focusOwner, owner ?? string.Empty, StringComparison.Ordinal) && (doc is null || ReferenceEquals(doc, _focusDoc)))
            {
                _focus = null;
                _focusDoc = null;
                _focusOwner = string.Empty;
                FocusChanged?.Invoke(null, EventArgs.Empty);
            }
        }

        /// <summary>Bản vẽ sắp đóng: bỏ phần chỉ định của nó (không giữ Document đã đóng).</summary>
        public static void Forget(Document doc)
        {
            if (ReferenceEquals(doc, _focusDoc))
            {
                _focus = null;
                _focusDoc = null;
                _focusOwner = string.Empty;
            }
        }

        /// <summary>
        /// Vẽ lại nét sáng cho <paramref name="doc"/>: <paramref name="active"/> = có mini panel đang hiện. Không có panel / đang chạy lệnh / chọn quá nhiều → xóa nét sáng.
        /// Chỉ ĐỌC bản vẽ (<c>doc.ReadOnly</c>). Lỗi chỉ làm mất nét sáng, không báo người dùng.
        /// </summary>
        public static void Refresh(Document? doc, bool active)
        {
            Clear();
            if (doc is null || !active || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            double width = Width();
            Func<Transaction, IEnumerable<(ObjectId Id, Matrix3d Transform)>>? focus = ReferenceEquals(doc, _focusDoc) ? _focus : null;
            ObjectId[] selected = Array.Empty<ObjectId>();
            if (focus is null)
            {
                PromptSelectionResult selection = doc.Editor.SelectImplied();
                selected = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
                if (!GlowRules.Allowed(selected.Length))
                {
                    return;
                }
            }

            var shapes = new List<Entity>();
            doc.ReadOnly(tr =>
            {
                IEnumerable<(ObjectId Id, Matrix3d Transform)> sources = focus != null ? focus(tr) : Identity(selected);
                foreach ((ObjectId id, Matrix3d transform) in sources)
                {
                    if (shapes.Count >= GlowRules.MaxPrimitives)
                    {
                        break;
                    }

                    if (id.IsNull || id.IsErased || id.Database != doc.Database || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                    {
                        continue;
                    }

                    try
                    {
                        var copy = (Entity)entity.Clone();
                        if (!transform.IsEqualTo(Matrix3d.Identity))
                        {
                            copy.TransformBy(transform);
                        }

                        if (entity is BlockReference clipped && IsClipped(clipped, tr))
                        {
                            AddBox(copy, shapes, width); // XCLIP (mặt bằng theo block nhóm, nền đối tác): bung ra sẽ hiện cả phần bị cắt → khung bao (bản chép không mang dictionary cắt)
                            copy.Dispose();
                            continue;
                        }

                        Collect(copy, tr, shapes, width, 0);
                        if (entity is BlockReference insert)
                        {
                            AddAttributes(insert, transform, tr, shapes); // bung block chỉ ra ATTDEF — chữ thuộc tính lấy từ bản chèn gốc
                        }
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Đối tượng không chép / biến đổi được: bỏ qua phần đó.
                    }
                }

                return 0;
            });

            TransientManager manager = TransientManager.CurrentTransientManager;
            var alpha = new Transparency((byte)(255 - GlowRules.Transparency));
            ObjectId continuous = doc.Database.ContinuousLinetype;
            foreach (Entity shape in shapes)
            {
                shape.ColorIndex = TransientPreview.TentativeColor;
                shape.Transparency = alpha;
                try
                {
                    shape.LinetypeId = continuous; // nét sáng liền kể cả khi nét gốc là nét khuất (cánh cửa)
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Giữ kiểu nét gốc.
                }
                manager.AddTransient(shape, TransientDrawingMode.DirectTopmost, 129, new IntegerCollection()); // trên cùng: hiệu ứng chọn của AutoCAD không đè mất màu cam
                Items.Add(shape);
            }

            if (Items.Count > 0)
            {
                Repaint(); // thêm hình tạm lúc rảnh: khung vẽ chưa vẽ lại tới lần rê chuột sau (đo 28/11) → vẽ lại ngay
            }
        }

        private static void Repaint()
        {
            try
            {
                Autodesk.AutoCAD.ApplicationServices.Core.Application.UpdateScreen();
            }
            catch (System.Exception)
            {
                // Không vẽ lại được: nét sáng hiện ở lần vẽ lại sau.
            }
        }

        /// <summary>Xóa nét sáng (đổi bản vẽ, ẩn panel, lệnh bắt đầu).</summary>
        public static void Clear()
        {
            if (Items.Count == 0)
            {
                return;
            }

            try
            {
                TransientManager manager = TransientManager.CurrentTransientManager;
                foreach (Entity entity in Items)
                {
                    try
                    {
                        manager.EraseTransient(entity, new IntegerCollection());
                    }
                    catch (System.Exception)
                    {
                        // Khung nhìn đã đóng: chỉ cần giải phóng.
                    }
                    finally
                    {
                        entity.Dispose();
                    }
                }
            }
            finally
            {
                Items.Clear();
                Repaint();
            }
        }

        private static IEnumerable<(ObjectId Id, Matrix3d Transform)> Identity(IEnumerable<ObjectId> ids)
        {
            foreach (ObjectId id in ids)
            {
                yield return (id, Matrix3d.Identity);
            }
        }

        /// <summary>Bề dày nét sáng (đơn vị bản vẽ) theo khung nhìn hiện tại.</summary>
        private static double Width()
        {
            try
            {
                double viewHeight = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture);
                object screen = AcApp.GetSystemVariable("SCREENSIZE");
                double pixels = screen is Point2d size ? size.Y : 0;
                return GlowRules.Width(viewHeight, pixels);
            }
            catch (System.Exception)
            {
                return 0;
            }
        }

        /// <summary>
        /// Đổi một bản chép (chưa vào bản vẽ, toạ độ thật) thành nét sáng: đoạn / cung / tròn / polyline → polyline dày; block / dim → bung ra từng phần (block cấp ngoài bị XCLIP →
        /// khung bao — xét ở <see cref="Refresh"/>, vì bung ra sẽ hiện cả phần bị cắt); chữ / nét khác → giữ hình, đổi màu; hatch bỏ (tô đè che mất hình).
        /// </summary>
        private static void Collect(Entity entity, Transaction tr, List<Entity> output, double width, int depth)
        {
            if (output.Count >= GlowRules.MaxPrimitives)
            {
                entity.Dispose();
                return;
            }

            switch (entity)
            {
                case Hatch _:
                case AttributeDefinition _:
                    entity.Dispose();
                    return;
                case BlockReference block when depth < 4:
                    Explode(block, tr, output, width, depth);
                    entity.Dispose();
                    return;
                case Dimension dimension when depth < 4:
                    Explode(dimension, tr, output, width, depth);
                    entity.Dispose();
                    return;
                case Line line:
                    output.Add(Thick(new[] { (line.StartPoint, 0.0), (line.EndPoint, 0.0) }, false, width, line.Normal));
                    entity.Dispose();
                    return;
                case Arc arc:
                    output.Add(Thick(new[] { (arc.StartPoint, Math.Tan((arc.EndAngle - arc.StartAngle + (arc.EndAngle < arc.StartAngle ? 2 * Math.PI : 0)) / 4)), (arc.EndPoint, 0.0) },
                        false, width, arc.Normal));
                    entity.Dispose();
                    return;
                case Circle circle:
                    Vector3d radial = circle.Normal.GetPerpendicularVector().GetNormal() * circle.Radius;
                    output.Add(Thick(new[] { (circle.Center + radial, 1.0), (circle.Center - radial, 1.0) }, true, width, circle.Normal));
                    entity.Dispose();
                    return;
                case Polyline polyline:
                    if (width > 0)
                    {
                        for (int i = 0; i < polyline.NumberOfVertices; i++)
                        {
                            polyline.SetStartWidthAt(i, Math.Max(width, polyline.GetStartWidthAt(i)));
                            polyline.SetEndWidthAt(i, Math.Max(width, polyline.GetEndWidthAt(i)));
                        }
                    }

                    output.Add(polyline);
                    return;
                default:
                    output.Add(entity);
                    return;
            }
        }

        private static void Explode(Entity entity, Transaction tr, List<Entity> output, double width, int depth)
        {
            using (var parts = new DBObjectCollection())
            {
                try
                {
                    entity.Explode(parts);
                }
                catch (System.Exception)
                {
                    return; // không bung được (vd. block co giãn không đều có cung) — bỏ phần này
                }

                foreach (DBObject part in parts)
                {
                    if (part is Entity child && child.Visible)
                    {
                        Collect(child, tr, output, width, depth + 1);
                    }
                    else
                    {
                        part.Dispose();
                    }
                }
            }
        }

        /// <summary>Chữ thuộc tính (bung block chỉ ra định nghĩa ATTDEF, không ra giá trị) — chép từ bản chèn gốc trong bản vẽ.</summary>
        private static void AddAttributes(BlockReference insert, Matrix3d transform, Transaction tr, List<Entity> output)
        {
            foreach (ObjectId id in insert.AttributeCollection)
            {
                if (output.Count >= GlowRules.MaxPrimitives)
                {
                    return;
                }

                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is AttributeReference attribute && !attribute.Invisible)
                {
                    var copy = (Entity)attribute.Clone();
                    if (!transform.IsEqualTo(Matrix3d.Identity))
                    {
                        copy.TransformBy(transform);
                    }

                    output.Add(copy);
                }
            }
        }

        private static bool IsClipped(BlockReference block, Transaction tr)
        {
            try
            {
                if (block.ExtensionDictionary.IsNull)
                {
                    return false;
                }

                var dictionary = (DBDictionary)tr.GetObject(block.ExtensionDictionary, OpenMode.ForRead);
                return dictionary.Contains("ACAD_FILTER");
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        private static void AddBox(Entity entity, List<Entity> output, double width)
        {
            try
            {
                Extents3d box = entity.GeometricExtents;
                Point3d a = box.MinPoint;
                Point3d c = box.MaxPoint;
                output.Add(Thick(new[] { (a, 0.0), (new Point3d(c.X, a.Y, a.Z), 0.0), (c, 0.0), (new Point3d(a.X, c.Y, a.Z), 0.0) }, true, width, Vector3d.ZAxis));
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                // Không có khung bao: bỏ qua.
            }
        }

        /// <summary>Polyline dày qua các đỉnh (toạ độ thật, mặt phẳng pháp tuyến <paramref name="normal"/>), bulge của từng đoạn.</summary>
        private static Polyline Thick(IReadOnlyList<(Point3d Point, double Bulge)> points, bool closed, double width, Vector3d normal)
        {
            // Toạ độ OCS của polyline theo pháp tuyến (thuật toán trục tuỳ ý — như AutoCAD): đỉnh = (x, y) OCS, cao độ = z OCS.
            Vector3d n = normal.Length > 1e-12 ? normal.GetNormal() : Vector3d.ZAxis;
            Matrix3d toOcs = Matrix3d.WorldToPlane(n);
            var polyline = new Polyline { Normal = n };
            for (int i = 0; i < points.Count; i++)
            {
                Point3d p = points[i].Point.TransformBy(toOcs);
                polyline.AddVertexAt(i, new Point2d(p.X, p.Y), points[i].Bulge, width, width);
            }

            polyline.Elevation = points.Count > 0 ? points[0].Point.TransformBy(toOcs).Z : 0;
            polyline.Closed = closed;
            return polyline;
        }
    }
}
