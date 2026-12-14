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
            List<(ObjectId Id, LevelAxis Axis)> own = set.Where(m => !m.Axis.Synced).ToList();
            if (!own.Any(m => m.Axis.AutoName))
            {
                return 0;
            }

            List<string> names = LevelAutoNames.For(own.Select(m => (m.Axis.Cos, m.Axis.Name ?? string.Empty)).ToList());
            int count = 0;
            for (int i = 0; i < own.Count; i++)
            {
                (ObjectId id, LevelAxis axis) = own[i];
                bool flag = !axis.AutoName;
                axis.AutoName = true; // bộ đã tự đánh → trục mới nhập bộ (bản chép từ bộ khác) cũng theo
                if (names[i].Length > 0 && !string.Equals(names[i], axis.Name, StringComparison.Ordinal))
                {
                    LevelAxes.Shift(tr, db, context, id, axis, 0, names[i]);
                    count++;
                }
                else if (flag)
                {
                    var line = (Polyline)tr.GetObject(id, OpenMode.ForWrite, false, true);
                    LevelAxes.Write(tr, line, axis);
                    TPArch.Cad.AutoCAD.Interop.Fingerprints.Stamp(tr, line, axis.Id, TPArch.Core.Interop.BimKinds.LevelAxis);
                }
            }

            return count;
        }

        /// <summary>Đánh lại mọi bộ có trục Tự đánh (sau COPY / ERASE / grip, Cos đơn, Quét…). <paramref name="replace"/>: trục đang sửa dở trong lệnh (dùng bản trong bộ nhớ). Trả số trục đổi tên.</summary>
        public static int RenumberAll(Transaction tr, Database db, LevelAxisContext context, (ObjectId Id, LevelAxis Axis)? replace = null)
        {
            var done = new HashSet<ObjectId>();
            int count = 0;
            foreach ((ObjectId id, LevelAxis stored) in LevelAxes.All(tr, db))
            {
                LevelAxis axis = replace is { } r && r.Id == id ? r.Axis : stored;
                if (done.Contains(id) || axis.Synced || !axis.AutoName)
                {
                    continue;
                }

                List<(ObjectId Id, LevelAxis Axis)> set = LevelAxes.SetOf(tr, db, id, axis, context.Settings.DrawingScale);
                if (replace is { } current)
                {
                    int index = set.FindIndex(m => m.Id == current.Id);
                    if (index >= 0)
                    {
                        set[index] = current;
                    }
                }

                foreach ((ObjectId member, LevelAxis _) in set)
                {
                    done.Add(member);
                }

                count += Renumber(tr, db, context, set);
            }

            return count;
        }
    }
}
