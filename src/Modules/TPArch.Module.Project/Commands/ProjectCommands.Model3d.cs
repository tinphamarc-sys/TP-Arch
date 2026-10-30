using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Mô hình 3D (R5c, spec docs/specs/project/model-3d.md): dựng khối đặc tường / cột / dầm / sàn mọi tầng thành một block trên Model,
    /// bật / tắt góc nhìn 3D (ISO Tây Nam, kiểu hiển thị Conceptual) ↔ mặt bằng trước đó.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Góc nhìn 2D trước khi sang 3D, theo bản vẽ (để TPA_3D_VIEW quay về đúng chỗ).</summary>
        private static readonly Dictionary<Document, SavedView> Saved2d = new Dictionary<Document, SavedView>();

        [CommandMethod(ProjectCommandNames.Model3dBuild)]
        public void Model3dBuildCommand()
        {
            Run("dựng mô hình 3D", (doc, ed, service) =>
            {
                ProjectModel project = service.GetCurrent();
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<(ObjectId Id, Model3dView View)> existing = db.Run(tr => ViewReader.All(tr, db).Models);
                var warnings = new List<string>();
                var counts = new Dictionary<string, int>();
                ObjectId modelId;

                if (existing.Count > 0)
                {
                    db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        foreach ((ObjectId id, Model3dView view) in existing)
                        {
                            renderer.UpdateModel3d((BlockReference)tr.GetObject(id, OpenMode.ForWrite), view);
                        }

                        Merge(counts, renderer.LastModelCounts);
                        warnings.AddRange(renderer.Warnings);
                    });
                    modelId = existing[0].Id;
                    ed.WriteMessage($"\nTP-Arch: đã dựng lại {existing.Count} mô hình 3D — {CountText(counts)}.");
                }
                else
                {
                    PromptPointResult place = ed.GetPoint(
                        "\nĐiểm đặt mô hình 3D (= giao trục đầu của các mặt bằng; chọn chỗ trống, vd. bên phải các mặt bằng): ");
                    if (place.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    Point3d position = place.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    modelId = db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        ObjectId id = renderer.CreateModel3d(new Model3dView(), new Point3d(position.X, position.Y, 0));
                        Merge(counts, renderer.LastModelCounts);
                        warnings.AddRange(renderer.Warnings);
                        return id;
                    });
                    ed.WriteMessage($"\nTP-Arch: đã dựng mô hình 3D — {CountText(counts)}. Sửa mô hình trên mặt bằng rồi bấm ⟳ là 3D dựng lại.");
                }

                PrintWarnings(ed, warnings);
                if (counts.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có tường / cột / dầm / sàn nào trong lưới trục để dựng.");
                    return;
                }

                bool? look = AskYesNo(ed, "\nXem 3D ngay?");
                if (look == true)
                {
                    Show3d(doc, ed, modelId);
                }
            });
        }

        /// <summary>Đang nhìn mặt bằng → sang ISO Tây Nam + Conceptual quanh mô hình 3D; đang nhìn 3D → về mặt bằng trước đó + 2D Wireframe.</summary>
        [CommandMethod(ProjectCommandNames.Model3dView)]
        public void Model3dViewCommand()
        {
            Run("đổi góc nhìn 3D", (doc, ed, service) =>
            {
                bool isPlan;
                using (ViewTableRecord current = ed.GetCurrentView())
                {
                    isPlan = current.ViewDirection.GetNormal().IsEqualTo(Vector3d.ZAxis, new Tolerance(1e-6, 1e-6));
                }

                if (!isPlan)
                {
                    Show2d(doc, ed);
                    return;
                }

                Database db = doc.Database;
                List<(ObjectId Id, Model3dView View)> models = db.Run(tr => ViewReader.All(tr, db).Models);
                if (models.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có mô hình 3D — bấm \"Dựng 3D\" (tab Khung nhìn) trước.");
                    return;
                }

                Show3d(doc, ed, models[0].Id);
            });
        }

        private static void Show3d(Document doc, Editor ed, ObjectId modelId)
        {
            Database db = doc.Database;
            Extents3d? extents = db.Run(tr =>
            {
                try
                {
                    return (Extents3d?)((Entity)tr.GetObject(modelId, OpenMode.ForRead)).GeometricExtents;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    return null;
                }
            });
            if (extents is null)
            {
                ed.WriteMessage("\nTP-Arch: mô hình 3D trống — không đổi góc nhìn.");
                return;
            }

            Point3d min = extents.Value.MinPoint;
            Point3d max = extents.Value.MaxPoint;
            using (ViewTableRecord view = ed.GetCurrentView())
            {
                if (view.ViewDirection.GetNormal().IsEqualTo(Vector3d.ZAxis, new Tolerance(1e-6, 1e-6)))
                {
                    Saved2d[doc] = new SavedView(view);
                }

                double aspect = view.Height > 0 ? view.Width / view.Height : 1.5;
                double size = min.DistanceTo(max);
                view.ViewDirection = new Vector3d(-1, -1, 1);
                view.Target = min + ((max - min) * 0.5);
                view.CenterPoint = Point2d.Origin;
                view.ViewTwist = 0;
                view.Height = size * 0.75;
                view.Width = view.Height * aspect;
                ed.SetCurrentView(view);
            }

            doc.SendStringToExecute("_.VSCURRENT _Conceptual ", false, false, false);
            ed.WriteMessage("\nTP-Arch: góc nhìn 3D (giữ Shift + con lăn chuột để xoay). Bấm \"Xem 3D / mặt bằng\" lần nữa để về mặt bằng.");
        }

        private static void Show2d(Document doc, Editor ed)
        {
            using (ViewTableRecord view = ed.GetCurrentView())
            {
                if (Saved2d.TryGetValue(doc, out SavedView? saved))
                {
                    saved.ApplyTo(view);
                }
                else
                {
                    view.ViewDirection = Vector3d.ZAxis;
                    view.ViewTwist = 0;
                }

                ed.SetCurrentView(view);
            }

            doc.SendStringToExecute("_.VSCURRENT _2dwireframe ", false, false, false);
        }

        private static void Merge(Dictionary<string, int> into, Dictionary<string, int> from)
        {
            foreach (KeyValuePair<string, int> pair in from)
            {
                into[pair.Key] = into.TryGetValue(pair.Key, out int n) ? n + pair.Value : pair.Value;
            }
        }

        private static string CountText(Dictionary<string, int> counts)
        {
            var names = new[]
            {
                (SolidKinds.Wall, "tường"), (SolidKinds.Column, "cột"), (SolidKinds.Beam, "dầm"), (SolidKinds.Slab, "sàn"),
                (SolidKinds.Finish, "lớp trát"), (SolidKinds.Door, "cánh cửa"), (SolidKinds.Window, "kính cửa sổ"),
            };
            List<string> parts = names.Where(n => counts.ContainsKey(n.Item1)).Select(n => $"{n.Item2} {counts[n.Item1]} khối").ToList();
            return parts.Count == 0 ? "không có khối nào" : string.Join(", ", parts);
        }

        /// <summary>Thông số góc nhìn 2D đã lưu.</summary>
        private sealed class SavedView
        {
            private readonly Point2d _center;
            private readonly double _height;
            private readonly double _width;
            private readonly Point3d _target;
            private readonly Vector3d _direction;
            private readonly double _twist;

            public SavedView(ViewTableRecord view)
            {
                _center = view.CenterPoint;
                _height = view.Height;
                _width = view.Width;
                _target = view.Target;
                _direction = view.ViewDirection;
                _twist = view.ViewTwist;
            }

            public void ApplyTo(ViewTableRecord view)
            {
                view.ViewDirection = _direction;
                view.Target = _target;
                view.CenterPoint = _center;
                view.ViewTwist = _twist;
                view.Height = _height;
                view.Width = _width;
            }
        }
    }
}
