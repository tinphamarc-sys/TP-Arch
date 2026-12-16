using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using TPArch.Core.Geometry;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Chữ ký "đầu vào" của một món trong hình triển khai (người dùng 29/11: "chỉ thay đổi những chỗ nào mới vẽ lại, còn lại không thay đổi thì đừng vẽ lại"): mọi thuộc tính công
    /// khai của dữ liệu dựng hình + ngữ cảnh vẽ (chỗ đặt, tỷ lệ, thiết lập, bản build). Chữ ký trùng và đối tượng chưa bị sửa → giữ nguyên, không xóa / tạo lại. Đọc bằng phản chiếu
    /// để thuộc tính MỚI thêm sau này tự được tính vào (không phải nhớ khai báo). Thuần — test <c>DeployItemSignatureTests</c>.
    /// </summary>
    public static class DeployItemSignature
    {
        private const int MaxDepth = 8;

        private static readonly ConcurrentDictionary<Type, MemberInfo[]> Members = new ConcurrentDictionary<Type, MemberInfo[]>();

        public static string Of(params object?[] parts) => Rounded(4, parts);

        /// <summary>Như <see cref="Of"/> nhưng số làm tròn <paramref name="digits"/> chữ số thập phân (mã cố định của món — <see cref="DeployItemKeys"/>: lệch vụn không đổi mã).</summary>
        public static string Rounded(int digits, params object?[] parts)
        {
            var sb = new StringBuilder();
            foreach (object? part in parts ?? new object?[0])
            {
                Describe(sb, part, 0, digits);
                sb.Append('|');
            }

            return DeployFingerprint.Hash(sb.ToString()) + "-" + sb.Length.ToString("x", CultureInfo.InvariantCulture);
        }

        private static void Describe(StringBuilder sb, object? value, int depth, int digits)
        {
            switch (value)
            {
                case null:
                    sb.Append('~');
                    return;
                case string text:
                    sb.Append(text.Length).Append(':').Append(text);
                    return;
                case double number:
                    sb.Append((Math.Round(number, digits) + 0.0).ToString("R", CultureInfo.InvariantCulture));
                    return;
                case float single:
                    sb.Append(single.ToString("R", CultureInfo.InvariantCulture));
                    return;
                case Enum _:
                    sb.Append(value.ToString());
                    return;
                case IFormattable formattable when value.GetType().Namespace == "System":
                    sb.Append(formattable.ToString(null, CultureInfo.InvariantCulture));
                    return;
                case bool flag:
                    sb.Append(flag ? '1' : '0');
                    return;
                case Vector2 point: // toạ độ — bỏ các thuộc tính tính ra (độ dài, góc)
                    Describe(sb, point.X, depth, digits);
                    sb.Append(';');
                    Describe(sb, point.Y, depth, digits);
                    return;
                case Segment2 segment:
                    Describe(sb, segment.Start, depth, digits);
                    sb.Append('>');
                    Describe(sb, segment.End, depth, digits);
                    return;
            }

            if (depth >= MaxDepth)
            {
                throw new InvalidOperationException("Dữ liệu dựng hình lồng quá sâu để lập chữ ký: " + value.GetType().Name);
            }

            if (value is IEnumerable sequence)
            {
                sb.Append('[');
                foreach (object? item in sequence)
                {
                    Describe(sb, item, depth + 1, digits);
                    sb.Append(',');
                }

                sb.Append(']');
                return;
            }

            Type type = value.GetType();
            sb.Append(type.Name).Append('{');
            foreach (MemberInfo member in Members.GetOrAdd(type, Read))
            {
                sb.Append(member.Name).Append('=');
                object? held;
                try
                {
                    held = member is PropertyInfo property ? property.GetValue(value) : ((FieldInfo)member).GetValue(value);
                }
                catch (TargetInvocationException)
                {
                    held = null; // thuộc tính tính ra không tính được cho dữ liệu này (vd. hướng của đoạn dài 0)
                }

                Describe(sb, held, depth + 1, digits);
                sb.Append(';');
            }

            sb.Append('}');
        }

        /// <summary>Thuộc tính + trường công khai của đối tượng (không tĩnh, không chỉ số, bỏ thuộc tính trả về chính kiểu đó — vd. vector đơn vị tính ra).</summary>
        private static MemberInfo[] Read(Type type) => type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.PropertyType != type)
            .Cast<MemberInfo>()
            .Concat(type.GetFields(BindingFlags.Instance | BindingFlags.Public))
            .OrderBy(m => m.Name, StringComparer.Ordinal)
            .ToArray();
    }
}
