using System.Collections.Generic;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Components;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// G6 — cột / dầm đi theo lưới (spec grid-v2 "G6"): cột gắn nút giữ độ lệch tâm du / dv, xoay theo trục; dầm gắn nhịp theo hai nút (dầm trên trục cung →
    /// cung giữa nút mới). Mất trục → giữ chỗ, bỏ gắn. Gọi từ lệnh lưu lưới của module Công trình (cùng bước UNDO). Logic ở Core <see cref="GridFollow"/>.
    /// </summary>
    internal sealed class ComponentGridFollower : IGridFollower
    {
        private const string ColumnLabel = "cột";
        private const string BeamLabel = "dầm";

        public IReadOnlyList<GridFollowCount> Count(Transaction tr, Database db, GridFollowContext context)
        {
            int columnMove = 0, columnDetach = 0, beamMove = 0, beamDetach = 0;
            foreach (ColumnItem item in ColumnReader.All(tr, db))
            {
                Tally(GridFollow.Column(Clone(item.Column), context, out _), ref columnMove, ref columnDetach);
            }

            foreach (BeamItem item in BeamReader.All(tr, db))
            {
                Tally(GridFollow.Beam(item.Beam.Clone(), context, out _), ref beamMove, ref beamDetach);
            }

            return new[] { new GridFollowCount(ColumnLabel, columnMove, columnDetach), new GridFollowCount(BeamLabel, beamMove, beamDetach) };
        }

        public IReadOnlyList<GridFollowCount> Apply(Document doc, GridFollowContext context, ICollection<string> warnings)
        {
            Database db = doc.Database;
            ProjectSettings settings = ComponentsRuntime.CurrentSettings();
            int columnMove = 0, columnDetach = 0, beamMove = 0, beamDetach = 0;
            db.Run(tr =>
            {
                var columns = new ColumnRenderer(tr, db, settings);
                foreach (ColumnItem item in ColumnReader.All(tr, db))
                {
                    string name = item.Column.Mark;
                    GridFollowAction action = GridFollow.Column(item.Column, context, out string reason);
                    if (action == GridFollowAction.None)
                    {
                        continue;
                    }

                    Tally(action, ref columnMove, ref columnDetach);
                    if (action == GridFollowAction.Detach)
                    {
                        warnings.Add($"Cột {Label(name)}: bỏ gắn lưới — {reason} (giữ nguyên chỗ).");
                    }

                    columns.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Column);
                }

                foreach (string warning in columns.Warnings)
                {
                    warnings.Add(warning);
                }

                var changed = new Dictionary<long, Beam>();
                foreach (BeamItem item in BeamReader.All(tr, db))
                {
                    string name = item.Beam.Mark;
                    GridFollowAction action = GridFollow.Beam(item.Beam, context, out string reason);
                    if (action == GridFollowAction.None)
                    {
                        continue;
                    }

                    Tally(action, ref beamMove, ref beamDetach);
                    if (action == GridFollowAction.Detach)
                    {
                        warnings.Add($"Dầm {Label(name)}: bỏ gắn lưới — {reason} (giữ nguyên chỗ).");
                    }

                    changed[item.Handle] = item.Beam;
                }

                // Cột dời → trim dầm lại dù dầm không đổi.
                if (columnMove + columnDetach + beamMove + beamDetach > 0)
                {
                    new BeamRenderer(tr, db, settings).RetrimAll(changed);
                }
            });

            return new[] { new GridFollowCount(ColumnLabel, columnMove, columnDetach), new GridFollowCount(BeamLabel, beamMove, beamDetach) };
        }

        private static Column Clone(Column column) => JsonCodec.Deserialize<Column>(JsonCodec.Serialize(column));

        private static string Label(string mark) => string.IsNullOrWhiteSpace(mark) ? "(chưa đặt tên)" : mark;

        private static void Tally(GridFollowAction action, ref int move, ref int detach)
        {
            if (action == GridFollowAction.Move)
            {
                move++;
            }
            else if (action == GridFollowAction.Detach)
            {
                detach++;
            }
        }
    }
}
