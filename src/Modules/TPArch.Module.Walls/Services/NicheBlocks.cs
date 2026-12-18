using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Vẽ HỐC TƯỜNG (spec walls/niche.md): MỘT bản chèn block có tên <c>TPA_HOC_…</c> (Core <see cref="NicheRules.BlockName"/>, định nghĩa dùng chung theo hình) gồm vùng che
    /// (wipeout — khoét nét mặt tường, kể cả nét CAD / nền đối tác), nét tường cắt quanh hốc (layer mép tường), polyline kín nét thấy (layer nét thấy) + thuộc tính ẩn
    /// RONG / SAU / BAU / CAO / MA; dữ liệu <see cref="NicheStorage"/> trên bản chèn, vân tay <see cref="BimKinds.Niche"/>. Chỗ đặt = bản chèn: MOVE / ROTATE / MIRROR là hốc theo.
    /// </summary>
    internal static class NicheBlocks
    {
        /// <summary>Định nghĩa block cho hình của <paramref name="niche"/> (có rồi → dùng lại).</summary>
        public static ObjectId EnsureDefinition(Transaction tr, Database db, ProjectSettings settings, WallNiche niche)
        {
            string name = NicheRules.BlockName(niche);
            ObjectId found = ToolBlocks.Find(tr, db, name);
            if (!found.IsNull)
            {
                return found;
            }

            ObjectId id = ToolBlocks.Create(tr, db, name, "TP-Arch: hốc tường");
            var block = (BlockTableRecord)tr.GetObject(id, OpenMode.ForWrite);
            NichePlan plan = NicheRules.Plan(niche);
            ObjectId cutLayer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.WallEdge));
            ObjectId seenLayer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.Seen));

            void Add(Entity entity, ObjectId layer)
            {
                entity.SetDatabaseDefaults(db);
                entity.LayerId = layer;
                block.AppendEntity(entity);
                tr.AddNewlyCreatedDBObject(entity, true);
            }

            if (plan.Mask.Count >= 3)
            {
                try
                {
                    var points = new Point2dCollection();
                    foreach (Vector2 p in plan.Mask.Concat(new[] { plan.Mask[0] }))
                    {
                        points.Add(new Point2d(p.X, p.Y));
                    }

                    var wipeout = new Wipeout();
                    wipeout.SetDatabaseDefaults(db);
                    wipeout.SetFrom(points, Vector3d.ZAxis);
                    Add(wipeout, seenLayer); // khung wipeout (WIPEOUTFRAME = 1) trùng nét thấy miệng hốc → cùng layer, không lạc màu
                }
                catch (Autodesk.AutoCAD.Runtime.Exception ex)
                {
                    WallsRuntime.Logger?.Error("Không tạo được wipeout cho hốc tường.", ex);
                }
            }

            foreach (List<Vector2> cut in plan.Cut.Where(c => c.Count >= 2))
            {
                Add(Poly(cut, closed: false), cutLayer);
            }

            if (plan.Seen.Count >= 3)
            {
                Add(Poly(plan.Seen, closed: true), seenLayer);
            }

            foreach ((string tag, string prompt) in NicheRules.AttributeTags)
            {
                var attribute = new AttributeDefinition
                {
                    Tag = tag,
                    Prompt = prompt,
                    TextString = string.Empty,
                    Height = 50,
                    Invisible = true,
                    LockPositionInBlock = false,
                    Position = Point3d.Origin,
                };
                Add(attribute, db.LayerZero);
            }

            return id;
        }

        /// <summary>
        /// Chèn hốc mới / vẽ lại hốc có sẵn (<paramref name="existing"/>): hình đổi → thay định nghĩa (giữ chỗ / góc / lật người dùng đặt), thuộc tính theo số, dữ liệu + vân tay.
        /// Trả bản chèn.
        /// </summary>
        public static ObjectId Render(Transaction tr, Database db, ProjectSettings settings, WallNiche niche, BlockReference? existing, Vector2 origin, Vector2 dir)
        {
            NicheRules.Normalize(niche);
            ObjectId definition = EnsureDefinition(tr, db, settings, niche);
            BlockReference reference;
            if (existing != null && !existing.IsErased)
            {
                reference = (BlockReference)tr.GetObject(existing.ObjectId, OpenMode.ForWrite);
                if (reference.BlockTableRecord != definition)
                {
                    reference.BlockTableRecord = definition;
                }
            }
            else
            {
                var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForWrite);
                reference = new BlockReference(new Point3d(origin.X, origin.Y, 0), definition) { Rotation = Math.Atan2(dir.Y, dir.X) };
                reference.SetDatabaseDefaults(db);
                reference.LayerId = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.WallEdge));
                space.AppendEntity(reference);
                tr.AddNewlyCreatedDBObject(reference, true);
            }

            ToolBlocks.SetAttributes(tr, reference, NicheRules.AttributeValues(niche), ToolBlocks.MovedAttributes(tr, reference));
            EnvelopeStore.Write(tr, reference, NicheStorage.Serializer.Wrap(niche));
            Fingerprints.Stamp(tr, reference, niche.Id, BimKinds.Niche);
            DrawOnTop(tr, reference);
            return reference.ObjectId;
        }

        /// <summary>
        /// Đặt lại chỗ của bản chèn theo <paramref name="placed"/> (gốc + hướng, không co giãn / lật) — dùng khi lật mặt hốc. Dữ liệu (rộng / sâu) đã theo hệ số co giãn cũ.
        /// </summary>
        public static void Place(Transaction tr, BlockReference reference, Vector2 origin, Vector2 dir)
        {
            var writable = (BlockReference)tr.GetObject(reference.ObjectId, OpenMode.ForWrite);
            Matrix3d target = Matrix3d.Displacement(new Vector3d(origin.X, origin.Y, 0)) * Matrix3d.Rotation(Math.Atan2(dir.Y, dir.X), Vector3d.ZAxis, Point3d.Origin);
            writable.TransformBy(target * writable.BlockTransform.Inverse()); // TransformBy: thuộc tính đi theo (AGENTS mục 29)
        }

        /// <summary>Hốc nằm trên mọi nét khác (vùng che phải che nét tường / nét đối tác vẽ trước).</summary>
        private static void DrawOnTop(Transaction tr, BlockReference reference)
        {
            try
            {
                var owner = (BlockTableRecord)tr.GetObject(reference.OwnerId, OpenMode.ForRead);
                var order = (DrawOrderTable)tr.GetObject(owner.DrawOrderTableId, OpenMode.ForWrite);
                order.MoveToTop(new ObjectIdCollection { reference.ObjectId });
            }
            catch (Autodesk.AutoCAD.Runtime.Exception ex)
            {
                WallsRuntime.Logger?.Error("Không đưa hốc lên trên.", ex);
            }
        }

        private static Polyline Poly(IReadOnlyList<Vector2> points, bool closed)
        {
            var polyline = new Polyline();
            for (int i = 0; i < points.Count; i++)
            {
                polyline.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0, 0, 0);
            }

            polyline.Closed = closed;
            return polyline;
        }
    }
}
