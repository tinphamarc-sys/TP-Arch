using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Quyết định cho nhiều vùng gộp cùng bị sửa (W4 — một lệnh đồng bộ / một lần quét đối tác): vùng không hiểu, vùng cho kết quả khác vùng kia trên cùng một tường
    /// (xung đột), vùng đổi tường đang bị chặn (có mảnh ở vùng không áp được / nét tim dời) → không áp; chặn lan tới khi không loại thêm vùng nào (một mảnh không được dời
    /// cả tường làm mất hình mảnh kia). Thuần — test <c>WallRegionChangesTests</c>.
    /// </summary>
    public static class WallRegionBatch
    {
        /// <param name="results">Kết quả <see cref="WallRegionApply.Apply"/> từng vùng.</param>
        /// <param name="wallIds">Mã tường của từng vùng (cùng thứ tự).</param>
        /// <param name="blocked">Tường không được đổi từ trước (vd. nét tim của nó cũng bị dời — theo nét tim).</param>
        /// <returns>Lý do không áp từng vùng; null = áp được.</returns>
        public static string?[] Decide(IReadOnlyList<WallRegionApplyResult> results, IReadOnlyList<IReadOnlyCollection<string>> wallIds, IEnumerable<string>? blocked = null)
        {
            if (results is null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            var outcome = new Dictionary<string, Wall>(StringComparer.Ordinal);
            var conflicts = new HashSet<string>(StringComparer.Ordinal);
            foreach (WallRegionApplyResult result in results.Where(r => !r.Unknown))
            {
                foreach (KeyValuePair<string, Wall> updated in result.Updated)
                {
                    if (outcome.TryGetValue(updated.Key, out Wall? earlier) && !WallRegionApply.SameResult(earlier, updated.Value))
                    {
                        conflicts.Add(updated.Key);
                    }

                    outcome[updated.Key] = updated.Value;
                }
            }

            var stop = new HashSet<string>(blocked ?? Array.Empty<string>(), StringComparer.Ordinal);
            var reasons = new string?[results.Count];
            bool more = true;
            while (more)
            {
                more = false;
                for (int i = 0; i < results.Count; i++)
                {
                    if (reasons[i] != null)
                    {
                        continue;
                    }

                    WallRegionApplyResult result = results[i];
                    string? reason = result.Unknown ? result.Reason
                        : result.Updated.Keys.Any(conflicts.Contains) ? "Một tường bị sửa khác nhau ở hai vùng."
                        : result.Updated.Keys.Any(stop.Contains) ? "Tường còn mảnh ở vùng khác chưa hiểu được."
                        : null;
                    if (reason != null)
                    {
                        reasons[i] = reason;
                        stop.UnionWith(i < wallIds.Count && wallIds[i] != null ? wallIds[i] : (IEnumerable<string>)result.Updated.Keys);
                        more = true;
                    }
                }
            }

            return reasons;
        }
    }

    /// <summary>Tường trước / sau khi hiểu vùng gộp bị sửa — dữ liệu dòng bảng thay đổi đối tác (W4b, <see cref="PartnerChange.Payload"/>).</summary>
    [DataContract]
    public sealed class WallRegionPatch
    {
        /// <summary>Tường lúc gửi (dữ liệu trên nét tim trong file đối tác) — so với tường của bạn để biết bạn có sửa sau khi gửi không.</summary>
        [DataMember(Name = "before", Order = 1)]
        public Wall? Before { get; set; }

        /// <summary>Tường theo hình đối tác sửa.</summary>
        [DataMember(Name = "after", Order = 2)]
        public Wall? After { get; set; }

        /// <summary>Dòng "Vùng tường" (chưa hiểu / xóa / chép): mã các tường của vùng — tìm tường tương ứng trong file của bạn để zoom.</summary>
        [DataMember(Name = "walls", Order = 3, EmitDefaultValue = false)]
        public List<string>? WallIds { get; set; }

        public string ToJson() => JsonCodec.Serialize(this);

        public static WallRegionPatch? FromJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            try
            {
                return JsonCodec.Deserialize<WallRegionPatch>(json!);
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    /// <summary>Mô tả / so / ghép thay đổi tường đọc từ vùng gộp (W4b). Thuần — test <c>WallRegionChangesTests</c>.</summary>
    public static class WallRegionChanges
    {
        public const string Thickness = "wall:thickness";

        public const string Length = "wall:length";

        public const string FinishLeft = "wall:finish-left";

        public const string FinishRight = "wall:finish-right";

        /// <summary>Trường của dòng "Vùng tường" chưa hiểu / bị xóa / bị chép.</summary>
        public const string Region = "wall:region";

        /// <summary>Các trường đổi (dày, dài, dời, xoay) để hiện trên bảng thay đổi — mỗi tường một dòng (người dùng chốt 11/11).</summary>
        public static List<FieldChange> Describe(Wall before, Wall after, IReadOnlyList<WallType>? types)
        {
            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            var fields = new List<FieldChange>();
            bool thicker = Math.Abs(after.Thickness - before.Thickness) > WallRegionEdits.Tolerance;
            if (thicker)
            {
                WallType? type = string.IsNullOrEmpty(after.TypeId) ? null : types?.FirstOrDefault(t => t.Id == after.TypeId);
                fields.Add(new FieldChange
                {
                    Field = Thickness,
                    Label = "Dày",
                    Before = Number(before.Thickness),
                    After = Number(after.Thickness) + (type != null ? $" (kiểu {type.Code})" : string.IsNullOrEmpty(after.TypeId) ? " (thông số riêng)" : string.Empty),
                });
            }

            foreach (bool left in new[] { true, false })
            {
                WallFinish? was = left ? before.Finishes?.Left : before.Finishes?.Right;
                WallFinish? now = left ? after.Finishes?.Left : after.Finishes?.Right;
                if (was != null && now != null && Math.Abs(now.Thickness - was.Thickness) > WallRegionEdits.Tolerance)
                {
                    fields.Add(new FieldChange
                    {
                        Field = left ? FinishLeft : FinishRight,
                        Label = left ? "Trát trái" : "Trát phải",
                        Before = Number(was.Thickness),
                        After = Number(now.Thickness),
                    });
                }
            }

            double lengthBefore = LengthOf(before);
            double lengthAfter = LengthOf(after);
            bool longer = Math.Abs(lengthAfter - lengthBefore) > WallRegionEdits.Tolerance;
            if (longer)
            {
                fields.Add(new FieldChange { Field = Length, Label = "Dài", Before = Number(lengthBefore), After = Number(lengthAfter) });
            }

            if (before.Path.Count >= 2 && after.Path.Count >= 2)
            {
                double turn = Math.IEEERemainder(Direction(after) - Direction(before), 2 * Math.PI);
                if (Math.Abs(turn) > WallRegionEdits.AngleTolerance)
                {
                    fields.Add(new FieldChange
                    {
                        Field = ChangeFields.Rotation,
                        Label = "Góc xoay",
                        Before = "0°",
                        After = (turn * 180 / Math.PI).ToString("0.#", CultureInfo.InvariantCulture) + "°",
                    });
                }
                else if (!thicker && !longer)
                {
                    // Dời cả tường (dời ngang hai mặt / MOVE vùng): khoảng dời đỉnh đầu.
                    double moved = Point(after.Path[0]).DistanceTo(Point(before.Path[0]));
                    if (moved > WallRegionEdits.Tolerance)
                    {
                        fields.Add(new FieldChange { Field = ChangeFields.Position, Label = "Vị trí", Before = string.Empty, After = $"dời {Number(moved)} mm" });
                    }
                }
            }

            if (before.Path.Count != after.Path.Count || before.Closed != after.Closed)
            {
                fields.Add(new FieldChange
                {
                    Field = ChangeFields.Geometry,
                    Label = "Đường vẽ",
                    Before = $"{before.Path.Count} đỉnh{(before.Closed ? " kín" : string.Empty)}",
                    After = $"{after.Path.Count} đỉnh{(after.Closed ? " kín" : string.Empty)}",
                });
            }

            if (fields.Count == 0)
            {
                fields.Add(new FieldChange { Field = ChangeFields.Geometry, Label = "Hình", Before = "cũ", After = "theo hình đối tác sửa" });
            }

            return fields;
        }

        /// <summary>
        /// Tường của bạn <paramref name="mine"/> chưa sửa gì từ lúc gửi (<paramref name="before"/>) — mọi dữ liệu trùng (lệch số &lt; 0,001), trừ chỗ nối (tự tính lại) và
        /// handle block cửa (mỗi file một handle). Khác → xung đột: <see cref="Merge"/> lấy mọi trường từ bản đối tác nên KHÔNG được áp đè sửa của bạn (cửa thêm, cao, kiểu…).
        /// </summary>
        public static bool SameShape(Wall mine, Wall before)
        {
            if (mine is null || before is null)
            {
                return ReferenceEquals(mine, before);
            }

            return WallRegionApply.SameResult(Comparable(mine), Comparable(before));
        }

        private static Wall Comparable(Wall wall)
        {
            Wall copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));
            copy.Joins = new WallJoins();
            copy.OpeningRefs = new Dictionary<string, long>(StringComparer.Ordinal);
            return copy;
        }

        /// <summary>Tường của bạn nhận hình đối tác sửa: bản sao của <paramref name="after"/> giữ mã tường + liên kết block cửa của <paramref name="mine"/>.</summary>
        public static Wall Merge(Wall mine, Wall after)
        {
            if (mine is null)
            {
                throw new ArgumentNullException(nameof(mine));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            Wall merged = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(after));
            merged.Id = mine.Id;
            merged.OpeningRefs = new Dictionary<string, long>(mine.OpeningRefs ?? new Dictionary<string, long>(), StringComparer.Ordinal);
            return merged;
        }

        private static double LengthOf(Wall wall) => wall.Path.Count < 2 ? 0 : WallGripRules.FrameOf(wall).Total;

        private static double Direction(Wall wall)
        {
            Vector2 d = Point(wall.Path[1]) - Point(wall.Path[0]);
            return Math.Atan2(d.Y, d.X);
        }

        private static Vector2 Point(WallVertex vertex) => new Vector2(vertex.X, vertex.Y);

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
