using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Một ô layer trên tab ⚙ Tiêu chuẩn: MỘT tên layer (vd. A_Structure slab) gom mọi loại đối tượng dùng chung layer đó (tường BTCT, cột, dầm, sàn).
    /// </summary>
    public sealed class LayerGroup<T>
    {
        public LayerGroup(string layer, bool isSystem, IReadOnlyList<T> members)
        {
            Layer = layer;
            IsSystem = isSystem;
            Members = members;
        }

        /// <summary>Tên layer trong bản vẽ (tên của dòng đầu nhóm).</summary>
        public string Layer { get; }

        /// <summary>Nhóm Layer hệ thống (<see cref="LayerIds.SystemIds"/>).</summary>
        public bool IsSystem { get; }

        /// <summary>Các dòng (loại đối tượng) dùng layer này, theo thứ tự trong bảng.</summary>
        public IReadOnlyList<T> Members { get; }
    }

    /// <summary>
    /// Xếp ô layer của tab ⚙ Tiêu chuẩn (người dùng chốt 17/12, spec settings/system-layers.md): layer trùng tên gom thành MỘT ô; nhóm Layer thường và Layer hệ thống
    /// tách riêng; Áp chuẩn chỉ tạo layer thường; DIMLAYER / HPLAYER theo id layer đã chọn.
    /// </summary>
    public static class LayerGroups
    {
        /// <summary>Giá trị biến DIMLAYER / HPLAYER khi "theo layer hiện hành" (như AutoCAD gốc).</summary>
        public const string UseCurrent = ".";

        /// <summary>
        /// Gom các dòng theo (nhóm hệ thống?, tên layer không phân biệt hoa thường), giữ thứ tự xuất hiện đầu tiên. Dòng tên layer rỗng đứng riêng (chưa đặt tên).
        /// </summary>
        public static IReadOnlyList<LayerGroup<T>> Group<T>(IEnumerable<T> rows, Func<T, string?> idOf, Func<T, string?> layerOf)
        {
            if (rows is null)
            {
                throw new ArgumentNullException(nameof(rows));
            }

            var groups = new List<(string Key, bool System, string Layer, List<T> Members)>();
            foreach (T row in rows)
            {
                bool system = LayerIds.IsSystem(idOf(row));
                string layer = (layerOf(row) ?? string.Empty).Trim();
                string key = layer.ToUpperInvariant();
                int index = layer.Length == 0 ? -1 : groups.FindIndex(g => g.System == system && g.Key == key);
                if (index < 0)
                {
                    groups.Add((key, system, layer, new List<T> { row }));
                }
                else
                {
                    groups[index].Members.Add(row);
                }
            }

            return groups.Select(g => new LayerGroup<T>(g.Layer, g.System, g.Members)).ToList();
        }

        /// <summary>
        /// Xếp ô theo tên A–Z (người dùng 17/12 lượt 7: "sắp xếp các nút theo thứ tự từ a-z") — không phân biệt hoa thường, số theo giá trị (<see cref="NaturalOrder"/>);
        /// ô chưa đặt tên đứng cuối; tên trùng giữ thứ tự cũ. Chỉ đổi thứ tự HIỆN, không đổi thứ tự dòng trong bộ tiêu chuẩn.
        /// </summary>
        public static IReadOnlyList<LayerGroup<T>> SortByName<T>(IEnumerable<LayerGroup<T>> groups)
        {
            if (groups is null)
            {
                throw new ArgumentNullException(nameof(groups));
            }

            return groups.Select((g, i) => (Group: g, Index: i))
                .OrderBy(x => x.Group.Layer.Length == 0 ? 1 : 0)
                .ThenBy(x => x.Group.Layer, NaturalOrder.Instance)
                .ThenBy(x => x.Index)
                .Select(x => x.Group)
                .ToList();
        }

        /// <summary>Áp chuẩn có đụng layer này không: layer thường luôn (tạo / cập nhật); layer hệ thống chỉ khi bản vẽ đã có (cập nhật, không tạo — người dùng chốt 17/12).</summary>
        public static bool ShouldApply(LayerDefinition layer, bool existsInDrawing) =>
            layer != null && !string.IsNullOrWhiteSpace(layer.Layer) && (existsInDrawing || !LayerIds.IsSystem(layer.Id));

        /// <summary>
        /// Tên layer cho DIMLAYER / HPLAYER từ id đã chọn: rỗng, không có trong bảng, hoặc là layer hệ thống → <see cref="UseCurrent"/>.
        /// </summary>
        public static string RouteValue(ProjectSettings settings, string? layerId)
        {
            LayerDefinition? layer = Route(settings, layerId);
            return layer is null ? UseCurrent : layer.Layer.Trim();
        }

        /// <summary>Dòng layer được chọn làm layer dim / hatch (null = theo layer hiện hành).</summary>
        public static LayerDefinition? Route(ProjectSettings settings, string? layerId) => settings is null ? null : Find(settings.Layers, layerId);

        /// <summary>
        /// Dòng layer THƯỜNG theo id (layer dim / hatch, layer riêng của vật liệu): id rỗng, không có trong bảng, tên layer rỗng hoặc là layer hệ thống → null (= theo mặc định:
        /// layer hiện hành / layer hatch).
        /// </summary>
        public static LayerDefinition? Find(IEnumerable<LayerDefinition>? layers, string? layerId)
        {
            if (layers is null || string.IsNullOrWhiteSpace(layerId) || LayerIds.IsSystem(layerId))
            {
                return null;
            }

            LayerDefinition? layer = layers.FirstOrDefault(l => l != null && string.Equals(l.Id, layerId, StringComparison.Ordinal));
            return layer is null || string.IsNullOrWhiteSpace(layer.Layer) ? null : layer;
        }
    }
}
