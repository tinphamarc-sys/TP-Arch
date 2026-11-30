using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using TPArch.Core.Selection;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using TransientDrawingMode = Autodesk.AutoCAD.GraphicsInterface.TransientDrawingMode;
using TransientManager = Autodesk.AutoCAD.GraphicsInterface.TransientManager;

namespace TPArch.Cad.AutoCAD.Selection
{
    /// <summary>
    /// Sáng nổi đối tượng đang sửa bằng mini panel (người dùng 28/11 — YÊU CẦU TỐI THƯỢNG: "nét hight nên xử lí hiển thị nhẹ nhất, không gây giật lag … có thể không nhất thiết
    /// phải sáng hết đối tượng, chỉ cần sáng viền bao"): NÉT ĐỨT MẢNH màu cam (<see cref="GlowRules"/>, chia nét bằng <see cref="Dashes"/> như nét đứt sáng của nền đối tác) —
    /// đoạn thẳng / polyline thẳng = chính nét đó; mọi thứ khác (block, chữ, dim, cung…) = KHUNG BAO (block xoay → khung theo block). Không bung block, không chép hình, có trần số
    /// đối tượng / số nét. Hình tạm: không ghi bản vẽ, không bước UNDO (AGENTS.md mục 20). Mặc định sáng vùng chọn; module chỉ định phần cần sáng (<see cref="Focus"/>) khi thứ
    /// đang sửa nằm TRONG một block. Host gọi <see cref="Refresh"/> lúc rảnh khi vùng chọn / mini panel / khung nhìn đổi.
    /// </summary>
    public static class SelectionGlow
    {
        /// <summary>
        /// TẮT (người dùng 30/11: "khi chọn vào các đối tượng do tool vẽ có nét đứt mờ màu cam làm cho tool bị lag, nên tôi muốn bỏ đi hết ở toàn bộ tool"): Focus / Refresh không làm
        /// gì — module gọi vẫn an toàn, không đọc bản vẽ, không vẽ hình tạm. Host không khởi động PanelGlowWatcher.
        /// </summary>
        public static bool Enabled { get; } = false;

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
            if (!Enabled)
            {
                return;
            }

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
            if (!Enabled)
            {
                return;
            }

            if (doc is null || !active || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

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

            double pixel = Pixel();
            if (!(pixel > 0))
            {
                return;
            }

            var dashes = new List<Segment2>();
            doc.ReadOnly(tr =>
            {
                IEnumerable<(ObjectId Id, Matrix3d Transform)> sources = focus != null ? focus(tr) : selected.Select(id => (id, Matrix3d.Identity));
                int count = 0;
                foreach ((ObjectId id, Matrix3d transform) in sources)
                {
                    if (++count > GlowRules.MaxEntities || dashes.Count >= GlowRules.MaxDashes)
                    {
                        break;
                    }

                    if (id.IsNull || id.IsErased || id.Database != doc.Database || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                    {
                        continue;
                    }

                    if (Outline(entity, transform, tr) is (List<Vector2> points, bool closed))
                    {
                        dashes.AddRange(GlowRules.Dash(points, closed, pixel));
                    }
                }

                return 0;
            });

            TransientManager manager = TransientManager.CurrentTransientManager;
            ObjectId continuous = doc.Database.ContinuousLinetype;
            foreach (Segment2 dash in dashes.Take(GlowRules.MaxDashes))
            {
                var line = new Line(new Point3d(dash.Start.X, dash.Start.Y, 0), new Point3d(dash.End.X, dash.End.Y, 0))
                {
                    ColorIndex = TransientPreview.TentativeColor,
                };
                try
                {
                    line.LinetypeId = continuous;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Giữ kiểu nét mặc định.
                }

                manager.AddTransient(line, TransientDrawingMode.DirectTopmost, 129, new IntegerCollection()); // trên cùng: hiệu ứng chọn của AutoCAD không đè
                Items.Add(line);
            }

            if (Items.Count > 0)
            {
                Repaint(); // thêm hình tạm lúc rảnh: khung vẽ chưa vẽ lại tới lần rê chuột sau (đo 28/11) → vẽ lại ngay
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

        /// <summary>Một điểm ảnh màn hình theo đơn vị bản vẽ (VIEWSIZE / chiều cao khung nhìn điểm ảnh); không đọc được → 0.</summary>
        private static double Pixel()
        {
            try
            {
                double viewHeight = Convert.ToDouble(AcApp.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture);
                object screen = AcApp.GetSystemVariable("SCREENSIZE");
                return GlowRules.Width(viewHeight, screen is Point2d size ? size.Y : 0, 1);
            }
            catch (System.Exception)
            {
                return 0;
            }
        }

        /// <summary>
        /// Đường sáng của một đối tượng (toạ độ thật, mặt bằng XY): đoạn thẳng → hai đầu; polyline thẳng → các đỉnh (kín / hở như nó); còn lại → khung bao (block: khung theo
        /// hướng block từ hình trong định nghĩa, tối đa 200 đối tượng — nhiều hơn / lỗi → khung bao thẳng trục).
        /// </summary>
        private static (List<Vector2> Points, bool Closed)? Outline(Entity entity, Matrix3d transform, Transaction tr)
        {
            Vector2 P(Point3d p)
            {
                Point3d q = p.TransformBy(transform);
                return new Vector2(q.X, q.Y);
            }

            try
            {
                switch (entity)
                {
                    case Line line:
                        return (new List<Vector2> { P(line.StartPoint), P(line.EndPoint) }, false);
                    case Polyline polyline when Enumerable.Range(0, polyline.NumberOfVertices).All(i => Math.Abs(polyline.GetBulgeAt(i)) < 1e-9):
                        return (Enumerable.Range(0, polyline.NumberOfVertices).Select(i => P(polyline.GetPoint3dAt(i))).ToList(), polyline.Closed);
                    case BlockReference block when LocalBox(block, tr) is Extents3d local:
                        {
                            Matrix3d toWorld = transform * block.BlockTransform;
                            return (Corners(local).Select(c => { Point3d q = c.TransformBy(toWorld); return new Vector2(q.X, q.Y); }).ToList(), true);
                        }

                    default:
                        return (Corners(entity.GeometricExtents).Select(P).ToList(), true);
                }
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // không có khung bao (đối tượng rỗng)
            }
        }

        private static IEnumerable<Point3d> Corners(Extents3d box) => new[]
        {
            box.MinPoint, new Point3d(box.MaxPoint.X, box.MinPoint.Y, 0), new Point3d(box.MaxPoint.X, box.MaxPoint.Y, 0), new Point3d(box.MinPoint.X, box.MaxPoint.Y, 0),
        };

        /// <summary>Khung bao trong toạ độ định nghĩa block (khung xoay theo bản chèn); block lớn / lỗi → null (dùng khung bao thẳng trục).</summary>
        private static Extents3d? LocalBox(BlockReference block, Transaction tr)
        {
            var definition = (BlockTableRecord)tr.GetObject(block.BlockTableRecord, OpenMode.ForRead);
            Extents3d? box = null;
            int count = 0;
            foreach (ObjectId id in definition)
            {
                if (++count > 200)
                {
                    return null;
                }

                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity part) || part is AttributeDefinition || !part.Visible)
                {
                    continue;
                }

                try
                {
                    Extents3d e = part.GeometricExtents;
                    if (box is Extents3d b)
                    {
                        b.AddExtents(e);
                        box = b;
                    }
                    else
                    {
                        box = e;
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Đối tượng không có khung bao.
                }
            }

            return box;
        }
    }
}
