using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using Tolerance = TPArch.Core.Geometry.Tolerance;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đồng bộ trục cos sau lệnh AutoCAD (06/12, spec free-drawing câu V4-4b — "kéo, gióng trục cote tương tự trục mặt bằng"): grip đầu nét / STRETCH / MOVE / COPY / ERASE.
    /// Kéo MỘT đầu đang khóa gióng → các đầu thẳng hàng đang khóa của trục cos khác trượt theo (Core <see cref="LevelAxisAlignment.Follow"/>); chỉ sửa nét → ký hiệu đi theo đầu nét (nếu còn ở
    /// chỗ đầu cũ), sửa cả nét lẫn ký hiệu → ký hiệu ở đúng chỗ, đúng cỡ, đúng đầu người dùng vừa đặt; bản COPY thành trục riêng; xóa nét → xóa ký hiệu, OOPS → ký hiệu về theo; EXPLODE / BREAK →
    /// ký hiệu ở nguyên chỗ (mục 37). KHÔNG trả nét về như cũ (mục 29). Sự kiện chỉ ghi handle (EditSync) — đọc ở đây, một lần sau lệnh.
    /// </summary>
    internal static class LevelAxisSync
    {
        /// <summary>Lệnh người dùng chỉ đúng một nét để sửa đầu nét đó: các đầu thẳng hàng khác đứng yên (AGENTS mục 31). Kéo grip / STRETCH → chạy theo (spec V4-4b).</summary>
        private static readonly HashSet<string> PicksOne = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "TRIM", "EXTEND", "BREAK", "BREAKATPOINT", "LENGTHEN", "FILLET", "CHAMFER", "JOIN", "PEDIT",
        };

        /// <summary>Trong phạm vi có nét trục cos vừa đổi hình / bị xóa / là bản chép → cần gửi lệnh đồng bộ. Chỉ khi lệnh đó có việc để làm: lệnh không đổi gì vẫn là một bước Undo thừa (mục 20).</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long> scope)
        {
            bool lost = false;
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
                        if (tr.GetObject(id, OpenMode.ForRead, true) is Polyline gone && LevelAxes.IsCarrier(gone))
                        {
                            if (LevelAxes.HasParts(tr, db, gone))
                            {
                                return true; // ký hiệu còn lại: xóa theo nét, hoặc thành block thường
                            }

                            lost = true;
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
                    && (axis.StoredLine is null || Moved(axis.StoredLine.Value, LevelAxes.LineOf(line)) || IsCopy(tr, line) || EditSync.WasRestored(db, handle)))
                {
                    return true;
                }
            }

            return lost && LevelAutoNaming.IsStale(tr, db, (ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings()).DrawingScale); // bộ Tự đánh tên thiếu một trục → tên nhảy lại
        }

        /// <summary>Đồng bộ các trục cos trong phạm vi. Trả câu báo (rỗng = không có gì).</summary>
        public static List<string> Sync(Transaction tr, Database db, LevelAxisContext context, ICollection<long> scope)
        {
            var messages = new List<string>();
            var blocks = new List<ObjectId>();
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
                    blocks.Add(id);
                }
            }

            // Nét chép / lật / dán → nét gốc của nó. Nét gốc mất đúng trong lệnh này (MIRROR bỏ gốc, cắt rồi dán) thì trục vẫn còn: ký hiệu của nó đi theo nét mới (AdoptCopy).
            var sources = new HashSet<long>(lines.Where(i => !i.IsErased && IsCopy(tr, (Polyline)tr.GetObject(i, OpenMode.ForRead)))
                .Select(i => Fingerprints.Read(tr, tr.GetObject(i, OpenMode.ForRead))!.Handle));
            List<ObjectId> copied = sources.Count == 0 ? new List<ObjectId>() : blocks.Where(i => IsCopiedMark(tr, i)).ToList(); // ký hiệu chép cùng nét — là ký hiệu của bản chép

            // Xóa nét → xóa ký hiệu đi kèm (ký hiệu là một phần của đầu trục, như bóng trục). Nét phá ra / nhập vào nét khác → ký hiệu ở lại.
            bool byUser = EditSync.IsErase(EditSync.LastCommand(db));
            foreach (ObjectId id in lines.Where(i => i.IsErased && !sources.Contains(i.Handle.Value)))
            {
                try
                {
                    if (tr.GetObject(id, OpenMode.ForRead, true) is Polyline gone && LevelAxes.IsCarrier(gone))
                    {
                        if (byUser)
                        {
                            LevelAxes.EraseParts(tr, db, gone);
                        }
                        else
                        {
                            LevelAxes.ReleaseParts(tr, db, gone);
                        }
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không đọc được nét đã xóa — để ký hiệu lại (người dùng tự xóa).
                }
            }

            foreach (ObjectId id in lines.Where(i => !i.IsErased && EditSync.WasRestored(db, i.Handle.Value)))
            {
                if (LevelAxes.TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is LevelAxis back)
                {
                    LevelAxes.BringBack(tr, db, id, back);
                }

                EditSync.ForgetRestored(db, id.Handle.Value);
            }

            HashSet<ObjectId> cut = CutPieces(tr, db, lines);
            List<(ObjectId Id, LevelAxis Axis)> all = LevelAxes.All(tr, db);
            List<LevelAxisEnds> before = all.Select(a => new LevelAxisEnds(a.Axis.Id, a.Axis.StoredLine ?? LevelAxes.LineOf((Polyline)tr.GetObject(a.Id, OpenMode.ForRead)),
                a.Axis.StartFree, a.Axis.EndFree)).ToList();
            var touched = new HashSet<ObjectId>(lines.Where(i => !i.IsErased));
            Dictionary<ObjectId, LevelCluster> clusters = ClustersOf(tr, touched);
            Dictionary<ObjectId, double> shifts = CopyShifts(tr, db, context, touched, clusters);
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

                Carry(axis, id, clusters);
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

                if (!cut.Contains(id))
                {
                    bool startMoved = Moved(old.Start, now.Start);
                    bool endMoved = Moved(old.End, now.End);
                    if (startMoved != endMoved && !PicksOne.Contains(EditSync.LastCommand(db)))
                    {
                        bool end = endMoved;
                        foreach (LevelAxisEndMove move in LevelAxisAlignment.Follow(before, axis.Id, end, end ? now.End : now.Start))
                        {
                            followed += MoveEnd(tr, db, all, touched, move) ? 1 : 0;
                        }
                    }

                    if (!scope.Contains(axis.StartMark) && !scope.Contains(axis.EndMark) && LevelAxisMarks.Reversed(old, now))
                    {
                        line.ReverseCurve(); // chỉ sửa nét mà nét quay ngược: ký hiệu bên trái vẫn ở đầu trái
                        now = LevelAxes.LineOf(line);
                    }

                    LevelAxes.FollowEnd(tr, db, axis, false, old, now, scope);
                    LevelAxes.FollowEnd(tr, db, axis, true, old, now, scope);
                    LevelAxisMarks.Keep(axis, context.Look, old, now);
                }

                if (moves.TryGetValue(id, out double moveShift))
                {
                    axis.Cos += moveShift; // dời một trục trong bộ lên / xuống = đổi cos (14/12)
                    recos++;
                }

                Carry(axis, id, clusters);
                axis.Store(now);
                LevelAxes.RefreshMarks(tr, db, context, line, axis, keepUserErased: true);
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

        /// <summary>
        /// Nét trục cos bị CẮT KHÚC (BREAK, TRIM khoét giữa): AutoCAD để lại nét cũ bị ngắn đi + khúc mới chỉ còn dấu, mất dữ liệu → khúc mới làm nét thường, ký hiệu hai đầu ở nguyên chỗ. Trả
        /// các nét bị cắt. <paramref name="lines"/> bỏ khúc mới.
        /// </summary>
        private static HashSet<ObjectId> CutPieces(Transaction tr, Database db, List<ObjectId> lines)
        {
            var cut = new HashSet<ObjectId>();
            foreach (ObjectId id in lines.Where(i => !i.IsErased).ToList())
            {
                var piece = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (!LevelAxes.IsCarrier(piece) || LevelAxes.TryRead(tr, piece) != null)
                {
                    continue;
                }

                long from = LevelAxes.SourceOf(piece);
                lines.Remove(id);
                if (from != 0 && from != id.Handle.Value && db.TryGetObjectId(new Handle(from), out ObjectId source) && !source.IsErased
                    && tr.GetObject(source, OpenMode.ForRead) is Polyline rest && LevelAxes.TryRead(tr, rest)?.StoredLine is Segment2 old
                    && Within(old, LevelAxes.LineOf(rest)) && Within(old, LevelAxes.LineOf(piece)))
                {
                    cut.Add(source);
                }

                LevelAxes.Release(tr, (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true));
            }

            return cut;
        }

        /// <summary><paramref name="part"/> là một khúc ngắn hơn nằm ngay trên <paramref name="whole"/>.</summary>
        private static bool Within(Segment2 whole, Segment2 part) =>
            part.Length < whole.Length - Tolerance.Length && whole.DistanceTo(part.Start) <= Tolerance.Length && whole.DistanceTo(part.End) <= Tolerance.Length;

        /// <summary>Dời một đầu trục cos (luật gióng / khóa gióng lại) + ký hiệu đi theo; trục người dùng cũng vừa sửa trong cùng lệnh thì không đụng.</summary>
        public static bool MoveEnd(Transaction tr, Database db, List<(ObjectId Id, LevelAxis Axis)> all, ICollection<ObjectId>? skip, LevelAxisEndMove move)
        {
            (ObjectId id, LevelAxis axis) = all.FirstOrDefault(a => a.Axis.Id == move.Id);
            if (id.IsNull || (skip != null && skip.Contains(id)))
            {
                return false;
            }

            var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
            Segment2 before = LevelAxes.LineOf(line);
            LevelAxes.SetEnd(line, move.End, move.Point);
            LevelAxes.FollowEnd(tr, db, axis, move.End, before, LevelAxes.LineOf(line));
            axis.Store(LevelAxes.LineOf(line));
            LevelAxes.Write(tr, line, axis);
            Fingerprints.Stamp(tr, line, axis.Id, BimKinds.LevelAxis);
            return true;
        }

        /// <summary>Các nét vừa sửa / vừa chép chia theo cụm cùng một phép (Core <see cref="LevelFrames.Clusters"/>): hình tool ghi lần trước → hình đang có. Chỉ đọc.</summary>
        private static Dictionary<ObjectId, LevelCluster> ClustersOf(Transaction tr, IEnumerable<ObjectId> touched)
        {
            var ids = new List<ObjectId>();
            var edits = new List<(Segment2 Before, Segment2 Now)>();
            foreach (ObjectId id in touched)
            {
                var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (LevelAxes.IsCarrier(line) && LevelAxes.TryRead(tr, line)?.StoredLine is Segment2 before)
                {
                    ids.Add(id);
                    edits.Add((before, LevelAxes.LineOf(line)));
                }
            }

            return LevelFrames.Clusters(edits).SelectMany(c => c.Lines.Select(i => (Id: ids[i], Cluster: c))).ToDictionary(m => m.Id, m => m.Cluster);
        }

        /// <summary>Cả cụm vừa xoay / lật / phóng → hướng "lên" và khoảng vẽ của trục theo cụm: chữ cos giữ nguyên mà bộ vẫn là một bộ (AGENTS mục 37).</summary>
        private static void Carry(LevelAxis axis, ObjectId id, IReadOnlyDictionary<ObjectId, LevelCluster> clusters)
        {
            if (clusters.TryGetValue(id, out LevelCluster? cluster) && cluster.Map is PlanarMap map)
            {
                LevelFrames.Carry(axis, map);
            }
        }

        /// <summary>
        /// Bản COPY dời lên / xuống trong CỘT của bộ gốc → cos mới = cos gốc + phần dời (Core <see cref="LevelSets.CopyShift"/>). Giữ cos (không có trong kết quả) khi: chép ngang
        /// (không dời đứng), chép ra ngoài cột của bộ gốc, chép CẢ bộ (từ 2 trục, cùng một phép — bộ mới ở chỗ khác), chép kèm xoay / lật / phóng cả cụm, hoặc không tìm thấy nét gốc (dán từ
        /// bản vẽ khác). Chỉ đọc.
        /// </summary>
        private static Dictionary<ObjectId, double> CopyShifts(Transaction tr, Database db, LevelAxisContext context, IEnumerable<ObjectId> touched,
            IReadOnlyDictionary<ObjectId, LevelCluster> clusters)
        {
            var copies = new List<(ObjectId Id, LevelAxis Axis, Segment2 Now, ObjectId Source, LevelAxis SourceAxis, double Shift, LevelCluster Cluster)>();
            foreach (ObjectId id in touched)
            {
                var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                if (!LevelAxes.IsCarrier(line) || !(LevelAxes.TryRead(tr, line) is LevelAxis axis) || !(axis.StoredLine is Segment2 stored)
                    || !(Fingerprints.Read(tr, line) is BimFingerprint print) || print.Handle == line.Handle.Value)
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
                copies.Add((id, axis, now, source, sourceAxis, LevelSets.CopyShift(stored, now, LevelAxes.UpOf(line, axis), axis.PerCos), clusters[id]));
            }

            var result = new Dictionary<ObjectId, double>();
            var copyIds = new HashSet<ObjectId>(copies.Select(c => c.Id));
            foreach (IGrouping<LevelCluster, (ObjectId Id, LevelAxis Axis, Segment2 Now, ObjectId Source, LevelAxis SourceAxis, double Shift, LevelCluster Cluster)> group
                in copies.GroupBy(c => c.Cluster).Where(g => !g.Key.Reshaped))
            {
                var sources = new HashSet<ObjectId>(group.Select(c => c.Source));
                foreach ((ObjectId id, LevelAxis axis, Segment2 now, ObjectId source, LevelAxis sourceAxis, double shift, LevelCluster _) in group)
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

                    LevelLine moved = LevelSets.Line(now, sourceAxis, sourceAxis.Cos + shift);
                    double reach = LevelAxes.ReachOf(sourceAxis, context.Settings.DrawingScale);
                    bool inColumn = set.Any(m => LevelSets.SameSet(LevelSets.Line(LevelAxes.LineOf((Polyline)tr.GetObject(m.Id, OpenMode.ForRead)), sourceAxis, m.Axis.Cos), moved, reach));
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

                double shift = LevelSets.CopyShift(old, now, LevelAxes.UpOf(line, axis), axis.PerCos);
                if (Math.Abs(shift) < Tolerance.Length)
                {
                    continue;
                }

                LevelLine at = LevelSets.Line(now, axis, axis.Cos + shift);
                double reach = LevelAxes.ReachOf(axis, context.Settings.DrawingScale);
                if (LevelAxes.FrameLines(tr, db, axis.Frame).Any(f => !touched.Contains(f.Id) && LevelSets.SameSet(f.Line, at, reach)))
                {
                    result[id] = shift;
                }
            }

            return result;
        }

        private static bool Moved(Segment2 a, Segment2 b) => Moved(a.Start, b.Start) || Moved(a.End, b.End);

        private static bool Moved(Vector2 a, Vector2 b) => a.DistanceTo(b) > Tolerance.Length;

        private static bool IsCopy(Transaction tr, Polyline line) =>
            LevelAxes.IsCarrier(line) && Fingerprints.Read(tr, line) is BimFingerprint print && print.Handle != line.Handle.Value;

        private static bool IsCopiedMark(Transaction tr, ObjectId id) =>
            Fingerprints.Read(tr, tr.GetObject(id, OpenMode.ForRead)) is BimFingerprint print && print.Kind == BimKinds.LevelAxis && print.Handle != id.Handle.Value;
    }
}
