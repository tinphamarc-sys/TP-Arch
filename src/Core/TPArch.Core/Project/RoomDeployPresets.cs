using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Mẫu triển khai phòng (TK5): cách xếp, tỷ lệ, hiển thị, kịch bản mặt bằng, đặt khung bản vẽ + thông số phòng gợi ý (cao trần, dày lớp sàn / trần — số âm =
    /// giữ của phòng). Thư viện cá nhân trên máy (%AppData%\TPArch\RoomDeploy\presets.json), nhập / xuất được.
    /// </summary>
    [DataContract]
    public sealed class RoomDeployPreset
    {
        public RoomDeployPreset()
        {
            SetDefaults();
        }

        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "layout", Order = 2)]
        public string Layout { get; set; } = null!;

        [DataMember(Name = "scale", Order = 3)]
        public double Scale { get; set; }

        [DataMember(Name = "gap", Order = 4)]
        public double Gap { get; set; }

        [DataMember(Name = "showDims", Order = 5)]
        public bool ShowDims { get; set; }

        [DataMember(Name = "showLevels", Order = 6)]
        public bool ShowLevels { get; set; }

        [DataMember(Name = "showTitles", Order = 7)]
        public bool ShowTitles { get; set; }

        [DataMember(Name = "doorCodes", Order = 8)]
        public bool ShowOpeningCodes { get; set; }

        /// <summary>Tên kịch bản (không theo mã — mã kịch bản khác nhau giữa các bản vẽ).</summary>
        [DataMember(Name = "planTemplates", Order = 9)]
        public List<string> PlanTemplates { get; set; } = null!;

        [DataMember(Name = "withSheet", Order = 10)]
        public bool WithSheet { get; set; }

        /// <summary>Cao trần gợi ý (mm); ≤ 0 = giữ của phòng.</summary>
        [DataMember(Name = "ceilingHeight", Order = 11)]
        public double CeilingHeight { get; set; }

        /// <summary>Dày lớp hoàn thiện sàn (mm); &lt; 0 = giữ của phòng.</summary>
        [DataMember(Name = "floorFinish", Order = 12)]
        public double FloorFinishThickness { get; set; }

        /// <summary>Dày trần (mm); &lt; 0 = giữ của phòng.</summary>
        [DataMember(Name = "ceilingThickness", Order = 13)]
        public double CeilingThickness { get; set; }

        /// <summary>Khổ giấy (A4…A0; rỗng = tự chọn) — TK11.</summary>
        [DataMember(Name = "paper", Order = 14)]
        public string Paper { get; set; } = null!;

        [DataMember(Name = "landscape", Order = 15)]
        public bool Landscape { get; set; }

        [DataMember(Name = "autoScale", Order = 16)]
        public bool AutoScale { get; set; }

        /// <summary>Viền bao (TK11).</summary>
        [DataMember(Name = "frame", Order = 17)]
        public DeployFrameSettings Frame { get; set; } = null!;

        /// <summary>Lớp sàn (TK7); null = giữ của phòng.</summary>
        [DataMember(Name = "floorLayers", Order = 18, EmitDefaultValue = false)]
        public List<Settings.ConstructionLayer>? FloorLayers { get; set; }

        /// <summary>Lớp trần (TK7); null = giữ của phòng.</summary>
        [DataMember(Name = "ceilingLayers", Order = 19, EmitDefaultValue = false)]
        public List<Settings.ConstructionLayer>? CeilingLayers { get; set; }

        /// <summary>Cao len chân tường; &lt; 0 = giữ của phòng.</summary>
        [DataMember(Name = "skirtingHeight", Order = 20)]
        public double SkirtingHeight { get; set; }

        /// <summary>Mỗi hình một khung giấy (TK13).</summary>
        [DataMember(Name = "sheetPerView", Order = 21)]
        public bool SheetPerView { get; set; }

        /// <summary>
        /// Tên phòng mới khi triển khai bằng bấm điểm vào chỗ chưa có phòng (workflow v2, người dùng chốt 08/11); rỗng = "Phòng". Phòng có sẵn giữ tên của nó.
        /// </summary>
        [DataMember(Name = "roomName", Order = 22)]
        public string RoomName { get; set; } = null!;

        public RoomDeployPreset Clone()
        {
            var copy = (RoomDeployPreset)MemberwiseClone();
            copy.PlanTemplates = PlanTemplates.ToList();
            copy.Frame = Frame.Clone();
            copy.FloorLayers = FloorLayers?.Select(l => l.Clone()).ToList();
            copy.CeilingLayers = CeilingLayers?.Select(l => l.Clone()).ToList();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Name = (Name ?? string.Empty).Trim();
            Layout = RoomDeployLayouts.Normalize(Layout);
            PlanTemplates = (PlanTemplates ?? new List<string>()).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            if (!(Scale > 0))
            {
                Scale = RoomDeploy.DefaultScale;
            }

            Paper = SheetPapers.Normalize(Paper);
            Frame ??= new DeployFrameSettings();
            FloorLayers = FloorLayers?.Where(l => l != null && l.Thickness > 0).ToList();
            CeilingLayers = CeilingLayers?.Where(l => l != null && l.Thickness > 0).ToList();
            RoomName = (RoomName ?? string.Empty).Trim();
        }

        private void SetDefaults()
        {
            Name = string.Empty;
            Layout = RoomDeployLayouts.Around;
            Scale = RoomDeploy.DefaultScale;
            Gap = 0;
            ShowDims = true;
            ShowLevels = true;
            ShowTitles = true;
            PlanTemplates = new List<string>();
            WithSheet = false;
            CeilingHeight = 0;
            FloorFinishThickness = -1;
            CeilingThickness = -1;
            Paper = string.Empty;
            Landscape = true;
            AutoScale = true; // B6a: mẫu mới mặc định Tự
            Frame = new DeployFrameSettings();
            FloorLayers = null;
            CeilingLayers = null;
            SkirtingHeight = -1;
            SheetPerView = true;
            RoomName = string.Empty;
        }
    }

    [DataContract]
    public sealed class RoomDeployPresetSet
    {
        public RoomDeployPresetSet()
        {
            Presets = new List<RoomDeployPreset>();
            DefaultName = string.Empty;
        }

        [DataMember(Name = "presets", Order = 1)]
        public List<RoomDeployPreset> Presets { get; set; }

        /// <summary>Mẫu tự áp khi mở bảng triển khai cho phòng mới (rỗng = không).</summary>
        [DataMember(Name = "default", Order = 2)]
        public string DefaultName { get; set; }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Presets = (Presets ?? new List<RoomDeployPreset>()).Where(p => p != null && p.Name.Length > 0).ToList();
            DefaultName ??= string.Empty;
        }
    }

    /// <summary>Quy tắc thư viện mẫu triển khai (thuần — test <c>RoomDeployPresetTests</c>).</summary>
    public static class RoomDeployPresetRules
    {
        public const string NamePrefix = "Mẫu ";

        /// <summary>Tên phòng mới khi mẫu không ghi tên (như Đặt phòng).</summary>
        public const string DefaultRoomName = "Phòng";

        /// <summary>Tên cho phòng tạo mới khi triển khai: tên phòng của mẫu; không có mẫu / ô trống → "Phòng".</summary>
        public static string NewRoomName(RoomDeployPreset? preset) =>
            string.IsNullOrWhiteSpace(preset?.RoomName) ? DefaultRoomName : preset!.RoomName.Trim();

        /// <summary>Mẫu theo tên (không phân biệt hoa thường).</summary>
        public static RoomDeployPreset? Find(RoomDeployPresetSet set, string? name) =>
            string.IsNullOrWhiteSpace(name) ? null
                : set?.Presets.FirstOrDefault(p => string.Equals(p.Name, name!.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Tên gợi ý chưa dùng: "Mẫu 1", "Mẫu 2"…; có <paramref name="baseName"/> → "tên (2)", "tên (3)"….</summary>
        public static string SuggestName(RoomDeployPresetSet set, string? baseName = null)
        {
            var used = new HashSet<string>((set?.Presets ?? new List<RoomDeployPreset>()).Select(p => p.Name), StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(baseName))
            {
                string root = baseName!.Trim();
                if (!used.Contains(root))
                {
                    return root;
                }

                for (int i = 2; ; i++)
                {
                    string candidate = root + " (" + i.ToString(CultureInfo.InvariantCulture) + ")";
                    if (!used.Contains(candidate))
                    {
                        return candidate;
                    }
                }
            }

            for (int i = 1; ; i++)
            {
                string candidate = NamePrefix + i.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>Lưu (cùng tên → thay, không → thêm). Tên trống → lỗi.</summary>
        public static void Save(RoomDeployPresetSet set, RoomDeployPreset preset)
        {
            if (set is null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            string name = (preset?.Name ?? string.Empty).Trim();
            if (name.Length == 0)
            {
                throw new ArgumentException("Mẫu cần có tên.", nameof(preset));
            }

            RoomDeployPreset copy = preset!.Clone();
            copy.Name = name;
            int index = set.Presets.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                set.Presets[index] = copy;
            }
            else
            {
                set.Presets.Add(copy);
            }
        }

        /// <summary>Nhân bản → tên "tên (2)"; trả mẫu mới (null nếu không có mẫu gốc).</summary>
        public static RoomDeployPreset? Duplicate(RoomDeployPresetSet set, string name)
        {
            RoomDeployPreset? source = Find(set, name);
            if (source is null)
            {
                return null;
            }

            RoomDeployPreset copy = source.Clone();
            copy.Name = SuggestName(set, source.Name);
            set.Presets.Add(copy);
            return copy;
        }

        /// <summary>Xóa; mẫu mặc định bị xóa → bỏ mặc định.</summary>
        public static bool Delete(RoomDeployPresetSet set, string name)
        {
            RoomDeployPreset? found = Find(set, name);
            if (found is null)
            {
                return false;
            }

            set.Presets.Remove(found);
            if (string.Equals(set.DefaultName, found.Name, StringComparison.OrdinalIgnoreCase))
            {
                set.DefaultName = string.Empty;
            }

            return true;
        }

        /// <summary>Hoàn tác xóa: đặt lại mẫu đúng chỗ cũ; tên đã có mẫu khác dùng thì thêm số. Trả tên sau khi đặt lại.</summary>
        public static string Restore(RoomDeployPresetSet set, RoomDeployPreset preset, int index, bool wasDefault)
        {
            RoomDeployPreset back = preset.Clone();
            if (Find(set, back.Name) != null)
            {
                back.Name = SuggestName(set, back.Name);
            }

            set.Presets.Insert(Math.Max(0, Math.Min(index, set.Presets.Count)), back);
            if (wasDefault)
            {
                set.DefaultName = back.Name;
            }

            return back.Name;
        }

        /// <summary>Đổi tên; trống / trùng mẫu khác → lỗi (chuỗi), đúng → null. Mặc định đi theo tên mới.</summary>
        public static string? Rename(RoomDeployPresetSet set, string oldName, string newName)
        {
            RoomDeployPreset? found = Find(set, oldName);
            string name = (newName ?? string.Empty).Trim();
            if (found is null)
            {
                return "Không có mẫu \"" + oldName + "\".";
            }

            if (name.Length == 0)
            {
                return "Mẫu cần có tên.";
            }

            RoomDeployPreset? other = Find(set, name);
            if (other != null && !ReferenceEquals(other, found))
            {
                return "Đã có mẫu tên \"" + name + "\".";
            }

            if (string.Equals(set.DefaultName, found.Name, StringComparison.OrdinalIgnoreCase))
            {
                set.DefaultName = name;
            }

            found.Name = name;
            return null;
        }

        /// <summary>Gộp mẫu nhập từ file: trùng tên → thêm hậu tố " (2)"…; trả số mẫu đã thêm.</summary>
        public static int Merge(RoomDeployPresetSet set, RoomDeployPresetSet imported)
        {
            int added = 0;
            foreach (RoomDeployPreset preset in imported?.Presets ?? new List<RoomDeployPreset>())
            {
                RoomDeployPreset copy = preset.Clone();
                copy.Name = SuggestName(set, preset.Name);
                set.Presets.Add(copy);
                added++;
            }

            return added;
        }

        /// <summary>Mẫu từ thiết lập đang dùng của bộ triển khai + phòng (tên kịch bản theo <paramref name="templates"/>).</summary>
        public static RoomDeployPreset FromDeploy(string name, RoomDeploy deploy, Room? room, bool withSheet, IEnumerable<(string Id, string Name)>? templates,
            string? roomName = null)
        {
            List<(string Id, string Name)> list = (templates ?? Enumerable.Empty<(string Id, string Name)>()).ToList();
            return new RoomDeployPreset
            {
                Name = (name ?? string.Empty).Trim(),
                Layout = RoomDeployLayouts.Normalize(deploy.Layout),
                Scale = deploy.Scale > 0 ? deploy.Scale : RoomDeploy.DefaultScale,
                Gap = Math.Max(0, deploy.Gap),
                ShowDims = deploy.ShowDims,
                ShowLevels = deploy.ShowLevels,
                ShowTitles = deploy.ShowTitles,
                ShowOpeningCodes = deploy.ShowOpeningCodes,
                PlanTemplates = deploy.PlanTemplateIds.Select(id => list.FirstOrDefault(t => t.Id == id).Name).Where(n => !string.IsNullOrEmpty(n)).ToList(),
                WithSheet = withSheet,
                CeilingHeight = room?.CeilingHeight ?? 0,
                FloorFinishThickness = room?.FloorFinishThickness ?? -1,
                CeilingThickness = room?.CeilingThickness ?? -1,
                Paper = SheetPapers.Normalize(deploy.Paper),
                Landscape = deploy.Landscape,
                AutoScale = deploy.AutoScale,
                Frame = deploy.Frame.Clone(),
                FloorLayers = room != null && room.FloorLayers.Count > 0 ? room.FloorLayers.Select(l => l.Clone()).ToList() : null,
                CeilingLayers = room != null && room.CeilingLayers.Count > 0 ? room.CeilingLayers.Select(l => l.Clone()).ToList() : null,
                SkirtingHeight = room?.SkirtingHeight ?? -1,
                SheetPerView = deploy.SheetPerView,
                RoomName = (roomName ?? string.Empty).Trim(),
            };
        }

        /// <summary>
        /// Áp mẫu: thiết lập bộ (kịch bản theo tên — tên không có trong bản vẽ bỏ qua) + thông số phòng (nếu mẫu có). Không đổi mặt đứng / phòng gắn bộ.
        /// </summary>
        public static void Apply(RoomDeployPreset preset, RoomDeploy deploy, Room? room, IEnumerable<(string Id, string Name)>? templates)
        {
            if (preset is null || deploy is null)
            {
                return;
            }

            List<(string Id, string Name)> list = (templates ?? Enumerable.Empty<(string Id, string Name)>()).ToList();
            deploy.Layout = RoomDeployLayouts.Normalize(preset.Layout);
            deploy.Scale = preset.Scale > 0 ? preset.Scale : RoomDeploy.DefaultScale;
            deploy.Gap = Math.Max(0, preset.Gap);
            deploy.ShowDims = preset.ShowDims;
            deploy.ShowLevels = preset.ShowLevels;
            deploy.ShowTitles = preset.ShowTitles;
            deploy.ShowOpeningCodes = preset.ShowOpeningCodes;
            deploy.PlanTemplateIds = preset.PlanTemplates
                .Select(n => list.FirstOrDefault(t => string.Equals(t.Name, n, StringComparison.OrdinalIgnoreCase)).Id)
                .Where(id => !string.IsNullOrEmpty(id)).Distinct().ToList();
            deploy.Preset = preset.Name;
            deploy.Paper = SheetPapers.Normalize(preset.Paper);
            deploy.Landscape = preset.Landscape;
            deploy.AutoScale = preset.AutoScale;
            deploy.Frame = preset.Frame.Clone();
            deploy.SheetPerView = preset.SheetPerView;
            if (room != null)
            {
                if (preset.CeilingHeight > 0)
                {
                    room.CeilingHeight = preset.CeilingHeight;
                }

                if (preset.FloorFinishThickness >= 0)
                {
                    room.FloorFinishThickness = preset.FloorFinishThickness;
                }

                if (preset.CeilingThickness >= 0)
                {
                    room.CeilingThickness = preset.CeilingThickness;
                }

                if (preset.FloorLayers?.Count > 0)
                {
                    room.FloorLayers = preset.FloorLayers.Select(l => l.Clone()).ToList();
                }

                if (preset.CeilingLayers?.Count > 0)
                {
                    room.CeilingLayers = preset.CeilingLayers.Select(l => l.Clone()).ToList();
                }

                if (preset.SkirtingHeight >= 0)
                {
                    room.SkirtingHeight = preset.SkirtingHeight;
                }

                RoomRules.SyncLayers(room);
            }
        }

        public static string ToJson(RoomDeployPresetSet set) => JsonCodec.Serialize(set ?? new RoomDeployPresetSet());

        /// <summary>Đọc JSON thư viện; hỏng / trống → bộ rỗng (không ném lỗi).</summary>
        public static RoomDeployPresetSet FromJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new RoomDeployPresetSet();
            }

            try
            {
                return JsonCodec.Deserialize<RoomDeployPresetSet>(json!) ?? new RoomDeployPresetSet();
            }
            catch (Exception)
            {
                return new RoomDeployPresetSet();
            }
        }
    }
}
