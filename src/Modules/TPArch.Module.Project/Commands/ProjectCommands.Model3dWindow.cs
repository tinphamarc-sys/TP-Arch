using System;
using System.Globalization;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Bim3d;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Cửa sổ mô hình 3D riêng (chặng M2 → M5, ADR-0014, spec docs/specs/model3d/README.md): mở cửa sổ; các lệnh cửa sổ gửi về — chọn trong CAD, áp
    /// một thay đổi (qua lệnh sửa nhanh SẴN CÓ của module sở hữu đối tượng, <see cref="ElementEditors"/>), dời (MOVE của AutoCAD → đồng bộ sau sửa
    /// bằng lệnh AutoCAD của module), lưu góc nhìn.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.Model3dWindow, CommandFlags.Modal)]
        public void Model3dWindowCommand()
        {
            Run("mở cửa sổ 3D", (doc, ed, service) =>
            {
                Model3dHost.Instance.Open(doc);
                ed.WriteMessage("\nTP-Arch: cửa sổ mô hình 3D — vẽ / sửa trong CAD là 3D tự cập nhật; bấm đối tượng trong 3D để xem / sửa thông số, kéo tay nắm để dời.");
            });
        }

        /// <summary>Chọn (+ zoom) block cửa sổ 3D yêu cầu; Redraw = lựa chọn còn sau lệnh (mini panel của module hiện như khi bấm chọn).</summary>
        [CommandMethod(ProjectCommandNames.Model3dSelect, CommandFlags.Modal | CommandFlags.Redraw)]
        public void Model3dSelectCommand()
        {
            Run("chọn từ 3D", (doc, ed, service) =>
            {
                long handle = Model3dHost.PendingSelect;
                bool zoom = Model3dHost.PendingZoom;
                Model3dHost.PendingSelect = 0;
                Database db = doc.Database;
                if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                {
                    return;
                }

                ed.SetImpliedSelection(new[] { id });
                if (zoom)
                {
                    ZoomToObject(ed, db, id);
                }
            });
        }

        [CommandMethod(ProjectCommandNames.Model3dEdit, CommandFlags.Modal)]
        public void Model3dEditCommand()
        {
            Run("sửa từ 3D", (doc, ed, service) =>
            {
                BimEdit? edit = Model3dHost.PendingEdit;
                Model3dHost.PendingEdit = null;
                Database db = doc.Database;
                if (edit is null || edit.Handle == 0 || !db.TryGetObjectId(new Handle(edit.Handle), out ObjectId id) || id.IsErased)
                {
                    return;
                }

                if (edit.IsMove)
                {
                    // Dời = MOVE của AutoCAD (một bước UNDO, đồng bộ sau sửa của module lo tường nối / cửa / tag…); toạ độ gõ theo UCS hiện hành.
                    ed.SetImpliedSelection(Array.Empty<ObjectId>());
                    Vector3d delta = new Vector3d(edit.MoveX, edit.MoveY, edit.MoveZ).TransformBy(ed.CurrentUserCoordinateSystem.Inverse());
                    string text = string.Format(CultureInfo.InvariantCulture, "_.MOVE (handent \"{0}\")  0,0,0 {1:0.###},{2:0.###},{3:0.###} ",
                        id.Handle.ToString(), delta.X, delta.Y, delta.Z);
                    doc.SendStringToExecute(text, true, false, false);
                    return;
                }

                IElementEditor? editor = ElementEditors.Find(edit.Kind);
                string message = "chưa có bộ sửa cho loại đối tượng này.";
                string? command = editor?.Prepare(edit, out message);
                if (command is null)
                {
                    ed.WriteMessage("\nTP-Arch: chưa sửa được từ 3D — " + message);
                    return;
                }

                doc.SendStringToExecute("_" + command + " ", true, false, false);
            });
        }

        [CommandMethod(ProjectCommandNames.Model3dViewsSave, CommandFlags.Modal)]
        public void Model3dViewsSaveCommand()
        {
            Run("lưu góc nhìn 3D", (doc, ed, service) =>
            {
                Bim3dViewSet? views = Model3dHost.PendingViews;
                Model3dHost.PendingViews = null;
                if (views is null)
                {
                    return;
                }

                Database db = doc.Database;
                db.Run(tr => EnvelopeStore.WriteNamed(tr, db, Bim3dViewStorage.Key, Bim3dViewStorage.Serializer.Wrap(views)));
                ed.WriteMessage($"\nTP-Arch: đã lưu {views.Views.Count} góc nhìn 3D vào bản vẽ.");
            });
        }

        private static void ZoomToObject(Editor ed, Database db, ObjectId id)
        {
            Extents3d? box = null;
            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
            {
                if (tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                {
                    try
                    {
                        box = entity.GeometricExtents;
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        box = null;
                    }
                }

                tr.Commit();
            }

            if (!box.HasValue)
            {
                return;
            }

            Point3d min = box.Value.MinPoint;
            Point3d max = box.Value.MaxPoint;
            double size = Math.Max(Math.Max(max.X - min.X, max.Y - min.Y) * 3, 3000);
            using (ViewTableRecord view = ed.GetCurrentView())
            {
                double ratio = view.Height > 0 ? view.Width / view.Height : 1.6;
                view.ViewDirection = Vector3d.ZAxis;
                view.Target = Point3d.Origin;
                view.ViewTwist = 0;
                view.CenterPoint = new Point2d((min.X + max.X) / 2, (min.Y + max.Y) / 2);
                view.Height = size;
                view.Width = size * ratio;
                ed.SetCurrentView(view);
            }
        }
    }
}
