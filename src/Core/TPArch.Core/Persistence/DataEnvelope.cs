namespace TPArch.Core.Persistence
{
    /// <summary>
    /// "Phong bì" dữ liệu lưu trong bản vẽ (XRecord). Mỗi đối tượng TP-Arch có đúng một phong bì.
    ///  - <see cref="Type"/>: loại đối tượng, vd. "tpa.wall", "tpa.opening".
    ///  - <see cref="SchemaVersion"/>: phiên bản cấu trúc JSON; tăng khi đổi schema và viết migration (ADR-0002).
    ///  - <see cref="Payload"/>: JSON của đối tượng.
    /// </summary>
    public sealed class DataEnvelope
    {
        public DataEnvelope(string type, int schemaVersion, string payload)
        {
            Type = type;
            SchemaVersion = schemaVersion;
            Payload = payload;
        }

        public string Type { get; }

        public int SchemaVersion { get; }

        public string Payload { get; }
    }
}
