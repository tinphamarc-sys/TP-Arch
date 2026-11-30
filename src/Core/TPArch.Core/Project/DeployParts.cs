using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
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

        /// <summary>
        /// Nét trần nâng cao trên MẶT BẰNG (giật cấp, khe rèm, khe LED, chữ cao trần — spec "Trần nâng cao"): bấm → panel Trần. Nguồn riêng (không "part.ceiling") để bộ vẽ lại
        /// không giữ nét sửa tay (đã đọc vào dữ liệu phòng) mà vẫn giữ nét trần sửa tay trên mặt cắt.
        /// </summary>
        public const string CeilingPlan = "part.ceilingplan";

        /// <summary>Tường suy từ nền đối tác (nguồn "wall", mã "nen:…") — panel Tường nền.</summary>
        public const string PartnerWall = "part.partnerwall";

        public const string CeilingGypsum = "gypsum";

        public const string CeilingNone = "none";

        /// <summary>Tên lớp trần thạch cao mặc định (như mặc định ⚙ cấu tạo).</summary>
        public const string GypsumLayerName = "Trần thạch cao khung chìm";

        public static bool IsPart(string? kind) => kind == Slab || kind == Ceiling || kind == Floor || kind == WallFinish || kind == CeilingPlan;

        /// <summary>Loại panel của nguồn nét (nét trần mặt bằng → panel Trần).</summary>
        public static string PanelKind(string kind) => kind == CeilingPlan ? Ceiling : kind;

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
        public static bool Apply(Room room, DeployPartPatch patch) => Apply(room, patch, null, null);

        /// <summary>
        /// Như trên + trần nâng cao (spec "Trần nâng cao"): <paramref name="insets"/> = lùi mặt hoàn thiện từng cạnh phòng (CCW, toạ độ phòng) cho vùng giật cấp mới;
        /// <paramref name="openings"/> = cửa toạ độ phòng (khe rèm theo tường có cửa sổ).
        /// </summary>
        public static bool Apply(Room room, DeployPartPatch patch, Func<int, double>? insets, IEnumerable<RoomOpening>? openings)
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

            changed |= ApplyCeilingFeatures(room, patch, insets, openings);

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

        /// <summary>Giật cấp / hắt / khe rèm / khe LED của panel Trần (spec "Trần nâng cao").</summary>
        private static bool ApplyCeilingFeatures(Room room, DeployPartPatch patch, Func<int, double>? insets, IEnumerable<RoomOpening>? openings)
        {
            bool changed = false;
            List<CeilingZone> zones = room.CeilingZones ?? new List<CeilingZone>();
            if (patch.AddZone == true && CeilingRules.NewZone(room, insets) is CeilingZone zone)
            {
                room.CeilingZones = zones.Concat(new[] { zone }).ToList();
                zones = room.CeilingZones;
                changed = true;
            }

            if (patch.ZoneIndex is int index && index >= 0 && index < zones.Count)
            {
                CeilingZone target = zones[index];
                if (patch.ZoneRaise is double raise && Math.Abs(raise) > 0.5 && Math.Abs(target.Raise - raise) > 1e-6)
                {
                    target.Raise = raise;
                    changed = true;
                }

                if (patch.ZoneCove is bool cove && target.Cove != cove)
                {
                    target.NoCove = !cove;
                    changed = true;
                }

                if (patch.RemoveZone == true)
                {
                    zones.RemoveAt(index);
                    room.CeilingZones = zones.Count > 0 ? zones : null;
                    changed = true;
                }
            }

            bool Size(double? value, Func<double> get, Action<double> set)
            {
                if (value is double v && v > 0 && Math.Abs(get() - v) > 1e-6)
                {
                    set(v);
                    return true;
                }

                return false;
            }

            changed |= Size(patch.CoveWidth, () => CeilingRules.CoveWidth(room), v => room.CoveWidth = v);
            changed |= Size(patch.CoveLip, () => CeilingRules.CoveLip(room), v => room.CoveLip = v);
            changed |= Size(patch.CurtainWidth, () => CeilingRules.CurtainWidth(room), v => room.CurtainWidth = v);
            if (patch.CurtainWidth is double curtainWidth)
            {
                foreach (CeilingLine slot in room.CurtainSlots ?? new List<CeilingLine>()) // khung khe vẽ tay (chữ nhật) đổi rộng theo
                {
                    changed |= CeilingRules.ResizeSlot(slot, room.Points, curtainWidth);
                }
            }
            changed |= Size(patch.CurtainDepth, () => CeilingRules.CurtainDepth(room), v => room.CurtainDepth = v);
            changed |= Size(patch.LedWidth, () => CeilingRules.LedWidth(room), v => room.LedWidth = v);
            changed |= Size(patch.LedDepth, () => CeilingRules.LedDepth(room), v => room.LedDepth = v);

            if (patch.AddCurtain == true)
            {
                List<RoomRun> runs = patch.CurtainAt is Vector2 at
                    ? (CeilingRules.EdgeRun(room.Points, at) is RoomRun run ? new List<RoomRun> { run } : new List<RoomRun>())
                    : CeilingRules.WindowRuns(room.Points, openings);
                if (runs.Count > 0)
                {
                    room.CurtainRuns = (room.CurtainRuns ?? new List<RoomRun>()).Concat(runs).ToList();
                    changed = true;
                }
            }

            if (patch.RemoveCurtain == true && (room.CurtainRuns != null || room.CurtainSlots != null))
            {
                room.CurtainRuns = null;
                room.CurtainSlots = null; // cả khe vẽ tay
                changed = true;
            }

            if (patch.AddLed != null && patch.AddLed.Count >= 2)
            {
                room.LedLines = (room.LedLines ?? new List<CeilingLine>()).Concat(new[] { new CeilingLine(patch.AddLed) }).ToList();
                changed = true;
            }

            if (patch.ClearLed == true && room.LedLines != null)
            {
                room.LedLines = null;
                changed = true;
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

        /// <summary>Trần nâng cao (spec "Trần nâng cao"): thêm vùng giật cấp (vùng mới lồng trong vùng trong cùng).</summary>
        public bool? AddZone { get; set; }

        /// <summary>Vùng giật cấp được sửa (thứ tự trong <see cref="Room.CeilingZones"/>) + cao mới / hắt / xóa.</summary>
        public int? ZoneIndex { get; set; }

        public double? ZoneRaise { get; set; }

        public bool? ZoneCove { get; set; }

        public bool? RemoveZone { get; set; }

        public double? CoveWidth { get; set; }

        public double? CoveLip { get; set; }

        public double? CurtainWidth { get; set; }

        public double? CurtainDepth { get; set; }

        public double? LedWidth { get; set; }

        public double? LedDepth { get; set; }

        /// <summary>Thêm khe rèm: theo mặt tường có cửa sổ; <see cref="CurtainAt"/> có → mặt tường gần điểm đó (toạ độ phòng).</summary>
        public bool? AddCurtain { get; set; }

        public Vector2? CurtainAt { get; set; }

        public bool? RemoveCurtain { get; set; }

        /// <summary>Khe LED mới (toạ độ phòng); <see cref="DrawLed"/> = lệnh hỏi điểm trên mặt bằng rồi đặt <see cref="AddLed"/>.</summary>
        public List<Vector2>? AddLed { get; set; }

        public bool? DrawLed { get; set; }

        public bool? ClearLed { get; set; }

        /// <summary>Kiểu tường cho tường suy từ nền đối tác; null = không đổi.</summary>
        public string? WallTypeId { get; set; }
    }
}
