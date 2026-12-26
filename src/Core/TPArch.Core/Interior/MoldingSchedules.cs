using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Sheets;

namespace TPArch.Core.Interior
{
    /// <summary>Một dòng bảng thống kê chỉ trần: cùng mã + cỡ + mã NCC + đơn giá gộp một dòng.</summary>
    public sealed class MoldingScheduleRow
    {
        /// <summary>Khóa dòng trên bảng (<see cref="TableKeys"/>): mã chỉ + cỡ, nhà cung cấp, giá; đổi mấy thứ sau vẫn là dòng của mã ấy.</summary>
        public string Key => TableKeys.Row("code:" + Code, Size, SupplierCode, UnitPrice);

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public string Material { get; set; } = string.Empty;

        public string SupplierCode { get; set; } = string.Empty;

        public string Size { get; set; } = string.Empty;

        /// <summary>Tổng dài (mm).</summary>
        public double Length { get; set; }

        /// <summary>Đơn giá (đ/m, 0 = chưa có).</summary>
        public double UnitPrice { get; set; }

        /// <summary>Thành tiền (đ) = dài (m) × đơn giá.</summary>
        public double Amount => UnitPrice > 0 ? Math.Round(Length / 1000 * UnitPrice) : 0;

        public List<string> Rooms { get; } = new List<string>();
    }

    /// <summary>Bảng thống kê chỉ trần (CT4, spec interior/ceiling-molding.md) — AutoCAD Table mang "tpa.moldingschedule".</summary>
    [DataContract]
    public sealed class MoldingSchedule
    {
        public MoldingSchedule()
        {
            SetDefaults();
        }

        [DataMember(Name = "scale", Order = 1)]
        public double Scale { get; set; }

        /// <summary>Bảng của chỗ nào: rỗng = chỉ trần, <see cref="MoldingPlaces.Floor"/> = bảng len (spec skirting.md câu 6).</summary>
        [DataMember(Name = "place", Order = 2, EmitDefaultValue = false)]
        public string Place { get; set; } = null!;

