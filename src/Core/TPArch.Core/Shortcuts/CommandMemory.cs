using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Shortcuts
{
    /// <summary>
    /// Thiết lập riêng của từng lệnh sửa theo nhịp AutoCAD (AGENTS.md mục 21, người dùng chốt 28/10): FILLET nhớ bán kính, CHAMFER nhớ khoảng vát, OFFSET
    /// nhớ khoảng cách, ARRAY nhớ số cột / hàng / khoảng… Mặc định như AutoCAD (bán kính 0); người dùng đổi bằng phím trong lệnh (R, D…), lần sau lệnh dùng luôn số
    /// đã nhập — KHÔNG hỏi lại mỗi lần. Lưu theo người dùng (%AppData%\TPArch\commands.json). Thuần — test <c>CommandMemoryTests</c>.
    /// </summary>
    [DataContract]
    public sealed class CommandMemory
    {
        public const string FilletRadius = "fillet.radius";
        public const string ChamferDistance = "chamfer.distance";
        public const string OffsetDistance = "offset.distance";
        public const string ArrayColumns = "array.columns";
        public const string ArrayRows = "array.rows";
        public const string ArrayColumnSpacing = "array.columnSpacing";
        public const string ArrayRowSpacing = "array.rowSpacing";
        public const string CopyMultiple = "copy.multiple";
        public const string FilletSolid = "fillet.solid";
        public const string ChamferSolid = "chamfer.solid";
        public const string BreakErase = "break.erase";

        /// <summary>Mặc định khi người dùng chưa đặt (như AutoCAD: FILLET / CHAMFER = 0; COPY nhiều bản).</summary>
        public static readonly IReadOnlyDictionary<string, double> Defaults = new Dictionary<string, double>
        {
            [FilletRadius] = 0,
            [ChamferDistance] = 0,
            [OffsetDistance] = 1000,
            [ArrayColumns] = 3,
            [ArrayRows] = 1,
            [ArrayColumnSpacing] = 3000,
            [ArrayRowSpacing] = 3000,
            [CopyMultiple] = 1,
            [FilletSolid] = 0,     // 0 = uốn tường (gộp + bo đường vẽ), 1 = bo đặc (tường giữ riêng, lấp góc trong)
            [ChamferSolid] = 0,
            [BreakErase] = 0,      // 0 = đoạn giữa thành tường riêng, 1 = xóa đoạn giữa (như BREAK)
        };

        [DataMember(Name = "values", Order = 1)]
        private Dictionary<string, double>? _values;

        private Dictionary<string, double> Values => _values ??= new Dictionary<string, double>();

        /// <summary>Số đã nhớ của <paramref name="key"/>; chưa có → <see cref="Defaults"/> (không có trong Defaults → 0).</summary>
        public double Get(string key)
        {
            if (key != null && Values.TryGetValue(key, out double value) && !double.IsNaN(value) && !double.IsInfinity(value))
            {
                return value;
            }

            return key != null && Defaults.TryGetValue(key, out double fallback) ? fallback : 0;
        }

        /// <summary>Số nguyên (số cột / hàng) — làm tròn, tối thiểu <paramref name="minimum"/>.</summary>
        public int GetCount(string key, int minimum = 1) => Math.Max(minimum, (int)Math.Round(Get(key)));

        public bool GetFlag(string key) => Get(key) != 0;

        /// <summary>Nhớ số mới; trả về true nếu khác số cũ (để biết có cần lưu file).</summary>
        public bool Set(string key, double value)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Thiếu khóa.", nameof(key));
            }

            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }

            if (Values.TryGetValue(key, out double old) && old == value)
            {
                return false;
            }

            Values[key] = value;
            return true;
        }

        public string Serialize() => JsonCodec.Serialize(this);

        /// <summary>Đọc file nhớ; JSON hỏng / rỗng → bộ nhớ mới (dùng mặc định).</summary>
        public static CommandMemory Deserialize(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new CommandMemory();
            }

            try
            {
                return JsonCodec.Deserialize<CommandMemory>(json!);
            }
            catch (Exception)
            {
                return new CommandMemory();
            }
        }
    }
}
