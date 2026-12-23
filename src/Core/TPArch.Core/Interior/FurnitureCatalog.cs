using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Interior
{
    /// <summary>Phòng có sẵn của thư viện đồ (spec furniture-free-place câu 7) — cũng là NHÓM trên bảng thống kê.</summary>
    public static class FurnitureRooms
    {
        public const string Living = "Phòng khách";
        public const string Bedroom = "Phòng ngủ";
        public const string Kitchen = "Bếp + ăn";
        public const string Bath = "Vệ sinh";
        public const string Work = "Làm việc";
        public const string Decor = "Trang trí";

        /// <summary>File .dwg nằm ngay gốc thư viện (chưa vào thư mục phòng nào).</summary>
        public const string Unsorted = "Chưa xếp";

        /// <summary>Block có sẵn trong bản vẽ đang mở.</summary>
        public const string Drawing = "Trong bản vẽ";

        public static readonly IReadOnlyList<string> BuiltIn = new[] { Living, Bedroom, Kitchen, Bath, Work, Decor };
    }

    /// <summary>Một món trong danh mục đồ dựng sẵn: mã loại (<see cref="Kind"/>), mã đồ, tên, loại, phòng, cỡ mặc định (mm).</summary>
    public sealed class FurnitureDefinition
    {
        public FurnitureDefinition(string kind, string code, string name, string topic, string rooms, double width, double depth, double height,
            double elevation = 0, double clear = 0, double middle = 0)
        {
            Kind = kind;
            Code = code;
            Name = name;
            Topic = topic;
            Rooms = rooms.Split('|');
            Width = width;
            Depth = depth;
            Height = height;
            Elevation = elevation;
            Clear = clear;
            Middle = middle;
        }

        /// <summary>Khóa hình (không đổi — đồ đã đặt trong bản vẽ cũ trỏ tới khóa này).</summary>
        public string Kind { get; }

        /// <summary>Mã đồ hiện cho người dùng (G1, BC1, LV2…).</summary>
        public string Code { get; }

        public string Name { get; }

        /// <summary>Loại đồ = chủ đề trên mini panel (Bồn cầu, Lavabo…).</summary>
        public string Topic { get; }

        /// <summary>Phòng hiện món này, phòng chính đứng đầu.</summary>
        public IReadOnlyList<string> Rooms { get; }

        /// <summary>Nhóm trên bảng thống kê = phòng chính.</summary>
        public string Category => Rooms[0];

        /// <summary>Bề ngang (song song tường).</summary>
        public double Width { get; }

        /// <summary>Chiều sâu (vuông góc tường, từ tường ra).</summary>
        public double Depth { get; }

        /// <summary>Cao của món (mm).</summary>
        public double Height { get; }

        /// <summary>Đáy món cách sàn (mm).</summary>
        public double Elevation { get; }

        /// <summary>Vùng trống nên chừa phía trước để sử dụng (mm, 0 = không cần). Số AI đề xuất theo cỡ thông dụng, KHÔNG trích từ tiêu chuẩn.</summary>
        public double Clear { get; }

        /// <summary>Tim món cách tường bên (mm, 0 = không dùng) — bồn cầu 400.</summary>
        public double Middle { get; }
    }

    public static partial class FurnitureRules
    {
        /// <summary>Danh mục đồ dựng sẵn (thứ tự = thứ tự trong thư viện). KHÔNG đổi khóa đầu tiên của dòng đã phát hành.</summary>
        public static readonly IReadOnlyList<FurnitureDefinition> Catalog = new[]
        {
            new FurnitureDefinition("bed2", "G1", "Giường đôi", "Giường", "Phòng ngủ", 1600, 2000, 1100, clear: 600),
            new FurnitureDefinition("bed1", "G2", "Giường đơn", "Giường", "Phòng ngủ", 1200, 2000, 1100, clear: 600),
            new FurnitureDefinition("nightstand", "TD1", "Tab đầu giường", "Giường", "Phòng ngủ", 450, 400, 500),
            new FurnitureDefinition("wardrobe", "TA1", "Tủ áo", "Tủ, kệ", "Phòng ngủ", 1800, 600, 2400, clear: 800),
            new FurnitureDefinition("sofa3", "SF1", "Sofa 3 chỗ", "Sofa, bàn trà", "Phòng khách", 2100, 900, 850, clear: 450),
            new FurnitureDefinition("coffee", "BA1", "Bàn trà", "Sofa, bàn trà", "Phòng khách", 1000, 600, 420),
            new FurnitureDefinition("tv", "TV1", "Kệ TV", "Tủ, kệ", "Phòng khách|Phòng ngủ", 1800, 400, 450),
            new FurnitureDefinition("dining6", "BN1", "Bàn ăn 6 ghế", "Bàn ăn", "Bếp + ăn", 1600, 900, 750),
            new FurnitureDefinition("kitchen", "TB1", "Tủ bếp (chậu + bếp)", "Tủ bếp", "Bếp + ăn", 2400, 600, 860, clear: 900),
            new FurnitureDefinition("kitchenup", "TB2", "Tủ bếp trên", "Tủ bếp", "Bếp + ăn", 2400, 350, 700, 1500),
            new FurnitureDefinition("fridge", "TL1", "Tủ lạnh", "Tủ bếp", "Bếp + ăn", 700, 700, 1800, clear: 900),
            new FurnitureDefinition("desk", "BL1", "Bàn làm việc + ghế", "Bàn, ghế", "Làm việc|Phòng ngủ", 1200, 600, 750),
            new FurnitureDefinition("bookcase", "KS1", "Kệ sách", "Tủ, kệ", "Làm việc|Phòng khách", 900, 300, 2100, clear: 600),
            new FurnitureDefinition("toilet", "BC1", "Bồn cầu", "Bồn cầu", "Vệ sinh", 400, 700, 750, clear: 600, middle: 400),
            new FurnitureDefinition("toilet2", "BC2", "Bồn cầu 2 khối", "Bồn cầu", "Vệ sinh", 400, 730, 780, clear: 600, middle: 400),
            new FurnitureDefinition("toiletwall", "BC3", "Bồn cầu treo tường", "Bồn cầu", "Vệ sinh", 360, 540, 360, 60, 600, 400),
            new FurnitureDefinition("squat", "BC4", "Bồn cầu xổm", "Bồn cầu", "Vệ sinh", 430, 560, 200, clear: 600, middle: 400),
            new FurnitureDefinition("urinal", "TN1", "Bồn tiểu nam", "Bồn cầu", "Vệ sinh", 340, 320, 700, 450, 600, 400),
            new FurnitureDefinition("basin", "LV1", "Lavabo", "Lavabo", "Vệ sinh", 500, 450, 180, 670, 600),
            new FurnitureDefinition("basintop", "LV2", "Lavabo đặt bàn", "Lavabo", "Vệ sinh", 1000, 500, 900, clear: 600),
            new FurnitureDefinition("vanity", "LV3", "Tủ lavabo", "Lavabo", "Vệ sinh", 800, 500, 850, clear: 600),
            new FurnitureDefinition("vanity2", "LV4", "Tủ lavabo đôi", "Lavabo", "Vệ sinh", 1400, 500, 850, clear: 600),
            new FurnitureDefinition("shower", "KT1", "Khu tắm đứng", "Tắm", "Vệ sinh", 900, 900, 2000, clear: 600),
            new FurnitureDefinition("showerrect", "KT2", "Cabin tắm chữ nhật", "Tắm", "Vệ sinh", 1200, 800, 2000, clear: 600),
            new FurnitureDefinition("glass", "VK1", "Vách kính tắm", "Tắm", "Vệ sinh", 900, 30, 2000),
            new FurnitureDefinition("showerset", "SC1", "Sen cây", "Tắm", "Vệ sinh", 300, 420, 1500, 700, 800),
            new FurnitureDefinition("tub", "BT1", "Bồn tắm", "Tắm", "Vệ sinh", 1700, 750, 560, clear: 600),
            new FurnitureDefinition("tubcorner", "BT2", "Bồn tắm góc", "Tắm", "Vệ sinh", 1400, 1400, 560, clear: 600),
            new FurnitureDefinition("mirror", "GU1", "Gương", "Gương, phụ kiện", "Vệ sinh", 700, 40, 900, 1050),
            new FurnitureDefinition("mirrorbox", "GU2", "Tủ gương", "Gương, phụ kiện", "Vệ sinh", 700, 150, 700, 1200),
            new FurnitureDefinition("paper", "MG1", "Móc giấy", "Gương, phụ kiện", "Vệ sinh", 160, 90, 130, 700),
            new FurnitureDefinition("towel", "KK1", "Giá khăn", "Gương, phụ kiện", "Vệ sinh", 600, 110, 60, 1250),
            new FurnitureDefinition("ledge", "KE1", "Kệ treo", "Gương, phụ kiện", "Vệ sinh", 600, 150, 30, 1100),
            new FurnitureDefinition("bidet", "VX1", "Vòi xịt", "Gương, phụ kiện", "Vệ sinh", 80, 60, 220, 550),
            new FurnitureDefinition("drain", "PT1", "Phễu thu sàn", "Gương, phụ kiện", "Vệ sinh", 120, 120, 10),
            new FurnitureDefinition("heater", "NN1", "Máy nước nóng", "Gương, phụ kiện", "Vệ sinh", 450, 300, 450, 1950),
            new FurnitureDefinition("washer", "GI1", "Máy giặt", "Máy giặt, sấy", "Vệ sinh|Bếp + ăn", 600, 600, 850, clear: 700),
            new FurnitureDefinition("dryer", "MS1", "Máy sấy", "Máy giặt, sấy", "Vệ sinh|Bếp + ăn", 600, 600, 850, clear: 700),
            new FurnitureDefinition("stall", "VN1", "Vách ngăn vệ sinh", "Vách ngăn", "Vệ sinh", 900, 1500, 1850, 150),
            new FurnitureDefinition("plant", "CX1", "Cây xanh", "Cây", "Trang trí|Phòng khách", 600, 600, 1300),
        };

        public static FurnitureDefinition? Find(string? kind) =>
            Catalog.FirstOrDefault(d => string.Equals(d.Kind, kind, StringComparison.Ordinal));

        /// <summary>Điền mã, cao, cách sàn, vùng trống, tim tường theo danh mục (đồ dựng sẵn đọc từ bản cũ / nhận từ block). Không có trong danh mục → giữ nguyên.</summary>
        public static void FillFromCatalog(Furniture item)
        {
            if (item != null && item.Source == FurnitureSource.Builtin && Find(item.Key) is FurnitureDefinition d)
            {
                item.Code = d.Code;
                item.Height = d.Height;
                item.Elevation = d.Elevation;
                item.Clear = d.Clear;
                item.Middle = d.Middle;
            }
        }
    }
}
