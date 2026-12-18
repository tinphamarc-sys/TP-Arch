using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace TPArch.Core.Settings
{
    /// <summary>Kiểm tra cài đặt trước khi lưu. Trả về danh sách lỗi tiếng Việt (rỗng = hợp lệ).</summary>
    public static class SettingsValidator
    {
        private static readonly char[] InvalidLayerChars = { '<', '>', '/', '\\', '"', ':', ';', '?', '*', '|', ',', '=', '`' };

        public static IReadOnlyList<string> Validate(ProjectSettings settings)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var errors = new List<string>();

            if (!(settings.DrawingScale > 0))
            {
                errors.Add("Tỷ lệ bản vẽ phải lớn hơn 0.");
            }

            if (!(settings.PaperTextHeightMm > 0))
            {
                errors.Add("Cao chữ trên giấy phải lớn hơn 0.");
            }

            if (!(SettingsRules.WallHeight(settings) > 0))
            {
                errors.Add("Chiều cao tường phải lớn hơn 0 (kiểm tra cao độ sàn trên, chân tường, cao dầm hoặc giá trị nhập tay).");
            }

            ValidateMaterials(settings.Materials, errors);
            ValidateDoorTypes(settings.DoorTypes, errors);
            ValidateLayers(settings.Layers, errors);
            ValidateNaming(settings.Naming, errors);
            return errors;
        }

        public static bool IsValidLayerName(string? name) =>
            !string.IsNullOrWhiteSpace(name) && name!.IndexOfAny(InvalidLayerChars) < 0 && name.Length <= 255;

        private static void ValidateMaterials(List<MaterialDefinition> materials, List<string> errors)
        {
            for (int i = 0; i < materials.Count; i++)
            {
                MaterialDefinition m = materials[i];
                string row = Row(i);
                if (string.IsNullOrWhiteSpace(m.Name))
                {
                    errors.Add($"Vật liệu {row}: chưa có tên.");
                }

                if (string.IsNullOrWhiteSpace(m.Id))
                {
                    errors.Add($"Vật liệu {row}: thiếu mã nội bộ (id).");
                }

                if (!(m.HatchSpacing > 0))
                {
                    errors.Add($"Vật liệu {row} ({m.Name}): mật độ hatch (khoảng nét khi in, mm) phải lớn hơn 0.");
                }
            }

            foreach (string id in Duplicates(materials.Select(m => m.Id), StringComparer.Ordinal))
            {
                errors.Add($"Mã vật liệu '{id}' bị trùng.");
            }
        }

        private static void ValidateDoorTypes(List<DoorTypeDefinition> doorTypes, List<string> errors)
        {
            for (int i = 0; i < doorTypes.Count; i++)
            {
                DoorTypeDefinition d = doorTypes[i];
                string row = Row(i);
                if (string.IsNullOrWhiteSpace(d.Name))
                {
                    errors.Add($"Loại cửa {row}: chưa có tên.");
                }

                if (string.IsNullOrWhiteSpace(d.Code))
                {
                    errors.Add($"Loại cửa {row} ({d.Name}): chưa có ký hiệu.");
                }
            }

            foreach (string code in Duplicates(doorTypes.Select(d => d.Code.Trim()), StringComparer.OrdinalIgnoreCase))
            {
                errors.Add($"Ký hiệu loại cửa '{code}' bị trùng.");
            }

            foreach (string id in Duplicates(doorTypes.Select(d => d.Id), StringComparer.Ordinal))
            {
                errors.Add($"Mã loại cửa '{id}' bị trùng.");
            }
        }

        private static void ValidateLayers(List<LayerDefinition> layers, List<string> errors)
        {
            foreach (LayerDefinition layer in layers)
            {
                if (!IsValidLayerName(layer.Layer))
                {
                    errors.Add($"Layer của '{layer.Name}': tên '{layer.Layer}' không hợp lệ (rỗng hoặc có ký tự < > / \\ \" : ; ? * | , = `).");
                }

                if (layer.Color < 1 || layer.Color > 255)
                {
                    errors.Add($"Layer của '{layer.Name}': màu phải trong khoảng 1–255.");
                }

                if (!string.IsNullOrWhiteSpace(layer.TrueColor) && LayerStyles.ParseTrueColor(layer.TrueColor) is null)
                {
                    errors.Add($"Layer của '{layer.Name}': màu RGB '{layer.TrueColor}' phải dạng R,G,B (0–255).");
                }

                if (layer.Transparency < 0 || layer.Transparency > LayerStyles.MaxTransparency)
                {
                    errors.Add($"Layer của '{layer.Name}': độ trong suốt phải trong khoảng 0–{LayerStyles.MaxTransparency}.");
                }

                if (layer.LinetypeScale < 0 || double.IsNaN(layer.LinetypeScale) || double.IsInfinity(layer.LinetypeScale))
                {
                    errors.Add($"Layer của '{layer.Name}': độ giãn nét phải là số dương.");
                }
            }

            foreach (string id in LayerIds.All)
            {
                if (!layers.Any(l => string.Equals(l.Id, id, StringComparison.Ordinal)))
                {
                    errors.Add($"Thiếu layer chuẩn '{id}'.");
                }
            }
        }

        private static void ValidateNaming(NamingSettings naming, List<string> errors)
        {
            foreach (NamingRule rule in naming.Rules)
            {
                if (rule.StartNumber < 0)
                {
                    errors.Add($"Quy tắc đặt tên '{rule.ObjectType}': số bắt đầu không được âm.");
                }

                if (!NamingGrouping.All.Contains(rule.Grouping))
                {
                    errors.Add($"Quy tắc đặt tên '{rule.ObjectType}': cách nhóm '{rule.Grouping}' không hợp lệ.");
                }

                if (!NamingOrder.All.Contains(rule.Order))
                {
                    errors.Add($"Quy tắc đặt tên '{rule.ObjectType}': thứ tự '{rule.Order}' không hợp lệ.");
                }

                if (rule.InstanceFormat.IndexOf("{name}", StringComparison.Ordinal) < 0)
                {
                    errors.Add($"Quy tắc đặt tên '{rule.ObjectType}': định dạng phải chứa {{name}}.");
                }
            }
        }

        private static IEnumerable<string> Duplicates(IEnumerable<string> values, StringComparer comparer) =>
            values.Where(v => !string.IsNullOrWhiteSpace(v))
                  .GroupBy(v => v, comparer)
                  .Where(g => g.Count() > 1)
                  .Select(g => g.Key);

        private static string Row(int index) => "dòng " + (index + 1).ToString(CultureInfo.InvariantCulture);
    }
}