        public bool IsFloor => MoldingPlaces.IsFloor(Place);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Scale = 100;
            Place = MoldingPlaces.Ceiling;
        }
    }

    public static class MoldingScheduleStorage
    {
        public const string DataType = "tpa.moldingschedule";

        public static readonly EnvelopeSerializer<MoldingSchedule> Serializer = new EnvelopeSerializer<MoldingSchedule>(DataType, 1);

        public static bool IsSchedule(DataEnvelope? envelope) => envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>
    /// Thống kê chỉ trần (CT4): chiều dài mỗi chỉ đo theo MẶT TƯỜNG (lưng chỉ — cạnh dài nhất của thanh, đúng lượng cần mua; góc trong / ngoài tính tới đỉnh góc); chỉ biên
    /// dạng vẽ trên mặt cắt không tính (chỉ là hình). Thành tiền = dài (m) × đơn giá của chỉ (gõ thẳng vào bảng, hoặc ô ▸ Nâng cao ở bảng nhỏ của chỉ).
    /// </summary>
    public static class MoldingScheduleRules
    {
        public static readonly IReadOnlyList<string> Heads = new[] { "STT", "MÃ", "TÊN", "MÃ NCC", "CAO×RỘNG", "PHÒNG", "DÀI (m)", "ĐƠN GIÁ (đ/m)", "THÀNH TIỀN (đ)" };

        public static readonly IReadOnlyList<double> Widths = new[] { 10.0, 14, 32, 22, 22, 30, 16, 26, 30 };

        /// <summary>Bảng len: cột cỡ là cao × dày.</summary>
        public static readonly IReadOnlyList<string> FloorHeads = new[] { "STT", "MÃ", "TÊN", "MÃ NCC", "CAO×DÀY", "PHÒNG", "DÀI (m)", "ĐƠN GIÁ (đ/m)", "THÀNH TIỀN (đ)" };

        private const int SupplierColumn = 3;

        private const int PriceColumn = 7;

        /// <summary>Dòng của một chỉ trên bảng (chưa có dài, phòng).</summary>
        private static MoldingScheduleRow RowOf(CeilingMolding molding) => new MoldingScheduleRow
        {
            Code = molding.Profile.Code ?? string.Empty,
            Name = molding.Profile.Name ?? string.Empty,
            Material = molding.Profile.Material ?? string.Empty,
            SupplierCode = (molding.SupplierCode ?? string.Empty).Trim(),
            Size = $"{Mm(molding.Height)}×{Mm(molding.Width)}",
            UnitPrice = Math.Max(0, molding.UnitPrice),
        };

        /// <summary>Ô gõ thẳng vào bảng mà chỉ nhận được: mã NCC, đơn giá (một số không âm; để trống = chưa có giá).</summary>
        public static bool CanTake(TableCellEdit edit) => edit.ColumnKey == TableObjects.ColumnKey(Heads[SupplierColumn], SupplierColumn)
            || (IsPrice(edit) && TableTotals.TryRead(edit.After, true, out decimal price, out _) && price >= 0);

        private static bool IsPrice(TableCellEdit edit) => edit.ColumnKey == TableObjects.ColumnKey(Heads[PriceColumn], PriceColumn);

        /// <summary>Chỉ này nằm ở dòng vừa sửa. Sửa đọc từ file đối tác không có khóa dòng: so chữ cả dòng (trừ số thứ tự, phòng, dài, tiền).</summary>
        public static bool IsOn(CeilingMolding molding, TableCellEdit edit)
        {
            MoldingScheduleRow row = RowOf(molding);
            IReadOnlyList<string> texts = Texts(row, 0);
            return edit.RowKey.Length > 0
                ? edit.RowKey == row.Key
                : new[] { 1, 2, SupplierColumn, PriceColumn }.All(c => edit.Value(TableObjects.ColumnKey(Heads[c], c)) == texts[c])
                    && edit.Value(TableObjects.ColumnKey(molding.IsFloor ? FloorHeads[4] : Heads[4], 4)) == texts[4];
        }

        /// <summary>Ghi ô vừa gõ vào chỉ (<see cref="CanTake"/>, <see cref="IsOn"/>).</summary>
        public static void Put(CeilingMolding molding, TableCellEdit edit)
        {
            if (!IsPrice(edit))
            {
                molding.SupplierCode = edit.After.Trim();
            }
            else if (TableTotals.TryRead(edit.After, true, out decimal price, out _))
            {
                molding.UnitPrice = (double)price;
            }
        }

        /// <summary>Dài một chỉ mặt bằng (mm) theo mặt tường suy từ mép; len: polyline mang dữ liệu = mặt tường, đã dừng ở cửa đi.</summary>
        public static double PieceLength(CeilingMolding molding, IReadOnlyList<Vector2> edge, bool closed)
        {
            if (molding is null || edge is null || edge.Count < 2)
            {
                return 0;
            }

            List<Vector2> wall = molding.IsFloor ? edge.ToList() : MoldingRules.WallPath(edge, closed, molding.WallLeft, molding.Width, molding.Ends);
            return MoldingRules.Length(wall, closed);
        }

        /// <summary>Gộp dòng (chỉ của <paramref name="place"/> — bảng chỉ trần không lẫn len): chỉ mặt bằng cùng mã + cỡ + mã NCC + đơn giá; cột Phòng = các phòng (số / tên) có chỉ đó.</summary>
        public static List<MoldingScheduleRow> Rows(IEnumerable<(CeilingMolding Molding, double Length, string Room)> items, string? place = null)
        {
            var rows = new Dictionary<string, MoldingScheduleRow>(StringComparer.Ordinal);
            foreach ((CeilingMolding molding, double length, string room) in items ?? Enumerable.Empty<(CeilingMolding, double, string)>())
            {
                if (molding is null || !molding.IsPlan || length <= 0 || molding.IsFloor != MoldingPlaces.IsFloor(place))
                {
                    continue;
                }

                MoldingScheduleRow own = RowOf(molding);
                if (!rows.TryGetValue(own.Key, out MoldingScheduleRow? row))
                {
                    row = own;
                    rows[own.Key] = row;
                }

                row.Length += length;
                if (!string.IsNullOrWhiteSpace(room) && !row.Rooms.Contains(room))
                {
                    row.Rooms.Add(room);
                }
            }

            return rows.Values.OrderBy(r => r.Code, StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Size, StringComparer.Ordinal).ThenBy(r => r.UnitPrice).ToList();
        }

        public static TableSpec Table(IReadOnlyList<MoldingScheduleRow> rows, MoldingSchedule schedule)
        {
            rows ??= Array.Empty<MoldingScheduleRow>();
            List<IReadOnlyList<string>> body = rows.Select(Texts).ToList();
            double total = rows.Sum(r => r.Amount);
            string[] totals =
            {
                string.Empty, string.Empty, "TỔNG", string.Empty, string.Empty, string.Empty, Meters(rows.Sum(r => r.Length)), string.Empty, total > 0 ? Money(total) : string.Empty,
            };
            bool floor = schedule?.IsFloor == true;
            return new TableSpec(floor ? "THỐNG KÊ LEN CHÂN TƯỜNG" : "THỐNG KÊ CHỈ TRẦN", floor ? FloorHeads : Heads, Widths, body, schedule?.Scale ?? 100, new[] { 1, 2, 3, 5 }, totals,
                rows.Select(r => r.Key).ToList(), gone => Table(rows.Where(r => !gone.Contains(r.Key)).ToList(), schedule!), new[] { 6, 8 });
        }

        private static IReadOnlyList<string> Texts(MoldingScheduleRow r, int index) => new[]
        {
            (index + 1).ToString(CultureInfo.InvariantCulture), r.Code, string.IsNullOrWhiteSpace(r.Material) ? r.Name : $"{r.Name} · {r.Material}", r.SupplierCode, r.Size,
            string.Join(", ", r.Rooms), Meters(r.Length), r.UnitPrice > 0 ? Money(r.UnitPrice) : string.Empty, r.Amount > 0 ? Money(r.Amount) : string.Empty,
        };

        /// <summary>Mét, 2 số lẻ (như bảng tường / cấu kiện).</summary>
        public static string Meters(double mm) => (mm / 1000).ToString("0.00", CultureInfo.InvariantCulture);

        /// <summary>Tiền đồng, cách nhóm nghìn: 1 234 000 (không lẫn với dấu chấm thập phân của cột dài).</summary>
        public static string Money(double value) => Math.Round(value).ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ');

        private static string Mm(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
