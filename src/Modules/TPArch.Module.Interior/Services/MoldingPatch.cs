using TPArch.Core.Interior;
using TPArch.UI.State;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Một thay đổi từ mini panel chỉ trần (ô null = giữ).</summary>
    public sealed class MoldingPatch
    {
        public MoldingProfile? Profile { get; set; }

        public double? Width { get; set; }

        public double? Height { get; set; }

        public double? Elevation { get; set; }

        public bool? SquareEnds { get; set; }

        public bool? OutlineOnly { get; set; }

        public bool? FreeRatio { get; set; }

        public string? SupplierCode { get; set; }

        public double? UnitPrice { get; set; }

        /// <summary>Gạt "Tự do": bỏ gắn phòng (giữ cos).</summary>
        public bool Unbind { get; set; }

        /// <summary>Chỉ nhiều điểm: kiểu đầu A / B (<see cref="MoldingEnds"/>).</summary>
        public int? EndA { get; set; }

        public int? EndB { get; set; }

        public bool Flip { get; set; }

        public bool Delete { get; set; }

        /// <summary>Áp vào dữ liệu chỉ (không đụng hình — bộ ghi đặt lại hình theo dữ liệu mới).</summary>
        public void ApplyTo(CeilingMolding molding)
        {
            if (Profile != null)
            {
                molding.Profile = Profile.Clone();
                molding.Width = Profile.Width;
                molding.Height = Profile.Height;
                molding.SupplierCode = Profile.SupplierCode;
                molding.UnitPrice = Profile.UnitPrice;
            }

            if (FreeRatio is bool free)
            {
                molding.FreeRatio = free;
            }

            if (Width.HasValue || Height.HasValue)
            {
                (double w, double h) = MoldingRules.Resize(molding.Width, molding.Height, Width, Height, !molding.FreeRatio);
                molding.Width = w;
                molding.Height = h;
            }

            if (Elevation is double elevation)
            {
                molding.Elevation = elevation;
            }

            if (SquareEnds is bool square)
            {
                molding.SquareEnds = square;
            }

            if (OutlineOnly is bool outline)
            {
                molding.OutlineOnly = outline;
            }

            if (SupplierCode != null)
            {
                molding.SupplierCode = SupplierCode.Trim();
            }

            if (UnitPrice is double price)
            {
                molding.UnitPrice = price < 0 ? 0 : price;
            }

            if (molding.Run != null && (EndA.HasValue || EndB.HasValue))
            {
                molding.Run = molding.Run.Clone();
                if (EndA is int a)
                {
                    molding.Run.EndA = MoldingEnds.Normalize(a);
                }

                if (EndB is int b)
                {
                    molding.Run.EndB = MoldingEnds.Normalize(b);
                }
            }

            if (Unbind)
            {
                molding.RoomId = string.Empty;
                molding.RoomName = string.Empty;
            }
        }
    }

    /// <summary>Thiết lập vẽ chỉ trần nhớ trên máy (AGENTS mục 22): biên dạng, cỡ, cos, đầu chỉ, nét mặt bằng, phía tường.</summary>
    internal static class MoldingDrawState
    {
        private const string Prefix = "interior.molding.";

        public static string Code
        {
            get => ToolState.GetString(Prefix + "code", "CT1");
            set => ToolState.SetString(Prefix + "code", value);
        }

        public static string Recent
        {
            get => ToolState.GetString(Prefix + "recent", string.Empty);
            set => ToolState.SetString(Prefix + "recent", value);
        }

        public static bool WallLeft
        {
            get => ToolState.GetFlag(Prefix + "wallLeft", true);
            set => ToolState.SetFlag(Prefix + "wallLeft", value);
        }

        /// <summary>Bộ thư viện đang xem (khối Thư viện của mini panel); "Của tôi" lưu là "~".</summary>
        public static string LibrarySet
        {
            get
            {
                string value = ToolState.GetString(Prefix + "librarySet", MoldingLibraryRules.AllSets);
                return value == "~" ? string.Empty : value;
            }

            set => ToolState.SetString(Prefix + "librarySet", string.IsNullOrEmpty(value) ? "~" : value);
        }

        /// <summary>Mã biên dạng ★ hay dùng (mẫu tool cũng đánh dấu được).</summary>
        public static System.Collections.Generic.List<string> Favorites
        {
            get => new System.Collections.Generic.List<string>(ToolState.GetString(Prefix + "favorites", string.Empty)
                .Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries));
            set => ToolState.SetString(Prefix + "favorites", string.Join(";", value ?? new System.Collections.Generic.List<string>()));
        }

        public const string ModePlan = "plan";
        public const string ModeLines = "lines";
        public const string ModeRoom = "room";
        public const string ModeSection = "section";

        /// <summary>
        /// Cách vẽ lần trước (bấm điểm mặt bằng / N Từ nét / P Phòng / C Mặt cắt) — gọi lại lệnh vào thẳng cách đó (người dùng 21/12: "đang vẽ chỉ mặt cắt thì khi bấm lệnh lại vẫn
        /// nhớ là đang vẽ ở chế độ mặt cắt"; AGENTS mục 22).
        /// </summary>
        public static string Mode
        {
            get
            {
                string value = ToolState.GetString(Prefix + "mode", ModePlan);
                return value == ModeLines || value == ModeRoom || value == ModeSection ? value : ModePlan;
            }

            set => ToolState.SetString(Prefix + "mode", value);
        }

        /// <summary>Đầu cuối của chỉ nhiều điểm trên mặt cắt (phím C: cắt / thấy / cụt) lần trước.</summary>
        public static int RunEnd
        {
            get => MoldingEnds.Normalize((int)ToolState.GetNumber(Prefix + "runEnd", MoldingEnds.Cut));
            set => ToolState.SetNumber(Prefix + "runEnd", MoldingEnds.Normalize(value));
        }

        public static bool SectionFlip
        {
            get => ToolState.GetFlag(Prefix + "sectionFlip", false);
            set => ToolState.SetFlag(Prefix + "sectionFlip", value);
        }

        /// <summary>Chỉ mẫu cho lần vẽ tới (biên dạng theo thư viện, số lần trước).</summary>
        public static CeilingMolding Template(System.Collections.Generic.IReadOnlyList<MoldingProfile> library)
        {
            MoldingProfile profile = Find(library, Code) ?? MoldingProfiles.BuiltIn[0];
            CeilingMolding molding = CeilingMolding.Create(profile, MoldingKinds.Plan);
            molding.Width = ToolState.GetNumber(Prefix + "width", profile.Width);
            molding.Height = ToolState.GetNumber(Prefix + "height", profile.Height);
            if (molding.Width < MoldingRules.MinSize || molding.Height < MoldingRules.MinSize)
            {
                molding.Width = profile.Width;
                molding.Height = profile.Height;
            }

            molding.Elevation = ToolState.GetNumber(Prefix + "cos", MoldingRules.DefaultElevation);
            molding.SquareEnds = ToolState.GetFlag(Prefix + "square", false);
            molding.OutlineOnly = ToolState.GetFlag(Prefix + "outline", false);
            molding.FreeRatio = ToolState.GetFlag(Prefix + "freeRatio", false);
            molding.WallLeft = WallLeft;
            return molding;
        }

        public static void Save(CeilingMolding molding)
        {
            Code = molding.Profile.Code;
            ToolState.SetNumber(Prefix + "width", molding.Width);
            ToolState.SetNumber(Prefix + "height", molding.Height);
            ToolState.SetNumber(Prefix + "cos", molding.Elevation);
            ToolState.SetFlag(Prefix + "square", molding.SquareEnds);
            ToolState.SetFlag(Prefix + "outline", molding.OutlineOnly);
            ToolState.SetFlag(Prefix + "freeRatio", molding.FreeRatio);
        }

        public static MoldingProfile? Find(System.Collections.Generic.IReadOnlyList<MoldingProfile> library, string code)
        {
            foreach (MoldingProfile p in library)
            {
                if (string.Equals(p.Code, code, System.StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }

            return null;
        }
    }
}
