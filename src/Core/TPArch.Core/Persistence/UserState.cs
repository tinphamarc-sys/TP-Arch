using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;

namespace TPArch.Core.Persistence
{
    /// <summary>
    /// Thiết lập người dùng lưu trên máy (AGENTS.md nguyên tắc giao diện 22, người dùng chốt 02/11): mọi lựa chọn nhỏ khi vẽ, trên tab, mini panel… nhớ qua các lần
    /// mở AutoCAD và qua các lần cập nhật tool. Kho khóa → chuỗi; khóa lạ (bản mới hơn / cũ hơn ghi) được GIỮ NGUYÊN khi ghi lại → đổi phiên bản không mất gì.
    /// Khóa đặt theo "&lt;module&gt;.&lt;việc&gt;.&lt;thông số&gt;" (vd. "walls.draw.justification"). Thuần — test <c>UserStateTests</c>.
    /// </summary>
    [DataContract]
    public sealed class UserState
    {
        [DataMember(Name = "values", Order = 1)]
        private Dictionary<string, string>? _values;

        private Dictionary<string, string> Values => _values ??= new Dictionary<string, string>(StringComparer.Ordinal);

        public IReadOnlyCollection<string> Keys => Values.Keys;

        public bool Contains(string key) => key != null && Values.ContainsKey(key);

        public string GetString(string key, string fallback = "") =>
            key != null && Values.TryGetValue(key, out string? value) && value != null ? value : fallback;

        public double GetNumber(string key, double fallback) =>
            key != null && Values.TryGetValue(key, out string? value)
            && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double number)
            && !double.IsNaN(number) && !double.IsInfinity(number)
                ? number
                : fallback;

        public bool GetFlag(string key, bool fallback) =>
            key != null && Values.TryGetValue(key, out string? value) ? value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) : fallback;

        /// <summary>Đối tượng có [DataContract] lưu dạng JSON; không có / hỏng → null.</summary>
        public T? GetObject<T>(string key)
            where T : class
        {
            string json = GetString(key);
            if (json.Length == 0)
            {
                return null;
            }

            try
            {
                return JsonCodec.Deserialize<T>(json);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Ghi giá trị; trả về true nếu khác giá trị cũ (để biết có cần ghi file).</summary>
        public bool SetString(string key, string? value)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("Thiếu khóa.", nameof(key));
            }

            string text = value ?? string.Empty;
            if (Values.TryGetValue(key, out string? old) && string.Equals(old, text, StringComparison.Ordinal))
            {
                return false;
            }

            Values[key] = text;
            return true;
        }

        public bool SetNumber(string key, double value) =>
            !double.IsNaN(value) && !double.IsInfinity(value) && SetString(key, value.ToString("R", CultureInfo.InvariantCulture));

        public bool SetFlag(string key, bool value) => SetString(key, value ? "1" : "0");

        public bool SetObject<T>(string key, T? value)
            where T : class =>
            value is null ? Remove(key) : SetString(key, JsonCodec.Serialize(value));

        public bool Remove(string key) => key != null && Values.Remove(key);

        /// <summary>Xóa mọi khóa bắt đầu bằng <paramref name="prefix"/> (vd. "hints." — hiện lại mọi gợi ý); trả về số khóa đã xóa.</summary>
        public int RemovePrefix(string prefix)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return 0;
            }

            List<string> keys = new List<string>();
            foreach (string key in Values.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    keys.Add(key);
                }
            }

            foreach (string key in keys)
            {
                Values.Remove(key);
            }

            return keys.Count;
        }

        /// <summary>Chép mọi khóa của <paramref name="other"/> đè lên bản này (gộp khi hai AutoCAD cùng ghi một file).</summary>
        public void MergeFrom(UserState other)
        {
            if (other is null)
            {
                return;
            }

            foreach (KeyValuePair<string, string> pair in other.Values)
            {
                Values[pair.Key] = pair.Value;
            }
        }

        public string Serialize() => JsonCodec.Serialize(this);

        /// <summary>Đọc file; rỗng / hỏng → bộ trống (mọi thông số về mặc định, không lỗi).</summary>
        public static UserState Deserialize(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return new UserState();
            }

            try
            {
                return JsonCodec.Deserialize<UserState>(json!);
            }
            catch (Exception)
            {
                return new UserState();
            }
        }
    }
}
