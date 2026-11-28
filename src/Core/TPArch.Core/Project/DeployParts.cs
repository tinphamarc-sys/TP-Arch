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

        /// <summary>Tường suy từ nền đối tác (nguồn "wall", mã "nen:…") — panel Tường nền.</summary>
        public const string PartnerWall = "part.partnerwall";

        public const string CeilingGypsum = "gypsum";

        public const string CeilingNone = "none";

        /// <summary>Tên lớp trần thạch cao mặc định (như mặc định ⚙ cấu tạo).</summary>
        public const string GypsumLayerName = "Trần thạch cao khung chìm";

        public static bool IsPart(string? kind) => kind == Slab || kind == Ceiling || kind == Floor;

        /// <summary>Tên hiện trên đầu panel.</summary>
        public static string Title(string kind) => kind switch
        {
            Slab => "Sàn",
            Ceiling => "Trần",
            Floor => "Lớp sàn",
            PartnerWall => "Tường",
            _ => "Cấu kiện",
        };

        /// <summary>Kiểu trần hiện tại của phòng: có lớp thạch cao → thạch cao khung chìm; không lớp → không trần.</summary>
        public static string CeilingType(Room room) =>
            (room?.CeilingLayers ?? new List<ConstructionLayer>()).Count > 0 || (room?.CeilingThickness ?? 0) > 0 ? CeilingGypsum : CeilingNone;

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
            if (patch.CeilingType == CeilingNone && (room.CeilingLayers.Count > 0 || room.CeilingThickness > 0))
            {
                room.CeilingLayers.Clear();
                room.CeilingThickness = 0;
                changed = true;
            }
            else if (patch.CeilingType == CeilingGypsum && room.CeilingLayers.Count == 0)
            {
                room.CeilingLayers.Add(new ConstructionLayer(GypsumLayerName, ConstructionMaterials.Gypsum, room.CeilingThickness > 0 ? room.CeilingThickness : 9));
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

            if (patch.FloorLayers != null)
            {
                List<ConstructionLayer> old = room.FloorLayers ?? new List<ConstructionLayer>();
                var layers = new List<ConstructionLayer>();
                for (int i = 0; i < patch.FloorLayers.Count; i++)
                {
                    (string name, double thickness) = patch.FloorLayers[i];
                    if (!(thickness > 0))
                    {
                        continue;
                    }

                    string material = i < old.Count ? old[i].MaterialId : ConstructionMaterials.Screed;
                    layers.Add(new ConstructionLayer(string.IsNullOrWhiteSpace(name) ? "Lớp " + (i + 1) : name.Trim(), material, thickness));
                }

                bool same = layers.Count == old.Count && layers.Zip(old, (a, b) => a.Name == b.Name && Math.Abs(a.Thickness - b.Thickness) < 1e-6).All(x => x);
                if (!same)
                {
                    room.FloorLayers = layers;
                    if (layers.Count == 0)
                    {
                        room.FloorFinishThickness = 0;
                    }

                    changed = true;
                }
            }

            if (changed)
            {
                RoomRules.SyncLayers(room);
            }

            return changed;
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

        /// <summary>Ẩn / hiện ty treo (thiết lập của bộ triển khai).</summary>
        public bool? HideHangers { get; set; }

        /// <summary>Danh sách lớp sàn mới (tên, dày) từ trên xuống; null = không đổi.</summary>
        public List<(string Name, double Thickness)>? FloorLayers { get; set; }

        /// <summary>Kiểu tường cho tường suy từ nền đối tác; null = không đổi.</summary>
        public string? WallTypeId { get; set; }
    }
}
