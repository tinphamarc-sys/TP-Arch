using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// <c>TPA_ROOM_DEPLOY_CEILING_EDGE</c> — gõ số trên dim ảo của nét trần (spec deploy-components "Sửa nét trần bằng dim ảo"): dời MỘT cạnh của polyline giật cấp / khe LED
    /// song song, hai cạnh kề kéo dài / cắt ngắn tới giao (Core <see cref="CeilingEditRules.ShiftEdge"/>). Chỉ sửa đỉnh của chính polyline — KHÔNG vẽ lại bộ (người dùng 29/11:
    /// sửa trần phải mượt, không lag); bỏ chọn mới đồng bộ mặt cắt. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployCeilingEdge, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployCeilingEdgeCommand()
        {
            Run("dời cạnh nét trần", (doc, ed, service) =>
            {
                (int Index, double Value)? pending = CeilingEditSession.PendingEdge;
                CeilingEditSession.PendingEdge = null;
                if (!(pending is (int index, double value)) || !CeilingEditSession.IsFor(doc) || index < 0 || index >= CeilingEditSession.Dims.Count
                    || !(CeilingEditSession.LiveId(doc) is ObjectId id))
                {
                    return;
                }

                TempDim dim = CeilingEditSession.Dims[index];
                Vector2 delta = CeilingEditRules.MoveFor(dim, value, CeilingEditSession.Unit);
                bool moved = doc.Database.Run(tr =>
                {
                    (List<Vector2> points, bool closed) = CeilingEditSession.Shape(tr, id);
                    List<Vector2> shifted = CeilingEditRules.ShiftEdge(points, closed, dim.Segment, delta);
                    if (shifted.Count != points.Count || !(tr.GetObject(id, OpenMode.ForWrite) is Polyline polyline))
                    {
                        return false;
                    }

                    for (int i = 0; i < shifted.Count; i++)
                    {
                        polyline.SetPointAt(i, new Point2d(shifted[i].X, shifted[i].Y));
                    }

                    return true;
                });

                if (moved)
                {
                    CeilingEditSession.Edited = true;
                }

                ed.SetImpliedSelection(new[] { id }); // giữ chọn → grip + dim tiếp
                CeilingEditSession.Refresh(doc, service);
            });
        }
    }
}
