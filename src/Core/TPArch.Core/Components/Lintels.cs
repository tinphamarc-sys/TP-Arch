using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Core.Components
{
    /// <summary>
    /// Thiết lập lanh tô của bản vẽ (R3d, NOD <see cref="LintelStorage.Key"/>). Lanh tô KHÔNG lưu riêng: tính lại từ cửa mỗi lần thống kê
    /// → thêm / dời / đổi rộng / xóa cửa là lanh tô tự đúng. Spec docs/specs/components/lintels.md.
    /// </summary>
    [DataContract]
    public sealed class LintelSettings
    {
        public LintelSettings()
        {
            SetDefaults();
        }

        /// <summary>Có tính lanh tô không.</summary>
        [DataMember(Name = "enabled", Order = 1)]
        public bool Enabled { get; set; }

        /// <summary>Chiều cao tiết diện (mm).</summary>
        [DataMember(Name = "height", Order = 2)]
        public double Height { get; set; }

        /// <summary>Đoạn gối lên tường mỗi bên (mm).</summary>
        [DataMember(Name = "bearing", Order = 3)]
        public double Bearing { get; set; }

        [DataMember(Name = "concrete", Order = 4)]
        public string Concrete { get; set; } = null!;

        /// <summary>Lỗ mở hẹp hơn (mm) thì không làm lanh tô (0 = mọi lỗ).</summary>
        [DataMember(Name = "minWidth", Order = 5)]
        public double MinOpeningWidth { get; set; }

        public LintelSettings Clone() => JsonCodec.Deserialize<LintelSettings>(JsonCodec.Serialize(this));

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Concrete ??= "B20";

        private void SetDefaults()
        {
            Enabled = true;
            Height = 100; // người dùng 25/11: lanh tô mặc định cao 100
            Bearing = 200;
            Concrete = "B20";
            MinOpeningWidth = 0;
        }
    }

    /// <summary>Một lanh tô tính từ một lỗ mở.</summary>
    public sealed class Lintel
    {
        public string WallName { get; set; } = string.Empty;

        public string OpeningName { get; set; } = string.Empty;

        /// <summary>Dài (mm) = rộng lỗ + 2 gối, cắt bớt ở đầu tường.</summary>
        public double Length { get; set; }

        /// <summary>Rộng (mm) = bề dày lõi tường.</summary>
        public double Width { get; set; }

        public double Height { get; set; }

        /// <summary>Cao độ đáy (mm) = chân tường + bậu + cao lỗ.</summary>
        public double BottomElevation { get; set; }

        public string LevelId { get; set; } = string.Empty;

        /// <summary>"220×150".</summary>
        public string SizeText => LintelRules.Mm(Width) + "×" + LintelRules.Mm(Height);

        public double Volume => Length * Width * Height / 1e9;

        /// <summary>Ván khuôn (m²) = 2 mặt bên + đáy phần nằm trên lỗ (đáy phần gối nằm trên tường).</summary>
        public double OpeningSpan { get; set; }

        public double Formwork => ((2 * Height * Length) + (Width * OpeningSpan)) / 1e6;
    }

    public static class LintelRules
    {
        /// <summary>
        /// Lanh tô của mọi lỗ mở trên tường. Bỏ lỗ hẹp hơn <see cref="LintelSettings.MinOpeningWidth"/> và lỗ có đỉnh cách đỉnh tường không đủ
        /// chiều cao lanh tô (dầm / sàn phía trên làm lanh tô).
        /// </summary>
        public static List<Lintel> ForWall(Wall wall, LintelSettings settings)
        {
            var result = new List<Lintel>();
            if (wall is null || settings is null || !settings.Enabled || wall.Openings.Count == 0 || !(settings.Height > 0))
            {
                return result;
            }

            double wallLength = WallQuantities.Compute(wall).Length;
            foreach (WallOpening opening in wall.Openings)
            {
                if (opening.Width <= 0 || opening.Width < settings.MinOpeningWidth)
                {
                    continue;
                }

                double top = opening.SillHeight + opening.Height;
                double start = Math.Max(0, opening.Start - settings.Bearing);
                double end = wallLength > 0 ? Math.Min(wallLength, opening.End + settings.Bearing) : opening.End + settings.Bearing;
                if (HasBottom(opening, IsWindowLike(opening)) && opening.SillHeight >= settings.Height - 1e-6)
                {
                    result.Add(new Lintel // đà dưới bậu (spec deploy-components câu 4)
                    {
                        WallName = wall.Name,
                        OpeningName = opening.Name,
                        Length = Math.Max(opening.Width, end - start),
                        Width = wall.Thickness,
                        Height = settings.Height,
                        BottomElevation = wall.BaseElevation + opening.SillHeight - settings.Height,
                        LevelId = wall.LevelId,
                        OpeningSpan = opening.Width,
                    });
                }

                if (!HasTop(opening) || (wall.Height > 0 && top + settings.Height > wall.Height + 1e-6))
                {
                    continue; // tắt đà trên / đỉnh lỗ sát dầm / sàn
                }

                result.Add(new Lintel
                {
                    WallName = wall.Name,
                    OpeningName = opening.Name,
                    Length = Math.Max(opening.Width, end - start),
                    Width = wall.Thickness,
                    Height = settings.Height,
                    BottomElevation = wall.BaseElevation + top,
                    LevelId = wall.LevelId,
                    OpeningSpan = opening.Width,
                });
            }

            return result;
        }

        /// <summary>Cửa có đà lanh tô TRÊN không: theo nút của cửa, mặc định có.</summary>
        public static bool HasTop(WallOpening? opening) => opening?.LintelTop ?? true;

        /// <summary>Cửa có đà lanh tô DƯỚI (dưới bậu) không: theo nút của cửa, mặc định cửa sổ có, cửa đi không (người dùng 28/11 — câu 4).</summary>
        public static bool HasBottom(WallOpening? opening, bool window) => opening?.LintelBottom ?? window;

        /// <summary>Đoán cửa sổ khi không có bảng kiểu cửa: ký hiệu cửa sổ / kính, hoặc có bậu (như mặt cắt triển khai).</summary>
        public static bool IsWindowLike(WallOpening opening) =>
            opening.Symbol == Settings.DoorSymbol.Window || opening.Symbol == Settings.DoorSymbol.Glass || (opening.Symbol.Length == 0 && opening.SillHeight > 1);

        /// <summary>
        /// Áp một thay đổi từ mini panel lanh tô (R5 — bấm lanh tô trên mặt cắt triển khai): bật / tắt, cao, gối (mm). Số không hợp lệ (cao ≤ 0, gối &lt; 0) → bỏ qua ô đó.
        /// Trả true nếu thiết lập đổi.
        /// </summary>
        public static bool Apply(LintelSettings settings, bool? enabled, double? height, double? bearing)
        {
            if (settings is null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            bool changed = false;
            if (enabled is bool on && settings.Enabled != on)
            {
                settings.Enabled = on;
                changed = true;
            }

            if (height is double h && h > 0 && Math.Abs(settings.Height - h) > 1e-9)
            {
                settings.Height = h;
                changed = true;
            }

            if (bearing is double b && b >= 0 && Math.Abs(settings.Bearing - b) > 1e-9)
            {
                settings.Bearing = b;
                changed = true;
            }

            return changed;
        }

        public static IReadOnlyList<string> Validate(LintelSettings settings)
        {
            var errors = new List<string>();
            if (!(settings.Height > 0))
            {
                errors.Add("Chiều cao lanh tô phải > 0.");
            }

            if (settings.Bearing < 0)
            {
                errors.Add("Đoạn gối không được âm.");
            }

            if (settings.MinOpeningWidth < 0)
            {
                errors.Add("Bề rộng lỗ tối thiểu không được âm.");
            }

            return errors;
        }

        internal static string Mm(double value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static class LintelStorage
    {
        public const string DataType = "tpa.lintels";

        public const string Key = "TPA_LINTELS";

        public static readonly EnvelopeSerializer<LintelSettings> Serializer = new EnvelopeSerializer<LintelSettings>(DataType, 1);
    }
}
