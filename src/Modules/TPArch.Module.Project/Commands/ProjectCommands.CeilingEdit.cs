using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Sửa nét trần trên mặt bằng bằng dim ảo (spec deploy-components "Sửa nét trần bằng dim ảo" — người dùng chốt 4 câu 29/11):
    /// <list type="bullet">
    /// <item><c>TPA_ROOM_DEPLOY_CEILING_EDIT</c> (bộ theo dõi tự gửi khi bấm MỘT polyline giật cấp / khe LED): tách thành cạnh rời (LINE cùng layer + thẻ nguồn), xóa nét khuất
    /// hắt LED của hình (vẽ lại khi ghép), chọn các cạnh, mở phiên <see cref="CeilingEditSession"/> + dim ảo.</item>
    /// <item><c>TPA_ROOM_DEPLOY_CEILING_EDGE</c> (gõ số trên dim): dời cạnh song song, hai cạnh kề kéo dài / cắt ngắn tới giao (Core <see cref="CeilingEditRules.ShiftEdge"/>).</item>
    /// </list>
    /// Mỗi lệnh một bước UNDO; dữ liệu phòng CHƯA đổi — bỏ chọn mới ghép lại + đồng bộ (câu 3).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployCeilingEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployCeilingEditCommand()
        {
            Run("tách nét trần để sửa", (doc, ed, service) =>
            {
                PromptSelectionResult selection = ed.SelectImplied();
                ObjectId[] ids = selection.Status == PromptStatus.OK && selection.Value != null ? selection.Value.GetObjectIds() : Array.Empty<ObjectId>();
                if (ids.Length != 1)
                {
                    return;
                }

                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                string stepLayer = CeilingEditSession.LayerOf(DeployLayers.CeilingStep, settings);
                string curtainLayer = CeilingEditSession.LayerOf(DeployLayers.CeilingCurtain, settings);
                string ledLayer = CeilingEditSession.LayerOf(DeployLayers.CeilingLed, settings);
                (DeployTag Tag, string Kind, bool Closed, List<long> Lines)? done = db.Run(tr =>
                {
                    if (!(tr.GetObject(ids[0], OpenMode.ForRead) is Polyline polyline) || !(DeployRepresentation.Read(polyline) is DeployTag tag)
                        || tag.SourceKind != DeployParts.CeilingPlan)
                    {
                        return ((DeployTag, string, bool, List<long>)?)null;
                    }

                    bool zone = string.Equals(polyline.Layer, stepLayer, StringComparison.OrdinalIgnoreCase);
                    bool led = string.Equals(polyline.Layer, ledLayer, StringComparison.OrdinalIgnoreCase);
                    if (!zone && !led)
                    {
                        return null;
                    }

                    bool closed = zone && polyline.Closed;
                    List<Vector2> points = Enumerable.Range(0, polyline.NumberOfVertices).Select(i => polyline.GetPoint2dAt(i)).Select(p => new Vector2(p.X, p.Y)).ToList();
                    var lines = new List<long>();
                    foreach (Segment2 edge in CeilingEditRules.Explode(points, polyline.Closed))
                    {
                        var line = new Line(new Point3d(edge.Start.X, edge.Start.Y, polyline.Elevation), new Point3d(edge.End.X, edge.End.Y, polyline.Elevation));
                        line.SetPropertiesFrom(polyline); // cùng layer / màu / kiểu nét / tỉ lệ nét
                        tr.AppendToCurrentSpace(db, line);
                        DeployRepresentation.Write(line, tag); // cùng thẻ nguồn: bấm một cạnh vẫn mở panel Trần
                        lines.Add(line.Handle.Value);
                    }

                    if (lines.Count == 0)
                    {
                        return null;
                    }

                    if (zone)
                    {
                        // "Ẩn nét đứt khe": nét khuất hắt LED của hình (polyline kín nguồn trần, không thuộc 3 layer nét trần) — vẽ lại khi ghép.
                        RoomDeploy? deploy = ViewReader.All(tr, db).RoomDeploys.Select(d => d.Deploy).FirstOrDefault(d => d.Id == tag.DeployId);
                        foreach (long handle in deploy?.Handles ?? new List<long>())
                        {
                            if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is Polyline cove && cove.Closed
                                && DeployRepresentation.Read(cove) is DeployTag own && own.SourceKind == DeployParts.CeilingPlan && own.View == tag.View
                                && !new[] { stepLayer, curtainLayer, ledLayer }.Any(l => string.Equals(cove.Layer, l, StringComparison.OrdinalIgnoreCase)))
                            {
                                cove.UpgradeOpen();
                                cove.Erase();
                            }
                        }
                    }

                    polyline.UpgradeOpen();
                    polyline.Erase();
                    return (tag, zone ? CeilingEditSession.Zone : CeilingEditSession.Led, closed, lines);
                });

                if (!(done is (DeployTag doneTag, string kind, bool isClosed, List<long> handles)))
                {
                    return;
                }

                CeilingEditSession.Start(doc, doneTag.DeployId, doneTag.View, kind, isClosed, handles);
                ed.SetImpliedSelection(CeilingEditSession.LiveIds(doc).ToArray()); // grip từng cạnh
                CeilingEditSession.Refresh(doc, service);
            });
        }

        [CommandMethod(ProjectCommandNames.RoomDeployCeilingEdge, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployCeilingEdgeCommand()
        {
            Run("dời cạnh nét trần", (doc, ed, service) =>
            {
                (int Index, double Value)? pending = CeilingEditSession.PendingEdge;
                CeilingEditSession.PendingEdge = null;
                if (!(pending is (int index, double value)) || !CeilingEditSession.IsFor(doc) || index < 0 || index >= CeilingEditSession.Dims.Count)
                {
                    return;
                }

                TempDim dim = CeilingEditSession.Dims[index];
                Vector2 delta = CeilingEditRules.MoveFor(dim, value, CeilingEditSession.Unit);
                Database db = doc.Database;
                List<long> handles = db.Run(tr =>
                {
                    List<ObjectId> live = CeilingEditSession.LiveIds(doc);
                    if (live.Count == 0)
                    {
                        return new List<long>();
                    }

                    (List<Vector2> points, bool closed) = CeilingEditSession.Shape(tr, live);
                    List<Segment2> edges = CeilingEditRules.Explode(CeilingEditRules.ShiftEdge(points, closed, dim.Segment, delta), closed);
                    var lines = live.Select(id => (Line)tr.GetObject(id, OpenMode.ForWrite)).ToList();
                    var result = new List<long>();
                    for (int i = 0; i < Math.Max(lines.Count, edges.Count); i++)
                    {
                        if (i >= edges.Count)
                        {
                            lines[i].Erase(); // cạnh thẳng hàng đã gộp
                            continue;
                        }

                        Line line;
                        if (i < lines.Count)
                        {
                            line = lines[i];
                        }
                        else
                        {
                            line = new Line();
                            line.SetPropertiesFrom(lines[0]);
                            tr.AppendToCurrentSpace(db, line);
                            if (DeployRepresentation.Read(lines[0]) is DeployTag tag)
                            {
                                DeployRepresentation.Write(line, tag);
                            }
                        }

                        line.StartPoint = new Point3d(edges[i].Start.X, edges[i].Start.Y, line.StartPoint.Z);
                        line.EndPoint = new Point3d(edges[i].End.X, edges[i].End.Y, line.EndPoint.Z);
                        result.Add(line.Handle.Value);
                    }

                    return result;
                });

                CeilingEditSession.SetHandles(handles);
                ed.SetImpliedSelection(CeilingEditSession.LiveIds(doc).ToArray());
                CeilingEditSession.Refresh(doc, service);
            });
        }
    }
}
