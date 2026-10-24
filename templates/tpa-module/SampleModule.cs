using TPArch.Core.Abstractions;
using TPArch.Module.Sample.Views;

namespace TPArch.Module.Sample
{
    /// <summary>Điểm vào module TPA_DISPLAY_NAME. Host tự tìm lớp này trong TPArch.Module.Sample.dll.</summary>
    public sealed class SampleModule : ITpaModule
    {
        public string Id => "tpa_module_id";

        public string DisplayName => "TPA_DISPLAY_NAME";

        public int Order => TPA_ORDER_VALUE;

        public void Initialize(ITpaHost host)
        {
            host.AddPaletteTab(new PaletteTabRegistration(DisplayName, () => new SamplePaletteView(), Order));
        }

        public void Terminate()
        {
        }
    }
}
