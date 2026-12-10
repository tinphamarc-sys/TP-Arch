using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Cấu tạo cửa theo MÃ (người dùng chốt 10/12: "Theo mã cửa" — mọi cửa cùng mã một cấu tạo; spec project/door-board.md mục "Cấu tạo"). Một bản ghi NOD cho cả bản vẽ, dùng
    /// chung cửa tool vẽ, cửa xref, cửa nền đối tác (cửa xref "Riêng" không có kiểu nên không gắn vào <see cref="DoorType.Construction"/> được).
    /// </summary>
    [DataContract]
    public sealed class DoorBuildSet
    {
        public DoorBuildSet()
        {
            SetDefaults();
        }

        /// <summary>Mã cửa (không phân biệt hoa thường) → chữ cấu tạo người dùng gõ / chọn từ mẫu.</summary>
        [DataMember(Name = "codes", Order = 1)]
        public Dictionary<string, string> Codes { get; set; } = null!;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) =>
            Codes = new Dictionary<string, string>(Codes ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);

        private void SetDefaults() => Codes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Một mẫu cấu tạo đề xuất: tên ngắn (danh sách) + chữ đầy đủ (vào ô Cấu tạo / bảng cửa).</summary>
    [DataContract]
    public sealed class DoorBuildPreset
    {
        [DataMember(Name = "name", Order = 1)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Name = "text", Order = 2)]
        public string Text { get; set; } = string.Empty;

        /// <summary>Mẫu riêng của người dùng (nhớ trên máy) — xóa được.</summary>
        public bool Mine { get; set; }

        public override string ToString() => Name;
    }

    [DataContract]
    internal sealed class DoorBuildPresetsFileDto
    {
        [DataMember(Name = "presets", Order = 1)]
        public List<DoorBuildPreset>? Presets { get; set; }
    }

    public static class DoorBuildRules
    {
        public const string DataType = "tpa.doorbuilds";

        /// <summary>Bản ghi NOD — bộ theo dõi của bảng cửa coi là "dữ liệu bảng" (đổi → bảng tự vẽ lại hàng CẤU TẠO).</summary>
        public const string NodKey = "TPA_DOOR_BUILDS";

        /// <summary>File mẫu có sẵn trong thư mục standards/ (chép theo gói cài).</summary>
        public const string PresetsFile = "door-builds.json";

        /// <summary>Khóa <c>state.json</c> (AGENTS mục 22) — mẫu riêng của người dùng, mới nhất trước.</summary>
        public const string MineKey = "doors.build.mine";

        public const int MaxMine = 30;

        /// <summary>Tên mẫu riêng hiện trong danh sách (cắt bớt chữ dài).</summary>
        public const int MineNameLength = 40;

        public static readonly EnvelopeSerializer<DoorBuildSet> Serializer = new EnvelopeSerializer<DoorBuildSet>(DataType, 1);

        /// <summary>Cấu tạo của mã; chưa có → rỗng.</summary>
        public static string Get(DoorBuildSet? set, string? code)
        {
            string key = (code ?? string.Empty).Trim();
            return set != null && key.Length > 0 && set.Codes.TryGetValue(key, out string? text) ? text ?? string.Empty : string.Empty;
        }

        /// <summary>Ghi cấu tạo của mã (gõ trống = bỏ). true = có đổi. Giữ đúng chữ người dùng gõ (chỉ bỏ khoảng trắng hai đầu).</summary>
        public static bool Set(DoorBuildSet set, string? code, string? text)
        {
            if (set is null)
            {
                throw new ArgumentNullException(nameof(set));
            }

            string key = (code ?? string.Empty).Trim();
            if (key.Length == 0)
            {
                return false;
            }

            string value = (text ?? string.Empty).Trim();
            string current = Get(set, key);
            if (string.Equals(current, value, StringComparison.Ordinal))
            {
                return false;
            }

            if (value.Length == 0)
            {
                set.Codes.Remove(key);
            }
            else
            {
                set.Codes[key] = value;
            }

            return true;
        }

        /// <summary>Đổi tên mã (đổi mã cửa ở panel, Đồng bộ): cấu tạo đi theo mã mới nếu mã mới chưa có. true = có đổi.</summary>
        public static bool Rename(DoorBuildSet set, string? from, string? to)
        {
            string a = (from ?? string.Empty).Trim();
            string b = (to ?? string.Empty).Trim();
            if (set is null || a.Length == 0 || b.Length == 0 || string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || !set.Codes.TryGetValue(a, out string? text))
            {
                return false;
            }

            if (Get(set, b).Length > 0)
            {
                return false; // mã mới đã có cấu tạo riêng: giữ
            }

            set.Codes[b] = text;
            return true;
        }

        /// <summary>Mẫu có sẵn từ <c>standards/door-builds.json</c>; thiếu / hỏng → danh sách rỗng (tool vẫn chạy, người dùng gõ tay).</summary>
        public static List<DoorBuildPreset> ParsePresets(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new List<DoorBuildPreset>();
            }

            try
            {
                return (JsonCodec.Deserialize<DoorBuildPresetsFileDto>(json!)?.Presets ?? new List<DoorBuildPreset>())
                    .Where(p => p != null && !string.IsNullOrWhiteSpace(p.Text))
                    .Select(p => new DoorBuildPreset { Name = string.IsNullOrWhiteSpace(p.Name) ? NameOf(p.Text) : p.Name.Trim(), Text = p.Text.Trim() })
                    .ToList();
            }
            catch (Exception ex) when (ex is SerializationException || ex is ArgumentException || ex is FormatException || ex is InvalidOperationException)
            {
                return new List<DoorBuildPreset>();
            }
        }

        /// <summary>Danh sách hiện trong panel: mẫu riêng (mới nhất trước) rồi mẫu có sẵn; chữ trùng chỉ hiện một lần (giữ bản riêng).</summary>
        public static List<DoorBuildPreset> Merge(IEnumerable<string>? mine, IEnumerable<DoorBuildPreset>? builtIn)
        {
            var result = new List<DoorBuildPreset>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string text in (mine ?? Enumerable.Empty<string>()).Select(t => (t ?? string.Empty).Trim()).Where(t => t.Length > 0))
            {
                if (seen.Add(text))
                {
                    result.Add(new DoorBuildPreset { Name = NameOf(text), Text = text, Mine = true });
                }
            }

            foreach (DoorBuildPreset preset in builtIn ?? Enumerable.Empty<DoorBuildPreset>())
            {
                if (preset != null && seen.Add(preset.Text.Trim()))
                {
                    result.Add(new DoorBuildPreset { Name = preset.Name, Text = preset.Text.Trim() });
                }
            }

            return result;
        }

        /// <summary>Lưu chữ đang gõ thành mẫu riêng: lên đầu danh sách, không trùng, tối đa <see cref="MaxMine"/>.</summary>
        public static List<string> AddMine(IEnumerable<string>? mine, string? text)
        {
            string value = (text ?? string.Empty).Trim();
            var list = (mine ?? Enumerable.Empty<string>()).Select(t => (t ?? string.Empty).Trim()).Where(t => t.Length > 0).ToList();
            if (value.Length == 0)
            {
                return list;
            }

            list.RemoveAll(t => string.Equals(t, value, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, value);
            return list.Take(MaxMine).ToList();
        }

        public static List<string> RemoveMine(IEnumerable<string>? mine, string? text)
        {
            string value = (text ?? string.Empty).Trim();
            return (mine ?? Enumerable.Empty<string>()).Select(t => (t ?? string.Empty).Trim())
                .Where(t => t.Length > 0 && !string.Equals(t, value, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        /// <summary>Tên ngắn của mẫu riêng: dòng / vế đầu, cắt ở <see cref="MineNameLength"/> ký tự.</summary>
        public static string NameOf(string? text)
        {
            string value = (text ?? string.Empty).Trim();
            int cut = value.IndexOfAny(new[] { '\n', '\r', ';' });
            if (cut > 0)
            {
                value = value.Substring(0, cut).Trim();
            }

            return value.Length > MineNameLength ? value.Substring(0, MineNameLength - 1).TrimEnd() + "…" : value;
        }
    }
}
