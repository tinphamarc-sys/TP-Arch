using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Interop;
using TPArch.Cad.AutoCAD.Interop;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Trim giao tường L / T / X (spec docs/specs/walls/wall-joins.md). Chỗ giao tính trên toàn bộ tường của từng không gian
    /// (Model / mỗi Layout) bằng Core <see cref="WallJoiner"/>, lưu vào dữ liệu tường; chỉ tường có thay đổi được vẽ lại.
    /// </summary>
    public sealed partial class WallCommands
    {
        private const string TrimSelect = "Select";
        private const string TrimAll = "All";
        private const string TrimOff = "Off";
        private const string TrimAuto = "Auto";

        [CommandMethod(WallCommandNames.Trim)]
        public void TrimJoins()
        {
            Run("trim giao tường", (doc, ed, settings) =>
            {
                var options = new PromptKeywordOptions(
                    $"\nTrim giao tường (tự động khi vẽ / sửa: {(WallsRuntime.AutoJoin ? "BẬT" : "TẮT")})")
                {
                    AllowNone = true,
                    AppendKeywordsToMessage = true,
                };
                options.Keywords.AddKey(TrimAll, "T", "Tất cả");
                options.Keywords.AddKey(TrimSelect, "C", "Chọn tường");
                options.Keywords.AddKey(TrimOff, "B", "Bỏ trim");
                options.Keywords.AddKey(TrimAuto, "D", "Tự động bật / tắt");
                options.Keywords.Default = TrimAll;

                PromptResult choice = ed.GetKeywords(options);
                if (choice.Status != PromptStatus.OK && choice.Status != PromptStatus.None)
                {
                    return;
                }

                string keyword = choice.Status == PromptStatus.None || string.IsNullOrEmpty(choice.StringResult) ? TrimAll : choice.StringResult;
                Database db = doc.Database;
                switch (keyword)
                {
                    case TrimAuto:
                        WallsRuntime.AutoJoin = !WallsRuntime.AutoJoin;
                        ed.WriteMessage($"\nTP-Arch: tự trim giao khi vẽ / sửa tường: {(WallsRuntime.AutoJoin ? "BẬT" : "TẮT")}.");
                        return;

                    case TrimSelect:
                    case TrimOff:
                        var warnings = new List<string>();
                        List<WallItem> picked = db.Run(tr => WallSelection.Prompt(
                            ed, tr, keyword == TrimOff ? "\nChọn tường cần BỎ trim (về đầu vuông, nét liền): " : "\nChọn tường cần trim giao: ", warnings));
                        PrintWarnings(ed, warnings);
                        if (picked.Count == 0)
                        {
                            return;
                        }

                        var ids = new HashSet<string>(picked.Select(p => p.Wall.Id), StringComparer.Ordinal);
                        bool noJoin = keyword == TrimOff;
                        Rejoin(ed, db, settings, wall =>
                        {
                            if (ids.Contains(wall.Id) && wall.NoJoin != noJoin)
                            {
                                wall.NoJoin = noJoin;
                                return true;
                            }

                            return false;
                        }, report: true);
                        return;

                    default:
                        Rejoin(ed, db, settings, wall =>
                        {
                            if (!wall.NoJoin)
                            {
                                return false;
                            }

                            wall.NoJoin = false; // "Tất cả" = trim cả những tường đã bỏ trim trước đó
                            return true;
                        }, report: true);
                        return;
                }
            });
        }

        /// <summary>Sau Vẽ / Line→Tường / Cập nhật / Xóa / Vẽ lại: tự tính lại chỗ giao nếu đang BẬT. <paramref name="moved"/> = cửa đứng riêng vừa dời (<see cref="AttachStandingDoors"/>).</summary>
        private static void AutoJoin(Editor ed, Database db, ProjectSettings settings, ICollection<ObjectId>? moved = null)
        {
            if (WallsRuntime.AutoJoin)
            {
                Rejoin(ed, db, settings, null, report: false);
            }

            AttachStandingDoors(ed, db, settings, moved); // tường vừa vẽ / sửa đi qua cửa đứng riêng → gắn (sau khi có chỗ giao — biết nách)
            UpdateSchedules(db, settings); // R2d: bảng thống kê tường luôn khớp tường
        }

        /// <summary>
        /// Tính lại chỗ giao cho mọi tường (theo từng không gian), vẽ lại tường có thay đổi trong MỘT transaction.
        /// <paramref name="modify"/> (tùy chọn) sửa dữ liệu tường trước khi tính (vd. đánh dấu "Không trim"); trả về true nếu đã sửa.
        /// </summary>
        private static void Rejoin(Editor ed, Database db, ProjectSettings settings, Func<Wall, bool>? modify, bool report)
        {
            var warnings = new List<string>();
            var walls = new List<(WallItem Item, ObjectId Owner)>();
            var originals = new HashSet<long>();
            db.Run(tr =>
            {
                foreach (WallItem item in WallSelection.All(tr, db, warnings))
                {
                    DBObject reference = tr.GetObject(item.Id, OpenMode.ForRead);
                    walls.Add((item, reference.OwnerId));
                    if (Fingerprints.Read(tr, reference) is BimFingerprint stamped && stamped.Handle == item.Id.Handle.Value)
                    {
                        originals.Add(item.Id.Handle.Value); // vân tay đúng handle = bản gốc (I4)
                    }
                }
            });

            // COPY của AutoCAD chép cả Id tường → cấp Id mới cho bản sao (giữ bản gốc theo vân tay, rồi handle nhỏ nhất) để chỗ nối không lẫn.
            var renamed = new HashSet<WallItem>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in walls.OrderBy(w => originals.Contains(w.Item.Id.Handle.Value) ? 0 : 1).ThenBy(w => w.Item.Id.Handle.Value))
            {
                WallItem item = entry.Item;
                if (string.IsNullOrEmpty(item.Wall.Id) || !seen.Add(item.Wall.Id))
                {
                    item.Wall.Id = Guid.NewGuid().ToString("D");
                    seen.Add(item.Wall.Id);
                    renamed.Add(item);
                }
            }

            var changed = new List<WallItem>();
            int corners = 0, tees = 0, crosses = 0, butts = 0, off = 0;
            foreach (IGrouping<ObjectId, (WallItem Item, ObjectId Owner)> space in walls.GroupBy(w => w.Owner))
            {
                List<WallItem> items = space.Select(w => w.Item).ToList();
                var modified = new HashSet<WallItem>(renamed.Intersect(items));
                if (modify != null)
                {
                    foreach (WallItem item in items.Where(i => modify(i.Wall)))
                    {
                        modified.Add(item);
                    }
                }

                WallJoinResult result = JoinChanges(items, modified, changed, warnings);
                corners += result.Corners;
                tees += result.Tees;
                crosses += result.Crosses;
                butts += result.Butts;
                off += result.Off.Count;
            }

            if (changed.Count > 0)
            {
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    foreach (WallItem item in changed)
                    {
                        r.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                    }
                });
                warnings.AddRange(renderer.Warnings);
            }

            if (report)
            {
                ed.WriteMessage(
                    $"\nTP-Arch: trim giao — {corners} góc L, {tees} chữ T, {crosses} chữ X, {butts} nối thẳng; vẽ lại {changed.Count} tường."
                    + (off > 0 ? $" {off} tường đang tắt trim giao (bỏ ô \"Không trim giao\" trên bảng sửa tường để nối lại)." : string.Empty));
            }

            PrintWarnings(ed, warnings.Distinct());
        }

        /// <summary>
        /// Tính chỗ giao TRƯỚC khi vẽ: vẽ một lần là ra hình cuối cùng, nên nét người dùng vừa kéo / nét đang có khớp thẳng với hình đó. Vẽ lúc chưa nối góc rồi nối, vẽ lại
        /// (<see cref="AutoJoin"/>) thì nét bị sửa hai lần, lượt sau không còn biết nét nào người dùng vừa kéo. Trả các tường đang có phải vẽ lại vì chỗ nối đổi.
        /// </summary>
        /// <param name="created">Tường sắp vẽ thêm — nhận chỗ nối ngay.</param>
        private static List<WallItem> JoinFirst(Transaction tr, IEnumerable<WallItem> walls, IEnumerable<(Wall Wall, ObjectId Space)> created)
        {
            var changed = new List<WallItem>();
            foreach (IGrouping<ObjectId, (WallItem Item, ObjectId Space)> space in walls.Select(w => (Item: w, Space: tr.GetObject(w.Id, OpenMode.ForRead).OwnerId))
                .Concat(created.Select(c => (Item: new WallItem(ObjectId.Null, c.Wall), c.Space))).GroupBy(w => w.Space).ToList())
            {
                List<WallItem> items = space.Select(w => w.Item).ToList();
                if (items.Select(i => i.Wall.Id).Distinct(StringComparer.Ordinal).Count() < items.Count || items.Any(i => string.IsNullOrEmpty(i.Wall.Id)))
                {
                    continue; // nét tim vừa chép còn trùng mã tường gốc: nhận mã mới lúc vẽ, AutoJoin nối sau
                }

                var joined = new List<WallItem>();
                JoinChanges(items, Array.Empty<WallItem>(), joined, new List<string>()); // lưu ý: AutoJoin báo
                changed.AddRange(joined.Where(w => !w.Id.IsNull));
            }

            return changed;
        }

        /// <summary>
        /// Tính lại chỗ giao cho các tường cùng MỘT không gian; tường có chỗ nối đổi (hoặc trong <paramref name="modified"/>) được gán chỗ nối mới và thêm vào
        /// <paramref name="changed"/> — người gọi vẽ lại. Dùng chung cho <see cref="Rejoin"/> và bộ áp đối tác (W4b, trong giao dịch con).
        /// </summary>
        internal static WallJoinResult JoinChanges(IReadOnlyList<WallItem> items, ICollection<WallItem> modified, List<WallItem> changed, List<string> warnings)
        {
            WallJoinResult result = WallJoiner.Compute(items.Select(i => i.Wall).ToList());
            foreach (WallItem item in items.Where(i => result.Invalid.ContainsKey(i.Wall.Id)))
            {
                warnings.Add($"Tường {item.Wall.Name} không nối được với tường khác: {result.Invalid[item.Wall.Id]}");
            }

            foreach (WallItem item in items)
            {
                if (!result.Joins.TryGetValue(item.Wall.Id, out WallJoins? joins))
                {
                    continue;
                }

                WallJoins old = item.Wall.Joins ?? new WallJoins();
                if (old.SameAs(joins) && !modified.Contains(item))
                {
                    continue;
                }

                item.Wall.Joins = FitOpenings(item.Wall, joins, warnings);
                changed.Add(item);
            }

            return result;
        }

        /// <summary>
        /// Chỗ giao mới làm cửa có sẵn không hợp lệ (cửa đè lên chỗ tường khác chạm vào, hoặc đầu tường cắt vào cửa) →
        /// bỏ phần hở chạm cửa; vẫn lỗi thì bỏ hết chỗ nối của tường đó. Cửa luôn được giữ.
        /// </summary>
        private static WallJoins FitOpenings(Wall wall, WallJoins joins, List<string> warnings)
        {
            WallJoins original = wall.Joins;
            wall.Joins = joins;
            try
            {
                if (WallValidator.Validate(wall).Count == 0)
                {
                    return joins;
                }

                WallJoins trimmed = joins.Clone();
                trimmed.Gaps.RemoveAll(g => wall.Openings.Any(o => o.Start < g.To && o.End > g.From));
                trimmed.HatchGaps.RemoveAll(g => wall.Openings.Any(o =>
                    o.Start < Math.Max(g.LeftTo, g.RightTo) && o.End > Math.Min(g.LeftFrom, g.RightFrom)));
                wall.Joins = trimmed;
                if (WallValidator.Validate(wall).Count == 0)
                {
                    warnings.Add($"Tường {wall.Name}: có cửa đè lên chỗ giao — giữ cửa, không mở nét tại đó.");
                    return trimmed;
                }

                warnings.Add($"Tường {wall.Name}: chỗ giao cắt vào cửa — giữ cửa, không trim tường này.");
                return new WallJoins();
            }
            finally
            {
                wall.Joins = original;
            }
        }
    }
}
