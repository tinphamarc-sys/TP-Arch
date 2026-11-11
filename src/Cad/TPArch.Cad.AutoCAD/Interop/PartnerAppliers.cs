using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Core.Interop;

namespace TPArch.Cad.AutoCAD.Interop
{
    /// <summary>Kết quả một bộ áp trả về cho bộ chạy (module Đối tác).</summary>
    public sealed class PartnerApplyResult
    {
        /// <summary>Bộ áp có hỗ trợ thay đổi này không (false → bộ chạy hoàn tác, ghi "Chưa hỗ trợ").</summary>
        public bool Supported { get; set; } = true;

        /// <summary>Lỗi kiểm tra trước / sau (khác rỗng → bộ chạy hoàn tác mục này).</summary>
        public string Error { get; set; } = string.Empty;

        /// <summary>Trường bỏ qua / lưu ý (vẫn áp phần còn lại → "Đã áp một phần").</summary>
        public List<string> Warnings { get; } = new List<string>();

        public static PartnerApplyResult NotSupported(string message)
        {
            var result = new PartnerApplyResult { Supported = false };
            result.Warnings.Add(message);
            return result;
        }

        public static PartnerApplyResult Failed(string error) => new PartnerApplyResult { Error = error ?? "Lỗi không rõ." };
    }

    /// <summary>
    /// Bộ áp thay đổi của đối tác cho MỘT loại đối tượng (<see cref="BimKinds"/>) — spec interop "Tab Đối tác", ADR-0011. Module vẽ loại đối
    /// tượng đó cài và đăng ký ở <c>Initialize</c> (<see cref="PartnerAppliers.Register"/>). Bộ chạy mở giao dịch con riêng cho mỗi mục:
    /// <see cref="Apply"/> ném lỗi hoặc trả <see cref="PartnerApplyResult.Error"/> → mọi thứ đã sửa trong mục đó bị hoàn tác. Bộ áp phải tự kiểm
    /// tra trước (số liệu đọc được, đối tượng còn) và sau (đối tượng vẽ lại còn đọc được dữ liệu BIM).
    /// </summary>
    public interface IPartnerApplier
    {
        string Kind { get; }

        /// <summary>Áp <paramref name="change"/> vào bản vẽ đang mở <paramref name="db"/> trong giao dịch <paramref name="tr"/>.</summary>
        PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change);
    }

    /// <summary>
    /// Bộ áp cần chuẩn bị NGOÀI giao dịch trước khi áp (vd. nạp block thư viện cửa từ file — việc không làm được trong giao dịch con). Bộ chạy
    /// gọi <see cref="Prepare"/> một lần cho các mục cùng loại, trước khi mở giao dịch.
    /// </summary>
    public interface IPartnerApplierPreparation
    {
        void Prepare(Database db, IReadOnlyList<PartnerChange> changes, ICollection<string> warnings);
    }

    /// <summary>
    /// Nguồn thay đổi THÊM ngoài so vân tay (W4b — vd. vùng gộp tường nét rời bị kéo grip / STRETCH: không có vân tay, đọc bằng dữ liệu vùng). Module cài và đăng ký ở
    /// <c>Initialize</c> (<see cref="PartnerChangeSources.Register"/>); module Đối tác gọi khi quét. Chỉ đọc.
    /// </summary>
    public interface IPartnerChangeSource
    {
        /// <summary>
        /// Thay đổi trong bản vẽ <paramref name="db"/> (file đối tác đọc ngầm, hoặc chính file đang mở khi <paramref name="inOpenFile"/>) so với lúc tool ghi. Dòng trả về
        /// có <see cref="PartnerChange.TheirHandle"/> trong <paramref name="db"/>; <see cref="Resolve"/> ghép với file của bạn.
        /// </summary>
        IEnumerable<PartnerChange> Scan(Transaction tr, Database db, bool inOpenFile);

        /// <summary>Ghép các dòng của nguồn này với bản vẽ đang mở <paramref name="mine"/>: <see cref="PartnerChange.MyHandle"/>, xung đột (bạn cũng đã sửa sau khi gửi).</summary>
        void Resolve(Transaction tr, Database mine, IReadOnlyList<PartnerChange> changes);
    }

    /// <summary>Danh bạ nguồn thay đổi thêm (tĩnh, như <see cref="PartnerAppliers"/>).</summary>
    public static class PartnerChangeSources
    {
        private static readonly List<IPartnerChangeSource> Registered = new List<IPartnerChangeSource>();

        public static void Register(IPartnerChangeSource source)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            lock (Registered)
            {
                Registered.RemoveAll(s => s.GetType() == source.GetType());
                Registered.Add(source);
            }
        }

        public static IReadOnlyList<IPartnerChangeSource> All
        {
            get
            {
                lock (Registered)
                {
                    return Registered.ToList();
                }
            }
        }
    }

    /// <summary>Danh bạ bộ áp theo loại (tĩnh — module nạp trong cùng tiến trình AutoCAD; module Đối tác chỉ tra cứu).</summary>
    public static class PartnerAppliers
    {
        private static readonly List<IPartnerApplier> Registered = new List<IPartnerApplier>();

        public static void Register(IPartnerApplier applier)
        {
            if (applier is null)
            {
                throw new ArgumentNullException(nameof(applier));
            }

            lock (Registered)
            {
                Registered.RemoveAll(a => string.Equals(a.Kind, applier.Kind, StringComparison.Ordinal));
                Registered.Add(applier);
            }
        }

        public static IPartnerApplier? Find(string? kind)
        {
            lock (Registered)
            {
                return Registered.FirstOrDefault(a => string.Equals(a.Kind, kind, StringComparison.Ordinal));
            }
        }
    }
}
