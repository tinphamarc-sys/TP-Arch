using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interior;
using TPArch.Core.Palette;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.UI.State;

namespace TPArch.Module.Interior.Services
{
    /// <summary>Một thay đổi từ mini panel chỉ trần / len (ô null = giữ).</summary>
    public sealed class MoldingPatch
    {
        public MoldingProfile? Profile { get; set; }

        public double? Width { get; set; }

        public double? Height { get; set; }

        public double? Elevation { get; set; }

        public bool? SquareEnds { get; set; }

        public bool? OutlineOnly { get; set; }

        public bool? FreeRatio { get; set; }

        /// <summary>Len: gạt [Cắt cửa | Liền] (true = Liền). Trên len đang chọn: Cắt cửa → cắt lại ở cửa đi, Liền → nối các khúc qua cửa (lệnh sửa).</summary>
        public bool? Continuous { get; set; }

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
                molding.Ends = square; // cả hai đầu, kể cả đầu người dùng đã cắt tay
            }

            if (OutlineOnly is bool outline)
            {
                molding.OutlineOnly = outline;
            }

            if (Continuous is bool continuous)
            {
                molding.Continuous = continuous;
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
                molding.AwaitRoom = false;
            }
        }
    }

    /// <summary>
    /// Thiết lập vẽ nhớ trên máy (AGENTS mục 22) — MỘT bộ cho mỗi chỗ: chỉ trần (<c>interior.molding.*</c>) và len chân tường (<c>interior.skirting.*</c>, spec skirting.md):
    /// biên dạng, cỡ, cos, đầu chỉ, nét mặt bằng, phía tường, cách vẽ lần trước, [Tự do | Phòng], [Cắt cửa | Liền].
    /// </summary>
    internal sealed class MoldingDrawState
    {
        public const string ModePlan = "plan";
        public const string ModeLines = "lines";
        public const string ModeRoom = "room";
        public const string ModeSection = "section";
        public const string ModeElevation = "elevation";

        public static readonly MoldingDrawState Ceiling = new MoldingDrawState("interior.molding.", MoldingPlaces.Ceiling);

        public static readonly MoldingDrawState Floor = new MoldingDrawState("interior.skirting.", MoldingPlaces.Floor);

        private readonly string _prefix;

        private MoldingDrawState(string prefix, string place)
        {
            _prefix = prefix;
            Place = place;
        }

        public static MoldingDrawState For(string? place) => MoldingPlaces.IsFloor(place) ? Floor : Ceiling;

        /// <summary><see cref="MoldingPlaces"/>.</summary>
        public string Place { get; }

        public bool IsFloor => MoldingPlaces.IsFloor(Place);

        public string Code
        {
            get => ToolState.GetString(_prefix + "code", MoldingPlaces.BuiltIn(Place)[0].Code);
            set => ToolState.SetString(_prefix + "code", value);
        }

        public string Recent
        {
            get => ToolState.GetString(_prefix + "recent", string.Empty);
            set => ToolState.SetString(_prefix + "recent", value);
        }

        public bool WallLeft
        {
            get => ToolState.GetFlag(_prefix + "wallLeft", true);
            set => ToolState.SetFlag(_prefix + "wallLeft", value);
        }

        /// <summary>Bộ thư viện đang xem (khối Thư viện của mini panel); "Của tôi" lưu là "~".</summary>
        public string LibrarySet
        {
            get
            {
                string value = ToolState.GetString(_prefix + "librarySet", MoldingLibraryRules.AllSets);
                return value == "~" ? string.Empty : value;
            }

            set => ToolState.SetString(_prefix + "librarySet", string.IsNullOrEmpty(value) ? "~" : value);
        }

        /// <summary>Mã biên dạng ★ hay dùng (mẫu tool cũng đánh dấu được).</summary>
        public List<string> Favorites
        {
            get => new List<string>(ToolState.GetString(_prefix + "favorites", string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            set => ToolState.SetString(_prefix + "favorites", string.Join(";", value ?? new List<string>()));
        }

        /// <summary>
        /// Cách vẽ mặt bằng lần trước (bấm điểm / N Từ nét / P Phòng) — gọi lại lệnh vào thẳng cách đó (người dùng 21/12, AGENTS mục 22). Mặt cắt / mặt đứng theo nút gạt chung
        /// Bằng · Cắt · Đứng (<see cref="DrawViewState"/>, spec ui/draw-any-view.md).
        /// </summary>
        public string Mode
        {
            get
            {
                string value = ToolState.GetString(_prefix + "mode", ModePlan);
                return value == ModeLines || value == ModeRoom ? value : ModePlan;
            }

            set => ToolState.SetString(_prefix + "mode", value);
        }

        /// <summary>Cách vẽ khi vào lệnh: theo hình đang chọn trên tab.</summary>
        public string StartMode => DrawViewState.Current == DrawViews.Section ? ModeSection : DrawViewState.Current == DrawViews.Elevation ? ModeElevation : Mode;

        /// <summary>Vẽ trên mặt cắt / mặt đứng.</summary>
        public static bool IsUpright(string mode) => mode == ModeSection || mode == ModeElevation;

        /// <summary>Đổi cách vẽ trong lệnh: nút gạt trên tab và lần vẽ sau theo cùng.</summary>
        public void Remember(string mode)
        {
            DrawViewState.Current = mode == ModeSection ? DrawViews.Section : mode == ModeElevation ? DrawViews.Elevation : DrawViews.Plan;
            if (!IsUpright(mode))
            {
                Mode = mode;
            }
        }

        /// <summary>Đầu trái, đầu phải của dải trên mặt cắt / mặt đứng lần trước (cắt / thấy / cụt), mỗi hình nhớ riêng.</summary>
        public (int Left, int Right) Ends(string mode) => (End(mode, "runStart"), End(mode, "runEnd"));

        public void SaveEnds(string mode, int left, int right)
        {
            ToolState.SetNumber(EndKey(mode, "runStart"), MoldingEnds.Normalize(left));
            ToolState.SetNumber(EndKey(mode, "runEnd"), MoldingEnds.Normalize(right));
        }

        private int End(string mode, string name) => MoldingEnds.Normalize((int)ToolState.GetNumber(EndKey(mode, name), MoldingEnds.Cut));

        private string EndKey(string mode, string name) => _prefix + (mode == ModeElevation ? "elevation." : string.Empty) + name;

        public bool SectionFlip
        {
            get => ToolState.GetFlag(_prefix + "sectionFlip", false);
            set => ToolState.SetFlag(_prefix + "sectionFlip", value);
        }

        /// <summary>Gạt [Tự do | Phòng] lúc vẽ.</summary>
        public bool DrawInRoom
        {
            get => ToolState.GetFlag(_prefix + "room", false);
            set => ToolState.SetFlag(_prefix + "room", value);
        }

        /// <summary>Len: gạt [Cắt cửa | Liền] (mặc định Cắt cửa — spec skirting.md câu 2).</summary>
        public bool Continuous
        {
            get => ToolState.GetFlag(_prefix + "continuous", false);
            set => ToolState.SetFlag(_prefix + "continuous", value);
        }

        public List<string> RecentCodes() => Recent.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();

        public void Touch(string code) => Recent = string.Join(";", MoldingLibraryRules.Touch(RecentCodes(), code));

        /// <summary>Chỉ mẫu cho lần vẽ tới (biên dạng theo thư viện, số lần trước).</summary>
        public CeilingMolding Template(IReadOnlyList<MoldingProfile> library)
        {
            MoldingProfile profile = Find(library, Code) ?? MoldingPlaces.BuiltIn(Place)[0];
            CeilingMolding molding = CeilingMolding.Create(profile, MoldingKinds.Plan, Place);
            molding.Width = ToolState.GetNumber(_prefix + "width", profile.Width);
            molding.Height = ToolState.GetNumber(_prefix + "height", profile.Height);
            if (molding.Width < MoldingRules.MinSize || molding.Height < MoldingRules.MinSize)
            {
                molding.Width = profile.Width;
                molding.Height = profile.Height;
            }

            molding.Elevation = ToolState.GetNumber(_prefix + "cos", MoldingPlaces.DefaultElevation(Place));
            molding.SquareEnds = !IsFloor && ToolState.GetFlag(_prefix + "square", false);
            molding.OutlineOnly = !IsFloor && ToolState.GetFlag(_prefix + "outline", false);
            molding.FreeRatio = ToolState.GetFlag(_prefix + "freeRatio", false);
            molding.Continuous = IsFloor && Continuous;
            molding.WallLeft = WallLeft;
            return molding;
        }

        public void Save(CeilingMolding molding)
        {
            Code = molding.Profile.Code;
            ToolState.SetNumber(_prefix + "width", molding.Width);
            ToolState.SetNumber(_prefix + "height", molding.Height);
            ToolState.SetNumber(_prefix + "cos", molding.Elevation);
            ToolState.SetFlag(_prefix + "square", molding.SquareEnds);
            ToolState.SetFlag(_prefix + "outline", molding.OutlineOnly);
            ToolState.SetFlag(_prefix + "freeRatio", molding.FreeRatio);
            if (IsFloor)
            {
                Continuous = molding.Continuous;
            }
        }

        public static MoldingProfile? Find(IReadOnlyList<MoldingProfile> library, string code)
        {
            foreach (MoldingProfile p in library)
            {
                if (string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase))
                {
                    return p;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Chỗ của bộ vẽ chỉ (spec skirting.md, 21/12 — "tận dụng lại công cụ vẽ chỉ trần"): CHỈ TRẦN hoặc LEN CHÂN TƯỜNG dùng chung lệnh / jig / bộ ghi / panel / thư viện / bảng; khác nhau
    /// ở đây — tên lệnh, thiết lập nhớ, panel, thư mục thư viện, layer, chữ hiện cho người dùng.
    /// </summary>
    internal sealed class MoldingTool
    {
        public static readonly MoldingTool Ceiling = new MoldingTool(MoldingPlaces.Ceiling, InteriorCommandNames.Molding, InteriorCommandNames.MoldingEdit, InteriorCommandNames.MoldingPick,
            InteriorCommandNames.MoldingBind, InteriorCommandNames.MoldingInsert, "molding");

        public static readonly MoldingTool Floor = new MoldingTool(MoldingPlaces.Floor, InteriorCommandNames.Skirting, InteriorCommandNames.SkirtingEdit, InteriorCommandNames.SkirtingPick,
            InteriorCommandNames.SkirtingBind, InteriorCommandNames.SkirtingInsert, "skirting");

        private MoldingTool(string place, string draw, string edit, string pick, string bind, string insert, string group)
        {
            Place = place;
            DrawCommand = draw;
            EditCommand = edit;
            PickCommand = pick;
            BindCommand = bind;
            InsertCommand = insert;
            Group = group;
        }

        public static MoldingTool For(string? place) => MoldingPlaces.IsFloor(place) ? Floor : Ceiling;

        public static MoldingTool Of(CeilingMolding? molding) => For(molding?.Place);

        public string Place { get; }

        public bool IsFloor => MoldingPlaces.IsFloor(Place);

        public string DrawCommand { get; }

        public string EditCommand { get; }

        public string PickCommand { get; }

        public string BindCommand { get; }

        public string InsertCommand { get; }

        /// <summary>Nhóm thông báo (Toasts) + khóa chỗ đặt mini panel.</summary>
        public string Group { get; }

        public MoldingDrawState State => MoldingDrawState.For(Place);

        /// <summary>Mini panel của chỗ này (mỗi chỗ một panel — chọn len hiện panel len).</summary>
        public MoldingPanelHost? Panel => IsFloor ? InteriorRuntime.SkirtingPanel : InteriorRuntime.MoldingPanel;

        /// <summary>Thư viện = mẫu tool + mẫu người dùng của chỗ này.</summary>
        public IReadOnlyList<MoldingProfile> Library => Panel?.Library ?? MoldingLibraryRules.Merge(null, Place);

        public string Folder => IsFloor ? TpaFolder.SkirtingsFolder : TpaFolder.MoldingsFolder;

        /// <summary>Layer polyline mang dữ liệu (⚙ Tiêu chuẩn): len → "Len chân tường", chỉ trần → "Phào".</summary>
        public string LayerId => IsFloor ? LayerIds.Skirting : LayerIds.Cornice;

        /// <summary>"chỉ trần" / "len tường".</summary>
        public string Noun => MoldingPlaces.Noun(Place);

        /// <summary>"Chỉ trần" / "Len tường".</summary>
        public string Title => MoldingPlaces.Title(Place);

    }
}
