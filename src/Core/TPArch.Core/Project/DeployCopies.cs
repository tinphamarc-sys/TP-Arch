using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Người dùng COPY / dán một cụm hình triển khai (02/12: "phải được copy nó ra và làm việc tự do với nó, vẫn tương tác y hệt, tắt mở viền độc lập"): cụm chép → một bộ RIÊNG cùng
    /// phòng, chỉ vẽ các hình đã chép (<see cref="RoomDeploy.Views"/>), không khung tên, không ký hiệu mặt bằng gốc. Thuần — test <c>DeployCopiesTests</c>.
    /// </summary>
    public static class DeployCopies
    {
        /// <summary>Phần dim của một hình (<see cref="PartOf"/>).</summary>
        public const string DimPart = "dim";

        /// <summary>
        /// Gom các nét chép theo độ dời so với nét gốc (COPY nhiều bản trong một lệnh = nhiều độ dời; sai số <see cref="DeployViewShifts.SameMoveTolerance"/>).
        /// </summary>
        public static List<(Vector2 Delta, List<T> Items)> Cluster<T>(IEnumerable<(T Item, Vector2 Delta)> items)
        {
            var clusters = new List<(Vector2 Delta, List<T> Items)>();
            foreach ((T item, Vector2 delta) in items ?? Enumerable.Empty<(T, Vector2)>())
            {
                int at = clusters.FindIndex(c => (c.Delta - delta).Length <= DeployViewShifts.SameMoveTolerance);
                if (at < 0)
                {
                    clusters.Add((delta, new List<T> { item }));
                }
                else
                {
                    clusters[at].Items.Add(item);
                }
            }

            return clusters;
        }

        /// <summary>
        /// Bộ của cụm chép: dữ liệu như <paramref name="source"/> (mặt cắt, ẩn / hiện, tỷ lệ hình, ghi chú…), mã mới, dời <paramref name="delta"/>. Tỷ lệ giữ đúng lúc chép (không tự
        /// chọn lại theo số hình). <paramref name="withTitle"/> = tên mặt bằng (neo) cũng được chép.
        /// </summary>
        public static RoomDeploy Make(RoomDeploy source, IEnumerable<string> views, Vector2 delta, bool withTitle)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            RoomDeploy copy = source.Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            copy.Views = (views ?? Enumerable.Empty<string>()).Where(v => !string.IsNullOrEmpty(v)).Distinct(StringComparer.Ordinal).ToList();
            copy.AnchorHidden = !withTitle;
            copy.AutoScale = false;
            copy.SheetHandle = 0;
            copy.SheetHandles.Clear();
            copy.SheetKeys.Clear();
            copy.SheetLayout.Clear();
            copy.Handles.Clear();
            copy.AnchorX += delta.X;
            copy.AnchorY += delta.Y;
            foreach (DeployViewShift shift in copy.ViewShifts.Where(v => v.Key != RoomDeploy.OthersKey))
            {
                shift.DrawnX += delta.X;
                shift.DrawnY += delta.Y;
                if (shift.Pinned)
                {
                    shift.X += delta.X;
                    shift.Y += delta.Y;
                }
            }

            copy.ViewShifts.RemoveAll(v => v.Key != RoomDeploy.OthersKey && !copy.Draws(v.Key));
            return copy;
        }

        /// <summary>Phần (dim / tag / cos / ghi chú) có ở hình gốc mà người dùng KHÔNG chép → tắt ở bộ chép, lần vẽ lại không tự thêm vào.</summary>
        public static void HideMissing(RoomDeploy copy, string view, IEnumerable<string> original, IEnumerable<string> copied)
        {
            if (copy is null)
            {
                throw new ArgumentNullException(nameof(copy));
            }

            var missing = new HashSet<string>(original ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            missing.ExceptWith(copied ?? Enumerable.Empty<string>());
            if (missing.Contains(DimPart))
            {
                copy.ShowDims &= view != RoomDeployRules.PlanViewKey;
                foreach (RoomDeployElevation elevation in copy.Elevations.Where(e => e.Name == view))
                {
                    elevation.ShowDims = false;
                }
            }

            foreach (string part in new[] { RoomDeployRules.TagPart, RoomDeployRules.LevelPart, RoomDeployRules.NotePart }.Where(missing.Contains))
            {
                copy.SetPartHidden(view, part, true);
            }
        }

        /// <summary>Phần (dim / tag / cos / ghi chú) của một nét; rỗng = nét khác.</summary>
        public static string PartOf(DeployTag tag)
        {
            if (tag is null)
            {
                return string.Empty;
            }

            return tag.Key.Contains("/N/") ? RoomDeployRules.NotePart
                : tag.SourceKind == DeploySymbolKinds.Level ? RoomDeployRules.LevelPart
                : tag.SourceKind == "room" ? RoomDeployRules.TagPart
                : tag.Role == DeployLayers.Dim ? DimPart
                : string.Empty;
        }

        /// <summary>
        /// Thẻ của nét chép: sang bộ <paramref name="deployId"/>, điểm mốc + chỗ chấm ghi chú dời theo; vân tay <paramref name="fingerprint"/> (nét gốc đã sửa tay → giữ vân tay cũ).
        /// </summary>
        public static DeployTag Retag(DeployTag tag, string deployId, Vector2 delta, string fingerprint)
        {
            if (tag is null)
            {
                throw new ArgumentNullException(nameof(tag));
            }

            string note = DeployNoteRules.TryRead(tag.Note, out Vector2 anchor, out string text) ? DeployNoteRules.Memory(anchor + delta, text) : tag.Note;
            return tag.WithDeploy(deployId).WithFingerprint(fingerprint).WithRef(tag.Ref is Vector2 at ? at + delta : (Vector2?)null).WithNote(note).WithSig(string.Empty);
        }
    }
}
