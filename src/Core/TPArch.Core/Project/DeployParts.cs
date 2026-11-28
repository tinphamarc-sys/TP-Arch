using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interior;
using TPArch.Core.Settings;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Cấu kiện của PHÒNG trên mặt cắt triển khai có mini panel riêng (spec deploy-components C1b/C1c — người dùng 28/11: "tách riêng từng cấu kiện này ra riêng hết, mỗi cấu kiện
    /// có minitab để điều chỉnh nâng cao"): sàn kết cấu (khi mô hình chưa có sàn), trần, lớp hoàn thiện sàn. Mỗi loại một nguồn nét riêng (<see cref="DeploySource.Kind"/>, mã =
    /// mã phòng) — trước đây cùng nguồn "room" nên bấm đâu cũng ra panel Phòng.
    /// </summary>
    public static class DeployParts
    {
        public const string Slab = "part.slab";

        public const string Ceiling = "part.ceiling";

        public const string Floor = "part.floor";

        /// <summary>Hoàn thiện tường thấy: len chân tường, phào (C3 sẽ thêm vùng ốp / sơn).</summary>
        public const string WallFinish = "part.wallfinish";

        /// <summary>Tường suy từ nền đối tác (nguồn "wall", mã "nen:…") — panel Tường nền.</summary>
        public const string PartnerWall = "part.partnerwall";

        public const string CeilingGypsum = "gypsum";

        public const string CeilingNone = "none";

        /// <summary>Tên lớp trần thạch cao mặc định (như mặc định ⚙ cấu tạo).</summary>
        public const string GypsumLayerName = "Trần thạch cao khung chìm";

        public static bool IsPart(string? kind) => kind == Slab || kind == Ceiling || kind == Floor || kind == WallFinish;

        /// <summary>Tên hiện trên đầu panel.</summary>
        public static string Title(string kind) => kind switch
        {
            Slab => "Sàn",
            Ceiling => "Trần",
            Floor => "Lớp sàn",
            WallFinish => "Hoàn thiện tường",
            PartnerWall => "Tường",
            _ => "Cấu kiện",
        };

        /// <summary>Kiểu trần hiện tại của phòng: "Không trần" (<see cref="Room.NoCeiling"/>) hoặc thạch cao khung chìm.</summary>
        public static string CeilingType(Room room) => room?.NoCeiling == true ? CeilingNone : CeilingGypsum;

        /// <summary>
        /// Áp thay đổi của panel vào phòng (đổi tại chỗ): dày sàn, cao trần, kiểu + dày trần, lớp sàn (tên + dày; lớp mới vật liệu vữa). Trả true khi có đổi. Số không hợp lệ bỏ qua.
        /// Lớp đổi → dày hoàn thiện sàn / dày trần = tổng (<see cref="RoomRules.SyncLayers"/>).
        /// </summary>
        public static bool Apply(Room room, DeployPartPatch patch)
        {
            if (room is null || patch is null)
            {
                return false;
            }

            bool changed = false;
            if (patch.SlabThickness is double slab && slab > 0 && Math.Abs(room.SlabThickness - slab) > 1e-6)
            {
                room.SlabThickness = slab;
                changed = true;
            }

            if (patch.CeilingHeight is double ceiling && ceiling > 0 && Math.Abs(room.CeilingHeight - ceiling) > 1e-6)
            {
                room.CeilingHeight = ceiling;
                changed = true;
            }

            room.CeilingLayers ??= new List<ConstructionLayer>();
            if (patch.CeilingType == CeilingNone && !room.NoCeiling)
            {
                room.NoCeiling = true; // lớp trần giữ — bật lại là có như cũ
                changed = true;
            }
            else if (patch.CeilingType == CeilingGypsum && (room.NoCeiling || (room.CeilingLayers.Count == 0 && !(room.CeilingThickness > 0))))
            {
                room.NoCeiling = false;
                if (room.CeilingLayers.Count == 0 && !(room.CeilingThickness > 0))
                {
                    room.CeilingLayers.Add(new ConstructionLayer(GypsumLayerName, ConstructionMaterials.Gypsum, 9));
                }

                changed = true;
            }

            if (patch.CeilingThickness is double thick && thick > 0)
            {
                if (room.CeilingLayers.Count > 0 && Math.Abs(room.CeilingLayers[0].Thickness - thick) > 1e-6)
                {
                    room.CeilingLayers[0].Thickness = thick;
                    changed = true;
                }
                else if (room.CeilingLayers.Count == 0 && room.CeilingThickness > 0 && Math.Abs(room.CeilingThickness - thick) > 1e-6)
                {
                    room.CeilingThickness = thick; // trần một lớp chưa tách lớp
                    changed = true;
                }
            }

            if (patch.SkirtingHeight is double skirting && skirting >= 0 && Math.Abs(room.SkirtingHeight - skirting) > 1e-6)
            {
                room.SkirtingHeight = skirting;
                changed = true;
            }

            if (patch.CorniceHeight is double cornice && cornice >= 0 && Math.Abs(room.CorniceHeight - cornice) > 1e-6)
            {
                room.CorniceHeight = cornice;
                changed = true;
            }

            if (patch.ResetRuns == true && (room.SkirtingRuns != null || room.CorniceRuns != null))
            {
                room.SkirtingRuns = null; // len / phào chạy đủ quanh phòng (cắt ở cửa đi)
                room.CorniceRuns = null;
                changed = true;
            }

            if (patch.FloorLayers != null && FloorLayersFrom(room, patch.FloorLayers) is List<ConstructionLayer> layers)
            {
                room.FloorLayers = layers;
                if (layers.Count == 0)
                {
                    room.FloorFinishThickness = 0;
                }

                changed = true;
            }

            if (changed)
            {
                RoomRules.SyncLayers(room);
            }

            return changed;
        }

        /// <summary>Lớp sàn đang có (phòng chưa tách lớp mà có dày hoàn thiện → một lớp vữa, như bộ dựng hình).</summary>
        public static List<ConstructionLayer> EffectiveFloorLayers(Room room)
        {
            if (room?.FloorLayers != null && room.FloorLayers.Count > 0)
            {
                return room.FloorLayers;
            }

            return room != null && room.FloorFinishThickness > 0
                ? new List<ConstructionLayer> { new ConstructionLayer(DefaultFloorLayerName, ConstructionMaterials.Screed, room.FloorFinishThickness) }
                : new List<ConstructionLayer>();
        }

        public const string DefaultFloorLayerName = "Lớp hoàn thiện";

        /// <summary>
        /// Lớp sàn mới từ panel (từ trên xuống; dày ≤ 0 bỏ). Người dùng 28/11 (ảnh thử): "khi đổi độ dày gạch lát thì vữa lót giảm lại để bù … khi nào điều chỉnh vữa lót thì mới tự
        /// động hạ sàn kết cấu xuống" — LỚP DƯỚI CÙNG (vữa lót) bù để tổng dày hoàn thiện (mặt sàn kết cấu) giữ nguyên khi sửa / thêm / xóa lớp phía trên; chỉ khi chính lớp dưới cùng
        /// đổi (hoặc bị xóa) thì tổng đổi → sàn kết cấu hạ / nâng (mặt sàn hoàn thiện đứng yên). Bù không đủ (lớp dưới cùng còn &lt; 1 mm) → giữ số người dùng, tổng đổi.
        /// Vật liệu giữ theo tên lớp cũ; lớp mới = vữa. null = không đổi gì.
        /// </summary>
        public static List<ConstructionLayer>? FloorLayersFrom(Room room, IReadOnlyList<(string Name, double Thickness)> rows)
        {
            List<ConstructionLayer> old = EffectiveFloorLayers(room);
            var used = new HashSet<ConstructionLayer>();
            var layers = new List<ConstructionLayer>();
            for (int i = 0; i < rows.Count; i++)
            {
                (string name, double thickness) = rows[i];
                if (!(thickness > 0))
                {
                    continue;
                }

                string text = string.IsNullOrWhiteSpace(name) ? "Lớp " + (i + 1) : name.Trim();
                ConstructionLayer? match = old.FirstOrDefault(l => !used.Contains(l) && l.Name == text);
                if (match != null)
                {
                    used.Add(match);
                }

                layers.Add(new ConstructionLayer(text, match?.MaterialId ?? ConstructionMaterials.Screed, thickness));
            }

            // Lớp dưới cùng giữ nguyên (cùng tên + dày) → bù cho tổng cũ.
            if (old.Count > 0 && layers.Count > 0)
            {
                ConstructionLayer lastOld = old[old.Count - 1];
                ConstructionLayer last = layers[layers.Count - 1];
                if (last.Name == lastOld.Name && Math.Abs(last.Thickness - lastOld.Thickness) < 1e-6)
                {
                    double total = old.Sum(l => Math.Max(0, l.Thickness));
                    double rest = total - layers.Take(layers.Count - 1).Sum(l => l.Thickness);
                    if (rest >= 1)
                    {
                        last.Thickness = Math.Round(rest, 1);
                    }
                }
            }

            bool same = layers.Count == old.Count && layers.Zip(old, (a, b) => a.Name == b.Name && Math.Abs(a.Thickness - b.Thickness) < 1e-6).All(x => x);
            return same ? null : layers;
        }
    }

    /// <summary>Một thay đổi từ mini panel cấu kiện (spec deploy-components C1c). Ô null = không đổi.</summary>
    public sealed class DeployPartPatch
    {
        public string Kind { get; set; } = string.Empty;

        public double? SlabThickness { get; set; }

        public double? CeilingHeight { get; set; }

        /// <summary><see cref="DeployParts.CeilingGypsum"/> / <see cref="DeployParts.CeilingNone"/>; null = không đổi.</summary>
        public string? CeilingType { get; set; }

        public double? CeilingThickness { get; set; }

        /// <summary>Ẩn / hiện ty treo (riêng hình được bấm — <see cref="RoomDeployRules.HangerPart"/>).</summary>
        public bool? HideHangers { get; set; }

        /// <summary>Cao len chân tường / phào (mm, 0 = không có); null = không đổi.</summary>
        public double? SkirtingHeight { get; set; }

        public double? CorniceHeight { get; set; }

        /// <summary>Ẩn / hiện len, phào (riêng hình được bấm).</summary>
        public bool? HideSkirting { get; set; }

        public bool? HideCornice { get; set; }

        /// <summary>true = len / phào về chạy đủ quanh phòng (bỏ đoạn đã sửa trên mặt bằng).</summary>
        public bool? ResetRuns { get; set; }

        /// <summary>Danh sách lớp sàn mới (tên, dày) từ trên xuống; null = không đổi.</summary>
        public List<(string Name, double Thickness)>? FloorLayers { get; set; }

        /// <summary>Kiểu tường cho tường suy từ nền đối tác; null = không đổi.</summary>
        public string? WallTypeId { get; set; }
    }
}
