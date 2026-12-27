using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Module.Interior.Services;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.RoomFromPolylineCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>
    /// TPA_ROOM_FROM_PLINE (Triển khai phòng TK1, spec docs/specs/project/room-deploy.md): chọn polyline kín = biên thông thủy (mặt trong tường) → phòng có
    /// BIÊN CỐ ĐỊNH (<see cref="Room.FixedBoundary"/>, ⟳ không tìm lại theo tường). Polyline kiểm tra trước (hở, tự cắt, cạnh quá ngắn, diện tích) — lỗi báo rõ,
    /// không tạo phòng sai. Cạnh cung giữ đúng cung (chia dây cung như tường cong). Polyline giữ nguyên.
    /// </summary>
    public sealed class RoomFromPolylineCommands
    {
        [CommandMethod(InteriorCommandNames.RoomFromPolyline)]
        public void FromPolyline()
        {
            RoomCommands.RunShared("tạo phòng từ polyline", (doc, ed, settings) =>
            {
                var options = new PromptSelectionOptions { MessageForAdding = "\nChọn polyline kín (mặt trong tường của phòng): " };
                var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LWPOLYLINE") });
                PromptSelectionResult selection = ed.GetSelection(options, filter);
                if (selection.Status != PromptStatus.OK)
                {
                    return;
                }

                Database db = doc.Database;
                (string Id, string Name, double Bottom, double Top) level = InteriorRuntime.CurrentLevel();
                List<Room> existing = db.Run(tr => RoomReader.All(tr, db).Select(r => r.Room).ToList());
                int created = 0;
                db.Run(tr =>
                {
                    var renderer = new RoomRenderer(tr, db, settings);
                    int index = 0;
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        index++;
                        var polyline = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                        var vertices = new List<Vector2>();
                        var bulges = new List<double>();
                        for (int i = 0; i < polyline.NumberOfVertices; i++)
                        {
                            Point3d p = polyline.GetPoint3dAt(i);
                            vertices.Add(new Vector2(p.X, p.Y));
                            bulges.Add(polyline.Normal.Z < 0 ? -polyline.GetBulgeAt(i) : polyline.GetBulgeAt(i));
                        }

                        bool closed = polyline.Closed;
                        if (vertices.Count > 3 && vertices[0].IsEqualTo(vertices[vertices.Count - 1], 1))
                        {
                            vertices.RemoveAt(vertices.Count - 1); // khép tay: điểm cuối trùng điểm đầu
                            bulges.RemoveAt(bulges.Count - 1);
                            closed = true;
                        }

                        List<string> errors = RoomGeometry.Validate(vertices, closed, bulges);
                        if (errors.Count > 0)
                        {
                            ed.WriteMessage($"\nTP-Arch: polyline {index}: " + string.Join(" ", errors));
                            continue;
                        }

                        List<Vector2> boundary = RoomGeometry.Densify(vertices, bulges);
                        Vector2 label = RoomGeometry.LabelPoint(boundary);
                        Room? covering = existing.FirstOrDefault(r => r.LevelId == level.Id && RoomRules.Covers(r, label));
                        if (covering != null)
                        {
                            ed.WriteMessage($"\nTP-Arch: polyline {index}: chỗ này đã có phòng {covering.Number} {covering.Name} — bỏ qua.");
                            continue;
                        }

                        RoomDefaults d = InteriorRuntime.Defaults;
                        Room room = RoomRules.Create(boundary, label, RoomRules.NextNumber(existing.Select(r => r.Number)), d.Name);
                        room.FixedBoundary = true;
                        room.FloorFinish = d.FloorFinish;
                        room.WallFinish = d.WallFinish;
                        room.CeilingFinish = d.CeilingFinish;
                        room.LevelId = level.Id;
                        room.LevelElevation = level.Bottom;
                        room.CeilingHeight = RoomRules.DefaultCeiling(level.Top - level.Bottom);
                        int before = renderer.AdoptedMoldings;
                        renderer.Create(room);
                        existing.Add(room);
                        created++;
                        ed.WriteMessage($"\nTP-Arch: {room.Number} {room.Name} — {RoomRules.Area(room):0.00} m² (biên cố định theo polyline)"
                            + RoomCommands.AdoptedText(renderer.AdoptedMoldings - before) + ".");
                    }
                });

                if (created > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã tạo {created} phòng. Bấm tag phòng → bảng nhỏ để đổi tên / hoàn thiện / cao trần.");
                }
            });
        }
    }
}
