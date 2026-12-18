using System;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Settings;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Settings.Services
{
    /// <summary>
    /// Nét người dùng vẽ theo độ giãn của ô layer hiện hành (người dùng chốt 18/12, spec settings/system-layers.md "Độ giãn nét — theo ô"): CELTSCALE = hệ số ô khi layer hiện
    /// hành có hệ số ≠ 1, sang layer hệ số 1 thì trả lại số người dùng tự đặt (Core <see cref="LinetypeFollow.Next"/>). Nhớ theo từng bản vẽ (CELTSCALE lưu trong bản vẽ).
    /// </summary>
    public static class LinetypeFollower
    {
        private sealed class State
        {
            public double? Applied;
            public double UserValue = 1;
        }

        private static readonly ConditionalWeakTable<Database, State> States = new ConditionalWeakTable<Database, State>();

        /// <summary>
        /// Đặt CELTSCALE theo ô của layer hiện hành. Gọi trong lệnh TPA_LAYER_CURRENT và khi CLAYER đổi (sự kiện — chỉ đọc 2 biến + hàm tra số trên tab, không giao dịch, mục 33;
        /// đổi biến trong lúc AutoCAD đang đổi CLAYER → cùng bước UNDO). Lỗi (vd. bản vẽ không cho ghi lúc này) → bỏ qua, ghi log.
        /// </summary>
        public static void Sync(Document? doc)
        {
            if (doc is null)
            {
                return;
            }

            try
            {
                string layer = AcApp.GetSystemVariable("CLAYER") as string ?? string.Empty;
                double current = Convert.ToDouble(AcApp.GetSystemVariable("CELTSCALE"), System.Globalization.CultureInfo.InvariantCulture);
                State state = States.GetOrCreateValue(doc.Database);
                FollowStep step = LinetypeFollow.Next(current, state.Applied, state.UserValue, StandardsPick.LayerFactor(layer));
                if (step.Set.HasValue)
                {
                    AcApp.SetSystemVariable("CELTSCALE", step.Set.Value);
                }

                state.Applied = step.Applied;
                state.UserValue = step.UserValue;
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Warn("Không đặt được CELTSCALE theo ô layer: " + ex.Message);
            }
        }
    }
}
