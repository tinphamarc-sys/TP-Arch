using System.Collections.Generic;
using System.Runtime.Serialization;

namespace TPArch.Core.Settings
{
    /// <summary>Quy tắc đặt tên do người dùng thiết lập. Spec: docs/specs/settings/naming-rules.md</summary>
    [DataContract]
    public sealed class NamingSettings
    {
        public NamingSettings()
        {
            Rules = new List<NamingRule>();
        }

        [DataMember(Name = "rules", Order = 1)]
        public List<NamingRule> Rules { get; set; }

        /// <summary>Mẫu tên block nhóm (ADR-0022): {DA} mã dự án, {VITRI} vị trí (MBT1, MCA-P1…), {NHOM} TUONG / TRUC / VATDUNG. Trống = mặc định.</summary>
        [DataMember(Name = "groupBlock", Order = 2)]
        public string GroupBlock { get; set; } = TPArch.Core.Project.GroupBlockNames.DefaultPattern;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            Rules = new List<NamingRule>();
            GroupBlock = TPArch.Core.Project.GroupBlockNames.DefaultPattern;
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Rules ??= new List<NamingRule>();
            Rules.RemoveAll(r => r is null);
            if (string.IsNullOrWhiteSpace(GroupBlock))
            {
                GroupBlock = TPArch.Core.Project.GroupBlockNames.DefaultPattern;
            }
        }
    }

    [DataContract]
    public sealed class NamingRule
    {
        public NamingRule()
        {
            SetDefaults();
        }

        /// <summary><see cref="NamingObjectTypes"/>: wall, opening, component.</summary>
        [DataMember(Name = "objectType", Order = 1)]
        public string ObjectType { get; set; } = null!;

        /// <summary>Tiền tố: "T"; "{doorTypeCode}-" = ký hiệu loại cửa + "-".</summary>
        [DataMember(Name = "prefix", Order = 2)]
        public string Prefix { get; set; } = null!;

        [DataMember(Name = "startNumber", Order = 3)]
        public int StartNumber { get; set; }

        /// <summary><see cref="NamingGrouping"/>.</summary>
        [DataMember(Name = "grouping", Order = 4)]
        public string Grouping { get; set; } = null!;

        /// <summary><see cref="NamingOrder"/>.</summary>
        [DataMember(Name = "order", Order = 5)]
        public string Order { get; set; } = null!;

        /// <summary>"{name}" hoặc "{name}.{n}" (T4.1, T4.2).</summary>
        [DataMember(Name = "instanceFormat", Order = 6)]
        public string InstanceFormat { get; set; } = null!;

        [DataMember(Name = "keepLockedNames", Order = 7)]
        public bool KeepLockedNames { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            ObjectType ??= NamingObjectTypes.Wall;
            Prefix ??= string.Empty;
            Grouping ??= NamingGrouping.SameSize;
            Order ??= NamingOrder.LeftRightTopBottom;
            InstanceFormat ??= "{name}";
        }

        private void SetDefaults()
        {
            ObjectType = NamingObjectTypes.Wall;
            Prefix = "T";
            StartNumber = 1;
            Grouping = NamingGrouping.SameSize;
            Order = NamingOrder.LeftRightTopBottom;
            InstanceFormat = "{name}.{n}";
            KeepLockedNames = true;
        }
    }

    public static class NamingObjectTypes
    {
        public const string Wall = "wall";
        public const string Opening = "opening";
        public const string Component = "component";
    }

    public static class NamingGrouping
    {
        /// <summary>Cùng dài × dày × cao → chung một tên.</summary>
        public const string SameSize = "same-size";

        /// <summary>Mỗi đối tượng một tên.</summary>
        public const string EachUnique = "each-unique";

        public static readonly IReadOnlyList<string> All = new[] { SameSize, EachUnique };
    }

    public static class NamingOrder
    {
        public const string LeftRightTopBottom = "position-left-right-top-bottom";
        public const string TopBottomLeftRight = "position-top-bottom-left-right";
        public const string Size = "size";
        public const string SelectionOrder = "selection-order";

        public static readonly IReadOnlyList<string> All = new[] { LeftRightTopBottom, TopBottomLeftRight, Size, SelectionOrder };
    }
}
