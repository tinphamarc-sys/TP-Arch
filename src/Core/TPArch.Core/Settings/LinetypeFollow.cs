using System;

namespace TPArch.Core.Settings
{
    /// <summary>
    /// Độ giãn nét theo ô layer cho nét NGƯỜI DÙNG vẽ (người dùng chốt 18/12, spec settings/system-layers.md "Độ giãn nét — theo ô"): "chọn vào nét, hoặc chọn nút layer đó vẽ
    /// mới thì thông số phải theo nút". Nét tool vẽ vẫn theo <see cref="LayerStyles.RescaleLinetype"/> (lượt 8).
    /// </summary>
    public static class LinetypeFollow
    {
        private const double Eps = 1e-9;

        /// <summary>
        /// Layer hiện hành vừa đổi (bấm ô layer, hộp layer AutoCAD, lệnh…): CELTSCALE mới cho nét người dùng vẽ tiếp.
        /// - Layer có hệ số ≠ 1 → CELTSCALE = hệ số của ô (nhớ số người dùng tự đặt trước đó vào <paramref name="userValue"/>).
        /// - Layer hệ số 1 → trả CELTSCALE về số người dùng tự đặt, thôi theo dõi; tool chưa từng đổi CELTSCALE → không đụng (như AutoCAD).
        /// Người dùng tự đổi CELTSCALE (khác số tool đặt) → số đó thành số của người dùng.
        /// </summary>
        /// <param name="current">CELTSCALE đang có.</param>
        /// <param name="applied">Số tool đặt lần trước (null = chưa đặt / đã trả lại).</param>
        /// <param name="userValue">Số người dùng tự đặt, nhớ lúc tool đặt lần trước.</param>
        /// <param name="factor">Hệ số của ô layer mới hiện hành.</param>
        public static FollowStep Next(double current, double? applied, double userValue, double factor)
        {
            bool ours = applied.HasValue && Math.Abs(current - applied.Value) < Eps;
            double user = ours ? userValue : current;
            if (!(user > 0))
            {
                user = 1;
            }

            factor = LayerStyles.LinetypeFactor(factor);
            if (Math.Abs(factor - 1) < Eps)
            {
                return !ours
                    ? new FollowStep(null, null, user)
                    : new FollowStep(Math.Abs(current - user) > Eps ? user : (double?)null, null, user);
            }

            return new FollowStep(Math.Abs(current - factor) > Eps ? factor : (double?)null, factor, user);
        }

        /// <summary>
        /// Chọn nét rồi bấm ô layer (TPA_LAYER_ASSIGN): độ giãn mới của MỘT nét (null = giữ).
        /// - Nét người dùng: = hệ số ô đích; giữ nguyên khi cả ô nguồn lẫn ô đích đều hệ số 1 (không đụng độ giãn người dùng tự đặt khi không có hệ số nào — tool chỉ thêm).
        /// - Nét tool (độ giãn = phần tool tự tính × hệ số layer trong bản vẽ): đổi phần hệ số theo layer bản vẽ nguồn → đích, giữ phần tự tính.
        /// </summary>
        /// <param name="current">Độ giãn đang có của nét.</param>
        /// <param name="toolLine">Nét do tool vẽ.</param>
        /// <param name="sourceTile">Hệ số ô layer nguồn trên tab (layer không có ô → 1).</param>
        /// <param name="targetTile">Hệ số ô layer đích (ô vừa bấm).</param>
        /// <param name="sourceDrawing">Hệ số layer nguồn đã áp trong bản vẽ (XData) — chỉ dùng cho nét tool.</param>
        /// <param name="targetDrawing">Hệ số layer đích đã áp trong bản vẽ — chỉ dùng cho nét tool.</param>
        public static double? Assigned(double current, bool toolLine, double sourceTile, double targetTile, double sourceDrawing, double targetDrawing)
        {
            double value;
            if (toolLine)
            {
                value = LayerStyles.RescaleLinetype(current, sourceDrawing, targetDrawing);
            }
            else
            {
                double target = LayerStyles.LinetypeFactor(targetTile);
                if (Math.Abs(LayerStyles.LinetypeFactor(sourceTile) - 1) < Eps && Math.Abs(target - 1) < Eps)
                {
                    return null;
                }

                value = target;
            }

            return Math.Abs(value - current) > Eps ? value : (double?)null;
        }
    }

    /// <summary>Một bước của <see cref="LinetypeFollow.Next"/>: số CELTSCALE cần đặt (null = để yên) + trạng thái nhớ cho lần sau.</summary>
    public readonly struct FollowStep
    {
        public FollowStep(double? set, double? applied, double userValue)
        {
            Set = set;
            Applied = applied;
            UserValue = userValue;
        }

        /// <summary>Đặt CELTSCALE = số này; null = không đổi.</summary>
        public double? Set { get; }

        /// <summary>Số tool vừa đặt (nhớ lại lần sau); null = không theo dõi.</summary>
        public double? Applied { get; }

        /// <summary>Số CELTSCALE của người dùng (trả lại khi về layer hệ số 1).</summary>
        public double UserValue { get; }
    }
}
