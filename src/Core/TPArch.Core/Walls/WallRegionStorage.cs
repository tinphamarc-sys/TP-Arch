using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>Một vòng vùng gộp lúc tool vẽ: đỉnh (x, y xen kẽ) + nguồn từng cạnh — để đọc lại sửa của đối tác (W4).</summary>
    [DataContract]
    public sealed class WallRegionLoopData
    {
        [DataMember(Name = "xy", Order = 1)]
        public List<double> Coordinates { get; set; } = new List<double>();

        [DataMember(Name = "sources", Order = 2)]
        public List<string> Sources { get; set; } = new List<string>();

        [DataMember(Name = "hole", Order = 3)]
        public bool IsHole { get; set; }

        /// <summary>Nét hở (<see cref="WallRegionLoop.Open"/>). Thêm trường có mặc định → không tăng version.</summary>
        [DataMember(Name = "open", Order = 4, EmitDefaultValue = false)]
        public bool Open { get; set; }

        public static WallRegionLoopData From(WallRegionLoop loop) => new WallRegionLoopData
        {
            Coordinates = loop.Points.SelectMany(p => new[] { p.X, p.Y }).ToList(),
            Sources = loop.Sources.ToList(),
            IsHole = loop.IsHole,
            Open = loop.Open,
        };

        public WallRegionLoop ToLoop()
        {
            var points = new List<Vector2>();
            for (int i = 0; i + 1 < (Coordinates?.Count ?? 0); i += 2)
            {
                points.Add(new Vector2(Coordinates![i], Coordinates[i + 1]));
            }

            return new WallRegionLoop(points, (Sources ?? new List<string>()).ToList(), IsHole, Open);
        }
    }

    /// <summary>Dữ liệu trên polyline biên ngoài của vùng gộp (ADR-0021): khóa nhóm, tầng, mã tường, các vòng lúc vẽ.</summary>
    [DataContract]
    public sealed class WallRegionData
    {
        [DataMember(Name = "key", Order = 1)]
        public string Key { get; set; } = string.Empty;

        [DataMember(Name = "level", Order = 2)]
        public string LevelId { get; set; } = string.Empty;

        [DataMember(Name = "walls", Order = 3)]
        public List<string> WallIds { get; set; } = new List<string>();

        /// <summary>Vòng đầu = biên ngoài.</summary>
        [DataMember(Name = "loops", Order = 4)]
        public List<WallRegionLoopData> Loops { get; set; } = new List<WallRegionLoopData>();

        public static WallRegionData From(WallRegion region, string levelId) => new WallRegionData
        {
            Key = region.Key,
            LevelId = levelId ?? string.Empty,
            WallIds = region.WallIds.ToList(),
            Loops = region.Loops.Select(WallRegionLoopData.From).ToList(),
        };
    }

    /// <summary>Serializer vùng gộp — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class WallRegionStorage
    {
        public const string DataType = "tpa.wallregion";

        public const int CurrentVersion = 1;

        public static readonly EnvelopeSerializer<WallRegionData> Serializer = new EnvelopeSerializer<WallRegionData>(DataType, CurrentVersion);

        public static bool IsRegion(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, System.StringComparison.Ordinal);
    }
}
