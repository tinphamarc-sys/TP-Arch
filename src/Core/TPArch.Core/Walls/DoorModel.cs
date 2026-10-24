using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Một model cửa trong thư viện cá nhân (spec docs/specs/walls/door-library.md): dựa trên cửa gốc của tool
    /// (loại, kiểu ký hiệu, B × H, bậu) + chi tiết vẽ (<see cref="OpeningStyle"/>: khuôn, cánh dày, góc mở, tỉ lệ cánh,
    /// block tự vẽ). Bản lề / hướng mở KHÔNG thuộc model — chỉnh bằng phím / chuột khi đặt.
    /// </summary>
    [DataContract]
    public sealed class DoorModel
    {
        public DoorModel()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Tên model hiện trong danh sách (vd. "Cửa gỗ phòng ngủ 900").</summary>
        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        /// <summary>Id loại cửa trong Cài đặt (Cửa đi, Cửa sổ...).</summary>
        [DataMember(Name = "doorTypeId", Order = 3)]
        public string DoorTypeId { get; set; } = null!;

        /// <summary>Kiểu ký hiệu (DoorSymbol); rỗng = theo loại cửa.</summary>
        [DataMember(Name = "symbol", Order = 4)]
        public string Symbol { get; set; } = null!;

        [DataMember(Name = "width", Order = 5)]
        public double Width { get; set; }

        [DataMember(Name = "height", Order = 6)]
        public double Height { get; set; }

        [DataMember(Name = "sillHeight", Order = 7)]
        public double SillHeight { get; set; }

        /// <summary>Tên / số hiệu cửa gợi ý khi đặt (vd. "D1"); rỗng = theo ký hiệu loại.</summary>
        [DataMember(Name = "openingName", Order = 8)]
        public string OpeningName { get; set; } = null!;

        [DataMember(Name = "style", Order = 9)]
        public OpeningStyle Style { get; set; } = null!;

        [DataMember(Name = "note", Order = 10)]
        public string Note { get; set; } = null!;

        public static DoorModel CreateNew(string name) => new DoorModel { Id = Guid.NewGuid().ToString("D"), Name = name ?? string.Empty };

        /// <summary>Model mới từ thông số cửa đang có (bảng "Thông tin cửa" hoặc cửa trong bản vẽ).</summary>
        public static DoorModel FromTemplate(OpeningTemplate template, string name)
        {
            if (template is null)
            {
                throw new ArgumentNullException(nameof(template));
            }

            DoorModel model = CreateNew(name);
            model.DoorTypeId = template.DoorTypeId ?? string.Empty;
            model.Symbol = template.Symbol ?? string.Empty;
            model.Width = template.Width;
            model.Height = template.Height;
            model.SillHeight = template.SillHeight;
            model.OpeningName = template.Name ?? string.Empty;
            model.Style = (template.Style ?? new OpeningStyle()).Clone().Normalize();
            model.Style.ModelId = string.Empty;
            model.Style.ModelName = string.Empty;
            return model;
        }

        /// <summary>Thông số để đặt cửa theo model (bản lề / hướng mở lấy từ <paramref name="orientationFrom"/> nếu có).</summary>
        public OpeningTemplate ToTemplate(OpeningTemplate? orientationFrom = null)
        {
            var template = new OpeningTemplate
            {
                DoorTypeId = DoorTypeId,
                Symbol = Symbol,
                Name = OpeningName,
                Width = Width,
                Height = Height,
                SillHeight = SillHeight,
                Style = StyleForOpening(),
            };
            if (orientationFrom != null)
            {
                template.HingeOnViewerLeft = orientationFrom.HingeOnViewerLeft;
                template.OpenTowardCursor = orientationFrom.OpenTowardCursor;
            }

            return template;
        }

        /// <summary>Chi tiết vẽ gắn kèm id / tên model — ghi vào cửa.</summary>
        public OpeningStyle StyleForOpening()
        {
            OpeningStyle style = Style.Clone().Normalize();
            style.ModelId = Id;
            style.ModelName = Name;
            return style;
        }

        /// <summary>Bản sao sâu; <paramref name="newId"/> = true để nhân bản thành model khác.</summary>
        public DoorModel Clone(bool newId = false)
        {
            var copy = (DoorModel)MemberwiseClone();
            copy.Style = Style.Clone();
            if (newId)
            {
                copy.Id = Guid.NewGuid().ToString("D");
            }

            return copy;
        }

        /// <summary>Lỗi dữ liệu (rỗng = hợp lệ).</summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(Name))
            {
                errors.Add("Tên model không được trống.");
            }

            if (!(Width > 0))
            {
                errors.Add($"{Name}: bề rộng phải lớn hơn 0.");
            }

            if (!(Height > 0))
            {
                errors.Add($"{Name}: chiều cao phải lớn hơn 0.");
            }

            if (SillHeight < 0)
            {
                errors.Add($"{Name}: cao độ bậu không được âm.");
            }

            if (Symbol.Length > 0 && !DoorSymbol.IsValid(Symbol))
            {
                errors.Add($"{Name}: kiểu ký hiệu \"{Symbol}\" không hợp lệ.");
            }

            return errors;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
            DoorTypeId ??= string.Empty;
            Symbol ??= string.Empty;
            OpeningName ??= string.Empty;
            Note ??= string.Empty;
            Style = (Style ?? new OpeningStyle()).Normalize();
            if (Id.Length == 0)
            {
                Id = Guid.NewGuid().ToString("D");
            }
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Name = string.Empty;
            DoorTypeId = string.Empty;
            Symbol = string.Empty;
            Width = 900;
            Height = 2200;
            SillHeight = 0;
            OpeningName = string.Empty;
            Style = new OpeningStyle();
            Note = string.Empty;
        }
    }

    /// <summary>Thư viện model cửa (một file JSON theo người dùng + các file block .dwg cùng thư mục).</summary>
    [DataContract]
    public sealed class DoorLibrary
    {
        public const int CurrentVersion = 1;

        public DoorLibrary()
        {
            SetDefaults();
        }

        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; }

        [DataMember(Name = "models", Order = 2)]
        public List<DoorModel> Models { get; set; } = null!;

        public DoorModel? Find(string? id) =>
            string.IsNullOrEmpty(id) ? null : Models.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.Ordinal));

        /// <summary>Tên chưa dùng: "Tên", "Tên (2)", "Tên (3)"...</summary>
        public string UniqueName(string baseName, string? exceptId = null)
        {
            string name = string.IsNullOrWhiteSpace(baseName) ? "Model cửa" : baseName.Trim();
            bool Taken(string n) => Models.Any(m => m.Id != exceptId && string.Equals(m.Name, n, StringComparison.OrdinalIgnoreCase));
            if (!Taken(name))
            {
                return name;
            }

            for (int i = 2; ; i++)
            {
                string candidate = $"{name} ({i})";
                if (!Taken(candidate))
                {
                    return candidate;
                }
            }
        }

        /// <summary>
        /// Nhập model từ thư viện khác: cùng id → thay (cập nhật bản mới), id mới → thêm (đổi tên nếu trùng).
        /// Trả về số model đã nhập.
        /// </summary>
        public int Import(DoorLibrary other)
        {
            if (other is null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            int count = 0;
            foreach (DoorModel incoming in other.Models)
            {
                DoorModel copy = incoming.Clone();
                int index = Models.FindIndex(m => m.Id == copy.Id);
                if (index >= 0)
                {
                    copy.Name = UniqueName(copy.Name, copy.Id);
                    Models[index] = copy;
                }
                else
                {
                    copy.Name = UniqueName(copy.Name);
                    Models.Add(copy);
                }

                count++;
            }

            return count;
        }

        /// <summary>Thư viện con chỉ gồm các model chọn (để xuất / chia sẻ).</summary>
        public DoorLibrary Subset(IEnumerable<string> ids)
        {
            var set = new HashSet<string>(ids ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            return new DoorLibrary { Models = Models.Where(m => set.Contains(m.Id)).Select(m => m.Clone()).ToList() };
        }

        public IReadOnlyList<string> Validate() => Models.SelectMany(m => m.Validate()).ToList();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Models = (Models ?? new List<DoorModel>()).Where(m => m != null).ToList();
        }

        private void SetDefaults()
        {
            Version = CurrentVersion;
            Models = new List<DoorModel>();
        }
    }

    /// <summary>Áp model cho cửa đã đặt (lệnh Thay cửa, Đồng bộ model). Thuần, có test.</summary>
    public static class DoorModelApplier
    {
        /// <summary>
        /// Đổi cửa theo model: loại, kiểu, chi tiết vẽ (+ id model); giữ tên cửa đã đánh số.
        /// <paramref name="keepSize"/> = true giữ B / H / bậu của cửa (thay "kiểu dáng" tại chỗ);
        /// false lấy kích thước model (lệnh tính lại tâm trước khi gọi để giữ khoảng cách nách gần — ResizeCenter).
        /// </summary>
        public static void Apply(WallOpening opening, DoorModel model, bool keepSize)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            opening.DoorTypeId = model.DoorTypeId;
            opening.Symbol = model.Symbol;
            opening.Style = model.StyleForOpening();
            if (opening.Name.Length == 0)
            {
                opening.Name = model.OpeningName;
            }

            if (!keepSize)
            {
                opening.Width = model.Width;
                opening.Height = model.Height;
                opening.SillHeight = model.SillHeight;
            }
        }

        /// <summary>Cửa đang dùng model này.</summary>
        public static bool Uses(WallOpening opening, string modelId) =>
            opening != null && !string.IsNullOrEmpty(modelId) && string.Equals(opening.Style.ModelId, modelId, StringComparison.Ordinal);

        /// <summary>Cửa "giống" cửa mẫu để thay hàng loạt: cùng model (nếu có), không thì cùng loại + kiểu + B × H.</summary>
        public static bool SameKind(WallOpening a, WallOpening b)
        {
            if (a is null || b is null)
            {
                return false;
            }

            if (a.Style.HasModel || b.Style.HasModel)
            {
                return string.Equals(a.Style.ModelId, b.Style.ModelId, StringComparison.Ordinal);
            }

            return a.DoorTypeId == b.DoorTypeId
                && a.Symbol == b.Symbol
                && Math.Abs(a.Width - b.Width) < 0.5
                && Math.Abs(a.Height - b.Height) < 0.5;
        }
    }
}
