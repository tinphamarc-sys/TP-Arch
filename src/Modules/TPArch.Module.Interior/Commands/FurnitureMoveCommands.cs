using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Shortcuts;
using TPArch.Module.Interior.Services;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.FurnitureMoveCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>Tay nắm giữa món đồ (<see cref="FurnitureGripOverrule"/>): dời đúng MỘT món, một bước UNDO, xong vẫn chọn món đó (panel + số đo ảo hiện lại).</summary>
    public sealed class FurnitureMoveCommands
    {
        [CommandMethod(InteriorCommandNames.FurnitureMove, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Move()
        {
            long handle = InteriorRuntime.PendingFurnitureMove;
            InteriorRuntime.PendingFurnitureMove = 0;
            RoomCommands.RunShared("dời đồ nội thất", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                if (handle == 0 || !db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                {
                    id = Selected(ed); // gõ lệnh khi đang chọn một món
                }

                string levelId = InteriorRuntime.CurrentLevel().Id;
                PlacedFurniture? placed = null;
                var shape = new List<Segment2>();
                Func<IReadOnlyList<Vector2>, FurnitureScene>? around = null; // thứ quanh món ở chỗ đang rê tới
                FurnitureFaceScene? faces = null;                           // món trên mặt cắt / mặt đứng
                double lift = 0;                                            // cách sàn thật lúc chưa dời
                double textHeight = 0;
                if (!id.IsNull)
                {
                    db.Run(tr =>
                    {
                        if (tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && FurnitureStore.TryReadAny(tr, reference) is Furniture item
                            && FurnitureSurroundings.Box(tr, item, reference.BlockTableRecord) is FurnitureBox box)
                        {
                            bool standing = item.View != FurnitureView.Plan;
                            textHeight = standing ? FurniturePlaceJig.FaceText(ed) : FurnitureDimsHost.TextHeight(tr, db, levelId);
                            shape = Shape(tr, item, box, reference, textHeight);
                            placed = FurnitureSurroundings.Placed(reference, box, standing ? null : item);
                            if (standing)
                            {
                                FurnitureFaceScene read = faces = FurnitureFaceScene.Read(tr, db, settings); // cả bản vẽ: món có thể sang phòng khác
                                around = corners => read.SceneOf(read.RoomOf(corners, id.Handle.Value), id.Handle.Value);
                                lift = FurnitureFaceEdit.Elevation(placed.Corners, read.RoomOf(placed.Corners, id.Handle.Value)) ?? item.Elevation;
                            }
                            else
                            {
                                FurnitureScene scene = FurnitureSurroundings.Read(tr, db, levelId).Scene(id.Handle.Value);
                                around = corners => scene;
                            }
                        }
                    });
                }

                if (placed is null || around is null)
                {
                    TPArch.UI.Feedback.Toasts.Info("Chọn một món đồ trước", "furniture-move");
                    return;
                }

                InteriorRuntime.FurniturePanel?.Hide(); // hiện lại khi lệnh xong
                Vector3d x = ed.CurrentUserCoordinateSystem.CoordinateSystem3d.Xaxis;
                using (var keys = new OneTouchKeys())
                {
                    var jig = new FurnitureMoveJig(around, placed, shape, textHeight, Math.Atan2(x.Y, x.X), () => keys.Typed) { CanRotate = faces is null };
                    if (faces is FurnitureFaceScene standing)
                    {
                        jig.Level = (corners, reach) => standing.KeepLevel(corners, id.Handle.Value, lift, reach);
                    }

                    keys.Bind(ToolActions.Flip, jig.Flip);
                    if (jig.CanRotate)
                    {
                        keys.Bind(ToolActions.Rotate, jig.Rotate);
                    }

                    PromptResult result;
                    do
                    {
                        jig.Invalidate();
                        result = ed.Drag(jig);
                        if (result.Status == PromptStatus.Keyword && result.StringResult == FurnitureMoveJig.KeyRotate)
                        {
                            jig.Rotate();
                        }
                        else if (result.Status == PromptStatus.Keyword)
                        {
                            jig.Flip();
                        }
                    }
                    while (result.Status == PromptStatus.Keyword);

                    if (result.Status == PromptStatus.OK) // Esc / Space = để nguyên chỗ cũ
                    {
                        Matrix3d move = Matrix3d.Displacement(new Vector3d(jig.Delta.X, jig.Delta.Y, 0)) * jig.Turn;
                        db.Run(tr =>
                        {
                            var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                            if (FurnitureStore.TryReadAny(tr, reference) is Furniture item)
                            {
                                reference.TransformBy(move);
                                if (faces != null && FurnitureFaceEdit.Corners(tr, reference, item) is IReadOnlyList<Vector2> corners)
                                {
                                    FurnitureFaceEdit.Settle(tr, reference, item, null, faces.RoomOf(corners, id.Handle.Value)); // cách sàn mới
                                }

                                FurnitureStore.Save(tr, reference, item);
                                reference.RecordGraphicsModified(true);
                            }
                        });
                    }
                }

                ed.SetImpliedSelection(new[] { id });
            });
        }

        private static ObjectId Selected(Editor ed)
        {
            PromptSelectionResult implied = ed.SelectImplied();
            return implied.Status == PromptStatus.OK && implied.Value?.Count == 1 ? implied.Value.GetObjectIds()[0] : ObjectId.Null;
        }

        /// <summary>Nét đứt của món theo toạ độ bản vẽ: đồ dựng sẵn, mẫu ba mặt = hình thật; block thường, hình quá nhiều nét = khung bao.</summary>
        private static List<Segment2> Shape(Transaction tr, Furniture item, FurnitureBox box, BlockReference reference, double textHeight)
        {
            double dash = textHeight * 0.4, gap = textHeight * 0.2;
            FurnitureModel? model = item.Source == FurnitureSource.File ? FurnitureLibrary.ModelOf(tr, reference.BlockTableRecord) : null;
            List<Segment2>? lines = FurniturePlaceJig.Outline(item, model, dash, gap)
                ?? Dashes.Split(new[] { new Vector2(box.X0, box.Y0), new Vector2(box.X1, box.Y0), new Vector2(box.X1, box.Y1), new Vector2(box.X0, box.Y1) }, true, dash, gap).ToList();
            Matrix3d m = reference.BlockTransform;
            Vector2 Map(Vector2 p)
            {
                Point3d q = p.ToPoint3d().TransformBy(m);
                return new Vector2(q.X, q.Y);
            }

            return lines.Select(s => new Segment2(Map(s.Start), Map(s.End))).ToList();
        }
    }
}
