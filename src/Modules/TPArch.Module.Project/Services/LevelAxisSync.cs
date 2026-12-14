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
            Dictionary<ObjectId, double> shifts = CopyShifts(tr, db, context, touched);
            Dictionary<ObjectId, double> moves = MoveShifts(tr, db, context, touched);
            int adopted = 0;
            int added = 0;
            foreach (ObjectId id in touched.ToList())
            {
                var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (!LevelAxes.IsCarrier(line) || !(LevelAxes.TryRead(tr, line) is LevelAxis axis))
                {
                    touched.Remove(id);
                    continue;
                }

                if (shifts.TryGetValue(id, out double shift))
                {
                    axis.Cos += shift; // chép một trục trong bộ lên / xuống = thêm tầng ở cos mới (14/12)
                    axis.LevelId = string.Empty; // bản chép Đồng bộ dời cos → thành cos riêng
                    added++;
                }

                if (LevelAxes.AdoptCopy(tr, db, context, id, axis, copied))
                {
                    adopted++;
                    touched.Remove(id); // bản chép: không kéo theo trục khác
                }
            }

            int followed = 0;
            int recos = 0;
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

                if (moves.TryGetValue(id, out double moveShift))
                {
                    axis.Cos += moveShift; // dời một trục trong bộ lên / xuống = đổi cos (14/12)
                    recos++;
                }

                axis.Store(now);
                LevelAxes.RefreshMarks(tr, db, context, line, axis, keepUserErased: true); // MIRROR / ROTATE đổi phía hai đầu → ký hiệu theo luật phía; chữ cos / tên giữ đúng
            }

            if (added > 0)
            {
                messages.Add($"thêm {added} cao độ theo chỗ chép");
            }
            else if (adopted > 0)
            {
                messages.Add($"{adopted} trục cos chép thành trục riêng");
            }

            if (recos > 0)
            {
                messages.Add($"{recos} trục cos đổi cos theo chỗ dời");
            }

            if (followed > 0)
            {
                messages.Add($"{followed} đầu trục cos thẳng hàng chạy theo");
            }

            int renamed = LevelAutoNaming.RenumberAll(tr, db, context); // bộ Tự đánh tên: thêm / xóa / dời trục → tên nhảy lại theo cos (14/12)
            if (renamed > 0)
            {
                messages.Add($"đánh lại tên {renamed} trục cos");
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

        /// <summary>
        /// Bản COPY dời lên / xuống trong CỘT của bộ gốc → cos mới = cos gốc + phần dời (Core <see cref="LevelSets.CopyShift"/>). Giữ cos (không có trong kết quả) khi: chép ngang
        /// (không dời đứng), chép ra ngoài cột của bộ gốc, chép CẢ bộ (từ 2 trục, cùng một vectơ — bộ mới ở chỗ khác), hoặc không tìm thấy nét gốc (dán từ bản vẽ khác). Chỉ đọc.
        /// </summary>
        private static Dictionary<ObjectId, double> CopyShifts(Transaction tr, Database db, LevelAxisContext context, IEnumerable<ObjectId> touched)
        {
            var copies = new List<(ObjectId Id, LevelAxis Axis, Segment2 Now, ObjectId Source, LevelAxis SourceAxis, double Shift, string Move)>();
            foreach (ObjectId id in touched)
            {
                var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (!LevelAxes.IsCarrier(line) || !(LevelAxes.TryRead(tr, line) is LevelAxis axis) || !(axis.StoredLine is Segment2 stored)
                    || !(TPArch.Cad.AutoCAD.Interop.Fingerprints.Read(tr, line) is TPArch.Core.Interop.BimFingerprint print) || print.Handle == line.Handle.Value)
                {
                    continue;
                }

                if (!db.TryGetObjectId(new Handle(print.Handle), out ObjectId source) || source.IsErased
                    || !(tr.GetObject(source, OpenMode.ForRead) is Polyline sourceLine) || !(LevelAxes.TryRead(tr, sourceLine) is LevelAxis sourceAxis)
                    || sourceAxis.Id != axis.Id)
                {
                    continue; // nét gốc không còn / không phải gốc của bản chép (dán từ bản vẽ khác)
                }

                Segment2 now = LevelAxes.LineOf(line);
                Vector2 move = ((now.Start + now.End) / 2) - ((stored.Start + stored.End) / 2);
                string key = $"{Math.Round(move.X)}|{Math.Round(move.Y)}";
                copies.Add((id, axis, now, source, sourceAxis, LevelSets.CopyShift(stored, now, LevelAxes.UpOf(line, axis)), key));
            }

            var result = new Dictionary<ObjectId, double>();
            var copyIds = new HashSet<ObjectId>(copies.Select(c => c.Id));
            foreach (IGrouping<string, (ObjectId Id, LevelAxis Axis, Segment2 Now, ObjectId Source, LevelAxis SourceAxis, double Shift, string Move)> group in copies.GroupBy(c => c.Move))
            {
                var sources = new HashSet<ObjectId>(group.Select(c => c.Source));
                foreach ((ObjectId id, LevelAxis axis, Segment2 now, ObjectId source, LevelAxis sourceAxis, double shift, string _) in group)
                {
                    if (Math.Abs(shift) < Tolerance.Length)
                    {
                        continue;
                    }

                    List<(ObjectId Id, LevelAxis Axis)> set = LevelAxes.SetOf(tr, db, source, sourceAxis, context.Settings.DrawingScale)
                        .Where(m => !copyIds.Contains(m.Id)).ToList();
                    if (set.Count >= 2 && set.All(m => sources.Contains(m.Id)))
                    {
                        continue; // chép cả bộ → bộ mới, giữ cos
                    }

                    LevelLine moved = LevelSets.Line(now, sourceAxis.Cos + shift, sourceAxis.Angle);
                    double reach = LevelAxes.ReachOf(sourceAxis, context.Settings.DrawingScale);
                    bool inColumn = set.Any(m => LevelSets.SameSet(
                        LevelSets.Line(LevelAxes.LineOf((Polyline)tr.GetObject(m.Id, OpenMode.ForRead)), m.Axis.Cos, sourceAxis.Angle), moved, reach));
                    if (inColumn)
                    {
                        result[id] = sourceAxis.Cos + shift - axis.Cos;
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Trục cos RIÊNG bị dời NGUYÊN nét (MOVE, grip giữa) lên / xuống mà vẫn nằm trong cột của bộ (cùng ±0.000 với trục KHÔNG dời bên cạnh sau khi tính cos mới) → cos mới =
        /// cos + phần dời (14/12, như Revit: dời cao độ = đổi cos). Dời cả bộ (không còn trục đứng yên cùng bộ) / xoay / lật / kéo một đầu → giữ cos. Trục Đồng bộ giữ (theo Bảng
        /// cao độ). Chỉ đọc.
        /// </summary>
        private static Dictionary<ObjectId, double> MoveShifts(Transaction tr, Database db, LevelAxisContext context, ICollection<ObjectId> touched)
        {
            var result = new Dictionary<ObjectId, double>();
            foreach (ObjectId id in touched)
            {
                var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (!LevelAxes.IsCarrier(line) || !(LevelAxes.TryRead(tr, line) is LevelAxis axis) || axis.Synced || !(axis.StoredLine is Segment2 old) || IsCopy(tr, line))
                {
                    continue;
                }

                Segment2 now = LevelAxes.LineOf(line);
                if ((now.Start - old.Start).DistanceTo(now.End - old.End) > Tolerance.Length)
                {
                    continue; // kéo một đầu / xoay / lật — không phải dời nguyên nét
                }

                double shift = LevelSets.CopyShift(old, now, LevelAxes.UpOf(line, axis));
                if (Math.Abs(shift) < Tolerance.Length)
                {
                    continue;
                }

                LevelLine at = LevelSets.Line(now, axis.Cos + shift, axis.Angle);
                double reach = LevelAxes.ReachOf(axis, context.Settings.DrawingScale);
                if (LevelAxes.FrameLines(tr, db, axis.Angle).Any(f => !touched.Contains(f.Id) && LevelSets.SameSet(f.Line, at, reach)))
                {
                    result[id] = shift;
                }
            }

            return result;
        }

        private static bool Moved(Segment2 a, Segment2 b) => Moved(a.Start, b.Start) || Moved(a.End, b.End);

        private static bool Moved(Vector2 a, Vector2 b) => a.DistanceTo(b) > Tolerance.Length;

        private static bool IsCopy(Transaction tr, Polyline line) =>
            TPArch.Cad.AutoCAD.Interop.Fingerprints.Read(tr, line) is TPArch.Core.Interop.BimFingerprint print && print.Handle != line.Handle.Value;
    }
}
