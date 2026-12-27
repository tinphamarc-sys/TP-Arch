using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Tự đánh tên trục cos (14/12 — ô "Tự đánh" trên mini panel; luật Core <see cref="LevelAutoNames"/>): bộ có trục Riêng bật <see cref="LevelAxis.AutoName"/> → tên các trục
    /// Riêng của bộ đánh lại theo cos. Trục Đồng bộ giữ tên tầng của Bảng cao độ. Chỉ ghi trục đổi tên (mục 33). Chạy trong giao dịch của lệnh gọi (một bước UNDO).
    /// </summary>
    internal static class LevelAutoNaming
    {
        /// <summary>Đánh lại tên một bộ (bộ không có trục Tự đánh → không làm gì). Trả số trục đổi tên.</summary>
        public static int Renumber(Transaction tr, Database db, LevelAxisContext context, IReadOnlyList<(ObjectId Id, LevelAxis Axis)> set)
        {
            int count = 0;
            foreach ((ObjectId id, LevelAxis axis, string? name) in Pending(set))
            {
                axis.AutoName = true;
                if (name != null)
                {
                    LevelAxes.Shift(tr, db, context, id, axis, 0, name);
                    count++;
                }
                else
                {
                    var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
                    LevelAxes.Write(tr, line, axis);
                    TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp(tr, line, axis.Id, TPArch.Core.Interop.BimKinds.LevelAxis);
                }
            }

            return count;
        }

        /// <summary>Các trục của một bộ phải ghi lại: tên mới theo cos (null = tên đã đúng), hoặc trục mới nhập bộ đã tự đánh (bản chép từ bộ khác).</summary>
        private static List<(ObjectId Id, LevelAxis Axis, string? Name)> Pending(IReadOnlyList<(ObjectId Id, LevelAxis Axis)> set)
        {
            List<(ObjectId Id, LevelAxis Axis)> own = set.Where(m => !m.Axis.Synced).ToList();
            if (!own.Any(m => m.Axis.AutoName))
            {
                return new List<(ObjectId, LevelAxis, string?)>();
            }

            List<string> names = LevelAutoNames.For(own.Select(m => (m.Axis.Cos, m.Axis.Name ?? string.Empty)).ToList());
            return own.Select((m, i) => (m.Id, m.Axis, names[i].Length > 0 && !string.Equals(names[i], m.Axis.Name, StringComparison.Ordinal) ? names[i] : null))
                .Where(m => m.Item3 != null || !m.Axis.AutoName).ToList();
        }

        /// <summary>Có bộ nào tên đang không khớp cos (vừa xóa một trục…) → lệnh đồng bộ có việc để làm. Chỉ đọc.</summary>
        public static bool IsStale(Transaction tr, Database db, double drawingScale) => Sets(tr, db, drawingScale, null).Any(set => Pending(set).Count > 0);

        /// <summary>Đánh lại mọi bộ có trục Tự đánh (sau COPY / ERASE / grip, Cos đơn, Quét…). <paramref name="replace"/>: trục đang sửa dở trong lệnh (dùng bản trong bộ nhớ). Trả số trục đổi tên.</summary>
        public static int RenumberAll(Transaction tr, Database db, LevelAxisContext context, (ObjectId Id, LevelAxis Axis)? replace = null)
        {
            int count = 0;
            foreach (List<(ObjectId Id, LevelAxis Axis)> set in Sets(tr, db, context.Settings.DrawingScale, replace))
            {
                count += Renumber(tr, db, context, set);
            }

            return count;
        }

        /// <summary>Các bộ có trục Riêng bật Tự đánh.</summary>
        private static IEnumerable<List<(ObjectId Id, LevelAxis Axis)>> Sets(Transaction tr, Database db, double drawingScale, (ObjectId Id, LevelAxis Axis)? replace)
        {
            var done = new HashSet<ObjectId>();
            foreach ((ObjectId id, LevelAxis stored) in LevelAxes.All(tr, db))
            {
                LevelAxis axis = replace is { } r && r.Id == id ? r.Axis : stored;
                if (done.Contains(id) || axis.Synced || !axis.AutoName)
                {
                    continue;
                }

                List<(ObjectId Id, LevelAxis Axis)> set = LevelAxes.SetOf(tr, db, id, axis, drawingScale);
                if (replace is { } current)
                {
                    int index = set.FindIndex(m => m.Id == current.Id);
                    if (index >= 0)
                    {
                        set[index] = current;
                    }
                }

                done.UnionWith(set.Select(m => m.Id));
                yield return set;
            }
        }
    }
}
