using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Geometry;
using Tolerance = TPArch.Core.Geometry.Tolerance;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đồng bộ trục cos sau lệnh AutoCAD (06/12, spec free-drawing câu V4-4b — "kéo, gióng trục cote tương tự trục mặt bằng"): grip đầu nét / STRETCH / MOVE / COPY / ERASE.
    /// Kéo MỘT đầu đang khóa gióng → các đầu thẳng hàng đang khóa của trục cos khác trượt theo (Core <see cref="LevelAxisAlignment.Follow"/>); ký hiệu đi theo đầu nét (nếu còn ở chỗ
    /// đầu cũ); bản COPY thành trục riêng; xóa nét → xóa ký hiệu. KHÔNG trả nét về như cũ (mục 29). Sự kiện chỉ ghi handle (EditSync) — đọc ở đây, một lần sau lệnh.
    /// </summary>
    internal static class LevelAxisSync
    {
        /// <summary>Trong phạm vi có nét trục cos vừa đổi hình / bị xóa / là bản chép → cần gửi lệnh đồng bộ.</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long> scope)
        {
            foreach (long handle in scope)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Polyline))))
                {
                    continue;
                }

                if (id.IsErased)
                {
                    try
                    {
                        if (LevelAxes.IsCarrier(tr.GetObject(id, OpenMode.ForRead, true)))
                        {
                            return true; // xóa nét trục cos → dọn ký hiệu
                        }
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Không mở được nét đã xóa — bỏ qua.
                    }

                    continue;
                }

                var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (LevelAxes.IsCarrier(line) && LevelAxes.TryRead(tr, line) is LevelAxis axis
                    && (axis.StoredLine is null || Moved(axis.StoredLine.Value, LevelAxes.LineOf(line)) || IsCopy(tr, line)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Đồng bộ các trục cos trong phạm vi. Trả câu báo (rỗng = không có gì).</summary>
        public static List<string> Sync(Transaction tr, Database db, LevelAxisContext context, ICollection<long> scope)
        {
            var messages = new List<string>();
            var copied = new List<ObjectId>();
            var lines = new List<ObjectId>();
            foreach (long handle in scope)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id))
                {
                    continue;
                }

                if (id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Polyline))))
                {
                    lines.Add(id);
                }
                else if (!id.IsErased && id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference))))
                {
                    copied.Add(id); // ký hiệu chép cùng nét (COPY) — nhận làm ký hiệu của bản chép
                }
            }

            // Xóa nét → xóa ký hiệu đi kèm (ký hiệu là một phần của đầu trục, như bóng trục).
            foreach (ObjectId id in lines.Where(i => i.IsErased))
            {
                try
                {
                    if (tr.GetObject(id, OpenMode.ForRead, true) is Polyline erased && LevelAxes.IsCarrier(erased))
                    {
                        LevelAxes.EraseParts(tr, db, erased);
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không đọc được nét đã xóa — để ký hiệu lại (người dùng tự xóa).
                }
            }

            List<(ObjectId Id, LevelAxis Axis)> all = LevelAxes.All(tr, db);
            List<LevelAxisEnds> before = all.Select(a => new LevelAxisEnds(a.Axis.Id, a.Axis.StoredLine ?? LevelAxes.LineOf((Polyline)tr.GetObject(a.Id, OpenMode.ForRead)),
                a.Axis.StartFree, a.Axis.EndFree)).ToList();
            var touched = new HashSet<ObjectId>(lines.Where(i => !i.IsErased));
            int adopted = 0;
            foreach (ObjectId id in touched.ToList())
            {
                var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (!LevelAxes.IsCarrier(line) || !(LevelAxes.TryRead(tr, line) is LevelAxis axis))
                {
                    touched.Remove(id);
                    continue;
                }

                if (LevelAxes.AdoptCopy(tr, db, context, id, axis, copied))
                {
                    adopted++;
                    touched.Remove(id); // bản chép: không kéo theo trục khác
                }
            }

            int followed = 0;
            foreach (ObjectId id in touched)
            {
                var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
                if (!(LevelAxes.TryRead(tr, line) is LevelAxis axis))
                {
                    continue;
                }

                Segment2 now = LevelAxes.LineOf(line);
                if (!(axis.StoredLine is Segment2 old))
                {
                    LevelAxes.Convert(tr, db, context, id, axis); // bản cũ: chuyển, không kéo theo
                    continue;
                }

                bool startMoved = Moved(old.Start, now.Start);
                bool endMoved = Moved(old.End, now.End);
                LevelAxes.FollowEnd(tr, db, axis, false, old.Start, now.Start);
                LevelAxes.FollowEnd(tr, db, axis, true, old.End, now.End);
                if (startMoved != endMoved)
                {
                    bool end = endMoved;
                    foreach (LevelAxisEndMove move in LevelAxisAlignment.Follow(before, axis.Id, end, end ? now.End : now.Start))
                    {
                        followed += MoveEnd(tr, db, all, touched, move) ? 1 : 0;
                    }
                }

                axis.Store(now);
                LevelAxes.RefreshMarks(tr, db, context, line, axis, keepUserErased: true); // MIRROR / ROTATE đổi phía hai đầu → ký hiệu theo luật phía; chữ cos / tên giữ đúng
            }

            if (adopted > 0)
            {
                messages.Add($"{adopted} trục cos chép thành trục riêng");
            }

            if (followed > 0)
            {
                messages.Add($"{followed} đầu trục cos thẳng hàng chạy theo");
            }

            if (context.LookChanged)
            {
                LevelAxes.WriteLook(tr, db, context.Look);
            }

            return messages;
        }

        /// <summary>Dời một đầu trục cos (luật gióng / khóa gióng lại) + ký hiệu đi theo; trục người dùng cũng vừa sửa trong cùng lệnh thì không đụng.</summary>
        public static bool MoveEnd(Transaction tr, Database db, List<(ObjectId Id, LevelAxis Axis)> all, ICollection<ObjectId>? skip, LevelAxisEndMove move)
        {
            (ObjectId id, LevelAxis axis) = all.FirstOrDefault(a => a.Axis.Id == move.Id);
            if (id.IsNull || (skip != null && skip.Contains(id)))
            {
                return false;
            }

            var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
            Segment2 now = LevelAxes.LineOf(line);
            Vector2 from = move.End ? now.End : now.Start;
            LevelAxes.SetEnd(line, move.End, move.Point);
            LevelAxes.FollowEnd(tr, db, axis, move.End, from, move.Point);
            axis.Store(LevelAxes.LineOf(line));
            LevelAxes.Write(tr, line, axis);
            TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp(tr, line, axis.Id, TPArch.Core.Interop.BimKinds.LevelAxis);
            return true;
        }

        private static bool Moved(Segment2 a, Segment2 b) => Moved(a.Start, b.Start) || Moved(a.End, b.End);

        private static bool Moved(Vector2 a, Vector2 b) => a.DistanceTo(b) > Tolerance.Length;

        private static bool IsCopy(Transaction tr, Polyline line) =>
            TPArch.Cad.AutoCAD.Interop.Fingerprints.Read(tr, line) is TPArch.Core.Interop.BimFingerprint print && print.Handle != line.Handle.Value;
    }
}
