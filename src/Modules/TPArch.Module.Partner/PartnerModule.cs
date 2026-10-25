using TPArch.Core.Abstractions;
using TPArch.Module.Partner.Services;

namespace TPArch.Module.Partner
{
    /// <summary>
    /// Module Đối tác (chặng I — ADR-0011, spec docs/specs/interop/README.md): ghi mục lục đối tượng mỗi lần lưu file
    /// (<see cref="IndexWriter"/>), quét file đối tác gửi lại (<c>TPA_PARTNER_SCAN</c>). I2 thêm tab bảng thay đổi + áp an toàn.
    /// Order = 30: sau mọi module vẽ (chỉ đọc vân tay, không phụ thuộc module khác).
    /// </summary>
    public sealed class PartnerModule : ITpaModule
    {
        private IndexWriter? _indexWriter;

        public string Id => "partner";

        public string DisplayName => "Đối tác";

        public int Order => 30;

        public void Initialize(ITpaHost host)
        {
            PartnerRuntime.Logger = host.Logger;
            _indexWriter = new IndexWriter(host.Logger);
            host.AddRibbonButton(new RibbonButtonRegistration(
                "Đối tác", "Quét file đối tác", PartnerCommandNames.Scan,
                "Chọn file đối tác gửi lại → so với file đang mở → liệt kê những gì đối tác đã sửa"));
        }

        public void Terminate()
        {
            _indexWriter?.Dispose();
            _indexWriter = null;
        }
    }
}
