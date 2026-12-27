using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Panel "Thiết lập bộ" giữ một bản sao của bộ từ lúc mở; bản vẽ thì đổi sau MỖI lần áp (handle nét mới, khung, chỗ hình) và có thể bị sửa ở chỗ khác (dời hình, đổi chữ ký hiệu,
    /// len, trần). Ghi thẳng bản sao đó từ lần sửa thứ hai → tool tưởng người dùng xóa nét (tắt rồi bật Kích thước: dim không vẽ lại — thử 24/12), ghi đè sửa ở chỗ khác. Vì vậy chỉ
    /// lấy ĐÚNG ô vừa đổi (so <c>before</c> = lần áp trước với <c>after</c> = đang hiện) đặt lên bộ đang có trong bản vẽ. Thuần, test <c>DeployPanelEditsTests</c>.
    /// </summary>
    public static class DeployPanelEdits
    {
        /// <summary>
        /// Đặt các ô vừa đổi lên <paramref name="stored"/> (bộ đang có trong bản vẽ — bị sửa tại chỗ). Mặt cắt ghép theo THỨ TỰ (tên là ô sửa được); dữ liệu theo tên cũ (chỗ hình,
        /// khung, ghi chú…) giữ nguyên khóa — bộ vẽ đổi theo tên mới sau (<see cref="DeployRenames"/>). Trả true nếu có ô đổi.
        /// </summary>
        public static bool MergeDeploy(RoomDeploy stored, RoomDeploy before, RoomDeploy after)
        {
            if (stored is null || before is null || after is null)
            {
                throw new ArgumentNullException(stored is null ? nameof(stored) : before is null ? nameof(before) : nameof(after));
            }

            bool changed = false;
            void Take<T>(T was, T now, Action<T> apply)
            {
                if (!EqualityComparer<T>.Default.Equals(was, now))
                {
                    apply(now);
                    changed = true;
                }
            }

            changed |= MergeFrame(stored, before, after); // trước khi đổi tên mặt cắt: hình có viền ghi theo tên đang có trong bản vẽ
            changed |= MergeElevations(stored, before, after);
            changed |= MergeTemplates(stored, before, after);
            Take(before.Preset, after.Preset, v => stored.Preset = v);
            Take(before.Layout, after.Layout, v => stored.Layout = v);
            Take(before.Gap, after.Gap, v => stored.Gap = v);
            Take(before.ShowDims, after.ShowDims, v => stored.ShowDims = v);
            Take(before.ShowLevels, after.ShowLevels, v => stored.ShowLevels = v);
            Take(before.ShowTitles, after.ShowTitles, v => stored.ShowTitles = v);
            Take(before.ShowOpeningCodes, after.ShowOpeningCodes, v => stored.ShowOpeningCodes = v);
            Take(before.SheetPerView, after.SheetPerView, v => stored.SheetPerView = v);
            Take(before.Paper, after.Paper, v => stored.Paper = v);
            Take(before.Landscape, after.Landscape, v => stored.Landscape = v);

            // Tự chọn tỷ lệ: con số là kết quả tính, không phải ô người dùng gõ → chỉ lấy khi đang gõ tay (hoặc vừa tắt Tự: giữ đúng số đang thấy).
            Take(before.AutoScale, after.AutoScale, v => stored.AutoScale = v);
            if (!after.AutoScale && (before.AutoScale || Math.Abs(before.Scale - after.Scale) > 1e-9))
            {
                changed |= Math.Abs(stored.Scale - after.Scale) > 1e-9;
                stored.Scale = after.Scale;
            }

            return changed;
        }

        /// <summary>Đặt các ô phòng vừa đổi (tên, cao trần, cấu tạo…) lên phòng đang có trong bản vẽ. Trả true nếu có đổi (→ ghi phòng).</summary>
        public static bool MergeRoom(Room stored, Room before, Room after)
        {
            if (stored is null || before is null || after is null)
            {
                throw new ArgumentNullException(stored is null ? nameof(stored) : before is null ? nameof(before) : nameof(after));
            }

            bool changed = false;
            void Take<T>(Func<Room, T> get, Action<T> set)
            {
                if (!EqualityComparer<T>.Default.Equals(get(before), get(after)))
                {
                    set(get(after));
                    changed = true;
                }
            }

            void TakeLayers(Func<Room, List<ConstructionLayer>> get, Action<List<ConstructionLayer>> set)
            {
                if (JsonCodec.Serialize(get(before)) != JsonCodec.Serialize(get(after)))
                {
                    set(get(after).Select(l => l.Clone()).ToList());
                    changed = true;
                }
            }

            Take(r => r.Number, v => stored.Number = v);
            Take(r => r.Name, v => stored.Name = v);
            Take(r => r.CeilingHeight, v => stored.CeilingHeight = v);
            Take(r => r.FloorOffset, v => stored.FloorOffset = v);
            TakeLayers(r => r.FloorLayers, v => stored.FloorLayers = v);
            TakeLayers(r => r.CeilingLayers, v => stored.CeilingLayers = v);
            Take(r => r.SlabThickness, v => stored.SlabThickness = v);
            Take(r => r.SkirtingHeight, v => stored.SkirtingHeight = v);
            Take(r => r.CorniceHeight, v => stored.CorniceHeight = v);
            Take(r => r.FloorFinishThickness, v => stored.FloorFinishThickness = v);
            Take(r => r.CeilingThickness, v => stored.CeilingThickness = v);
            if (changed)
            {
                RoomRules.SyncLayers(stored);
            }

            return changed;
        }

        /// <summary>
        /// Tên mặt cắt không trùng nhau: mặt cắt đang BẬT vừa lấy tên của một mặt cắt đang TẮT → mặt cắt tắt nhận tên cũ của mặt cắt đó (đổi chỗ hai tên; tên cũ đã có chủ → chữ cái
        /// chưa dùng). <paramref name="before"/> = tên trước khi đổi (cùng thứ tự). Hai mặt cắt đang bật trùng tên → để nguyên (chỗ gọi báo / bỏ qua).
        /// </summary>
        public static List<string> SwapTakenNames(IReadOnlyList<string>? before, IReadOnlyList<(string Name, bool Enabled)> now)
        {
            List<string> names = (now ?? throw new ArgumentNullException(nameof(now))).Select(n => n.Name ?? string.Empty).ToList();
            for (int i = 0; i < names.Count; i++)
            {
                if (!now[i].Enabled || names[i].Length == 0)
                {
                    continue;
                }

                for (int j = 0; j < names.Count; j++)
                {
                    if (j != i && !now[j].Enabled && Same(names[j], names[i]))
                    {
                        names[j] = FreeName(names.Where((_, k) => k != j).ToList(), before != null && i < before.Count ? before[i] : null);
                    }
                }
            }

            return names;
        }

        /// <summary><paramref name="wanted"/> nếu chưa ai dùng; không thì chữ cái đầu tiên còn trống (A, B, C…); hết chữ → rỗng.</summary>
        private static string FreeName(IReadOnlyList<string> used, string? wanted)
        {
            if (!string.IsNullOrEmpty(wanted) && !used.Any(u => Same(u, wanted!)))
            {
                return wanted!;
            }

            return Enumerable.Range('A', 26).Select(c => ((char)c).ToString(CultureInfo.InvariantCulture)).FirstOrDefault(c => !used.Any(u => Same(u, c))) ?? string.Empty;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private static bool MergeElevations(RoomDeploy stored, RoomDeploy before, RoomDeploy after)
        {
            if (before.Elevations.Count != after.Elevations.Count)
            {
                stored.Elevations = after.Elevations.Select(e => e.Clone()).ToList();
                return true;
            }

            bool changed = false;
            for (int i = 0; i < after.Elevations.Count; i++)
            {
                RoomDeployElevation was = before.Elevations[i], now = after.Elevations[i];
                if (SameElevation(was, now))
                {
                    continue;
                }

                if (stored.Elevations.Count != before.Elevations.Count)
                {
                    stored.Elevations = before.Elevations.Select(e => e.Clone()).ToList(); // bộ chưa ghi danh sách (panel hiện 4 mặt cắt gợi ý)
                }

                RoomDeployElevation target = stored.Elevations[i];
                changed = true;
                target.Name = string.Equals(was.Name, now.Name, StringComparison.Ordinal) ? target.Name : now.Name;
                if (was.EdgeIndex != now.EdgeIndex)
                {
                    target.EdgeIndex = now.EdgeIndex;
                    target.LookAngle = now.LookAngle; // hướng nhìn đi cùng cạnh
                }

                target.Enabled = was.Enabled == now.Enabled ? target.Enabled : now.Enabled;
                target.ShowDims = was.ShowDims == now.ShowDims ? target.ShowDims : now.ShowDims;
                target.ShowOpenings = was.ShowOpenings == now.ShowOpenings ? target.ShowOpenings : now.ShowOpenings;
                target.ShowBeams = was.ShowBeams == now.ShowBeams ? target.ShowBeams : now.ShowBeams;
                target.ShowCeiling = was.ShowCeiling == now.ShowCeiling ? target.ShowCeiling : now.ShowCeiling;
            }

            return changed;
        }

        private static bool SameElevation(RoomDeployElevation a, RoomDeployElevation b) =>
            string.Equals(a.Name, b.Name, StringComparison.Ordinal) && a.EdgeIndex == b.EdgeIndex && a.Enabled == b.Enabled && a.ShowDims == b.ShowDims
            && a.ShowOpenings == b.ShowOpenings && a.ShowBeams == b.ShowBeams && a.ShowCeiling == b.ShowCeiling;

        private static bool MergeTemplates(RoomDeploy stored, RoomDeploy before, RoomDeploy after)
        {
            List<string> removed = before.PlanTemplateIds.Except(after.PlanTemplateIds, StringComparer.Ordinal).ToList();
            List<string> added = after.PlanTemplateIds.Except(before.PlanTemplateIds, StringComparer.Ordinal).ToList();
            stored.PlanTemplateIds.RemoveAll(id => removed.Contains(id));
            stored.PlanTemplateIds.AddRange(added.Where(id => !stored.PlanTemplateIds.Contains(id)));
            return removed.Count + added.Count > 0;
        }

        private static bool MergeFrame(RoomDeploy stored, RoomDeploy before, RoomDeploy after)
        {
            bool changed = false;
            DeployFrameSettings target = stored.Frame;
            void Take<T>(Func<DeployFrameSettings, T> get, Action<T> set)
            {
                if (!EqualityComparer<T>.Default.Equals(get(before.Frame), get(after.Frame)))
                {
                    set(get(after.Frame));
                    changed = true;
                }
            }

            Take(f => f.Style, v => target.Style = v);
            Take(f => f.Linetype, v => target.Linetype = v);
            Take(f => f.OffsetPaper, v => target.OffsetPaper = v);
            Take(f => f.RadiusPaper, v => target.RadiusPaper = v);
            Take(f => f.Layer, v => target.Layer = v);
            Take(f => f.Color, v => target.Color = v);
            Take(f => f.LineWeight, v => target.LineWeight = v);
            Take(f => f.LinetypeScale, v => target.LinetypeScale = v);
            Take(f => f.Width, v => target.Width = v);

            // Hình có viền ghi theo TÊN mặt cắt → so theo thứ tự mặt cắt (đổi tên không phải đổi hình có viền), ghi lại bằng tên đang có trong bản vẽ.
            if (!Targets(before).SequenceEqual(Targets(after)))
            {
                target.Targets = after.Frame.Targets.Select(key =>
                {
                    int at = IndexOf(after, key);
                    return at >= 0 && at < stored.Elevations.Count ? stored.Elevations[at].Name : key;
                }).ToList();
                changed = true;
            }

            return changed;
        }

        /// <summary>Danh sách hình có viền, mặt cắt ghi bằng số thứ tự (không theo tên).</summary>
        private static List<string> Targets(RoomDeploy deploy) => deploy.Frame.Targets.Select(key =>
            IndexOf(deploy, key) is int at && at >= 0 ? "#" + at.ToString(CultureInfo.InvariantCulture) : key).ToList();

        /// <summary>Mặt cắt tên <paramref name="name"/> (ưu tiên đang bật); không có → −1.</summary>
        private static int IndexOf(RoomDeploy deploy, string name)
        {
            int at = deploy.Elevations.FindIndex(e => e.Enabled && Same(e.Name, name));
            return at >= 0 ? at : deploy.Elevations.FindIndex(e => Same(e.Name, name));
        }
    }
}
