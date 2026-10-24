using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>Serializer của tường — khai báo ở MỘT chỗ (rule data-schema).</summary>
    public static class WallStorage
    {
        public const string DataType = "tpa.wall";

        public const int CurrentVersion = 1;

        public static readonly EnvelopeSerializer<Wall> Serializer = new EnvelopeSerializer<Wall>(DataType, CurrentVersion);

        public static Wall Clone(Wall wall) => JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));

        /// <summary>Phong bì có phải dữ liệu tường không (để lọc đối tượng khi chọn).</summary>
        public static bool IsWall(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, System.StringComparison.Ordinal);
    }
}
