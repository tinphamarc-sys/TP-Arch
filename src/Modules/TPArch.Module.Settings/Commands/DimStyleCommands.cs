using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.UI.Feedback;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.DimStyleCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>
    /// Mục KIỂU DIM của tab ⚙ Tiêu chuẩn (người dùng chốt 19/12, spec docs/specs/settings/dim-style.md): hút một dim làm mẫu; "Áp dim chọn" = các ô đã đổi trên tab đặt riêng lên
    /// dim chọn (kiểu dim không đổi), Khoảng lớp dời các hàng dim đã chọn cho cách đều.
    /// </summary>
    public sealed class DimStyleCommands
    {
        private const string ToastGroup = "settings.dim";

        [CommandMethod(SettingsCommandNames.DimSamplePick, CommandFlags.Modal | CommandFlags.NoUndoMarker | CommandFlags.NoHistory)]
        public void SamplePick()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            var options = new PromptEntityOptions("\nChọn dim làm mẫu: ");
            options.SetRejectMessage("\nChỉ chọn dim.");
            options.AddAllowedClass(typeof(Dimension), false);
            PromptEntityResult picked = doc.Editor.GetEntity(options);
            if (picked.Status != PromptStatus.OK)
            {
                return;
            }

            try
            {
                DimReading? reading = doc.ReadOnly(tr => tr.GetObject(picked.ObjectId, OpenMode.ForRead) is Dimension dim ? DimStyles.Read(tr, dim) : null);
                if (reading != null)
                {
                    StandardsPick.RaiseDimPicked(reading);
                }
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Không đọc được dim.", ex);
                doc.Editor.WriteMessage("\nTP-Arch: không đọc được dim — " + ex.Message);
            }
        }

        [CommandMethod(SettingsCommandNames.DimApply, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Apply()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            DimApplyRequest? request = StandardsPick.PendingDimApply;
            StandardsPick.PendingDimApply = null;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            if (request is null || request.Fields.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: đổi một ô ở mục Kiểu dim trên tab ⚙ Tiêu chuẩn trước.");
                return;
            }

            ObjectId[]? ids = SelectDims(ed);
            if (ids is null)
            {
                return;
            }

            try
            {
                int done = 0;
                int skipped = 0;
                doc.Database.Run(tr =>
                {
                    var rows = new List<DimRowItem>();
                    var dims = new List<ObjectId>();
                    double spacing = 0;
                    foreach (ObjectId id in ids)
                    {
                        try
                        {
                            if (!(tr.GetObject(id, OpenMode.ForWrite, false, false) is Dimension dim))
                            {
                                continue;
                            }

                            double factor = DimStyleRules.ModelFactor(dim.Dimscale, dim.Dimtxt, request.DrawingScale);
                            DimStyles.ApplyOverrides(tr, doc.Database, dim, request.Spec, request.Fields, factor);
                            if (spacing <= 0)
                            {
                                spacing = request.Spec.BaselineSpacing * factor * (dim.Dimscale > 1 ? dim.Dimscale : 1);
                            }

                            DimRowItem? row = Row(dims.Count, dim);
                            if (row != null)
                            {
                                rows.Add(row);
                                dims.Add(id);
                            }

                            done++;
                        }
                        catch (Autodesk.AutoCAD.Runtime.Exception)
                        {
                            skipped++; // layer khóa…
                        }
                    }

                    if (request.Fields.Contains(DimField.BaselineSpacing) && rows.Count > 1)
                    {
                        foreach (KeyValuePair<int, double> move in DimRows.Respace(rows, spacing))
                        {
                            var dim = (Dimension)tr.GetObject(dims[move.Key], OpenMode.ForWrite);
                            Move(dim, rows[move.Key].Angle, move.Value);
                        }
                    }
                });

                if (done == 0)
                {
                    Toasts.Warning(skipped > 0 ? "Dim chọn nằm trên layer khóa — chưa áp được" : "Không có dim trong vùng chọn", ToastGroup);
                    return;
                }

                string what = DimStyleRules.Describe(request.Fields);
                string message = "Đã áp " + what + " cho " + done + " dim" + (skipped > 0 ? " · bỏ qua " + skipped + " dim trên layer khóa" : string.Empty);
                Toasts.Success(message, ToastGroup);
                ed.WriteMessage("\nTP-Arch: " + message + ".");
                StandardsPick.RaiseDimApplied();
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi áp dim chọn.", ex);
                Toasts.Error("Chưa áp được — " + ex.Message, ToastGroup);
                ed.WriteMessage("\nTP-Arch: lỗi khi áp dim — " + ex.Message);
            }
        }

        /// <summary>Vùng chọn sẵn (chỉ dim) → dùng luôn; không có → hỏi chọn / quét dim, Enter = xong.</summary>
        private static ObjectId[]? SelectDims(Editor ed)
        {
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "DIMENSION") });
            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value != null && implied.Value.Count > 0)
            {
                ed.SetImpliedSelection(Array.Empty<ObjectId>());
                ObjectId[] all = implied.Value.GetObjectIds();
                ObjectId[] dims = all.Where(id => id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Dimension)))).ToArray();
                if (dims.Length > 0)
                {
                    return dims;
                }
            }

            var options = new PromptSelectionOptions { MessageForAdding = "\nChọn dim để áp [Enter = xong]: " };
            PromptSelectionResult result = ed.GetSelection(options, filter);
            return result.Status == PromptStatus.OK && result.Value != null && result.Value.Count > 0 ? result.Value.GetObjectIds() : null;
        }

        /// <summary>Dim thẳng (Rotated / Aligned) → toạ độ đường dim + gốc gióng gần nhất trên pháp tuyến (hướng quy về 0..180°); dim khác → null (không dời).</summary>
        private static DimRowItem? Row(int index, Dimension dim)
        {
            Point3d line;
            Point3d x1;
            Point3d x2;
            double angle;
            if (dim is RotatedDimension rotated)
            {
                line = rotated.DimLinePoint;
                x1 = rotated.XLine1Point;
                x2 = rotated.XLine2Point;
                angle = rotated.Rotation;
            }
            else if (dim is AlignedDimension aligned)
            {
                line = aligned.DimLinePoint;
                x1 = aligned.XLine1Point;
                x2 = aligned.XLine2Point;
                angle = Math.Atan2(x2.Y - x1.Y, x2.X - x1.X);
            }
            else
            {
                return null;
            }

            angle = Normalize(angle);
            double nx = -Math.Sin(angle);
            double ny = Math.Cos(angle);
            double offset = (line.X * nx) + (line.Y * ny);
            double o1 = (x1.X * nx) + (x1.Y * ny);
            double o2 = (x2.X * nx) + (x2.Y * ny);
            double origin = Math.Abs(o1 - offset) <= Math.Abs(o2 - offset) ? o1 : o2;
            return new DimRowItem(index, angle, offset, origin);
        }

        private static void Move(Dimension dim, double angle, double delta)
        {
            var shift = new Vector3d(-Math.Sin(angle) * delta, Math.Cos(angle) * delta, 0);
            if (dim is RotatedDimension rotated)
            {
                rotated.DimLinePoint += shift;
            }
            else if (dim is AlignedDimension aligned)
            {
                aligned.DimLinePoint += shift;
            }
        }

        private static double Normalize(double angle)
        {
            double a = angle % Math.PI;
            if (a < 0)
            {
                a += Math.PI;
            }

            return Math.PI - a < 1e-9 ? 0 : a;
        }
    }
}
