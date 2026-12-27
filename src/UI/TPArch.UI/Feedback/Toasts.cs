using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Threading;
using TPArch.Core.Abstractions;
using TPArch.Core.Feedback;
using TPArch.UI.Mvvm;

namespace TPArch.UI.Feedback
{
    /// <summary>
    /// Thông báo nhỏ ở đáy palette (Quy chuẩn UI v2 — B2, ADR-0017). Lệnh / module gọi <see cref="Success"/>, <see cref="Warning"/>, <see cref="Error"/>,
    /// <see cref="Info"/> NGOÀI việc in dòng lệnh như cũ (dòng lệnh vẫn là bản ghi đầy đủ). Quy tắc thời gian / gộp nhóm ở Core <see cref="ToastBook"/>.
    /// Gọi trên luồng giao diện (lệnh AutoCAD chạy trên luồng này). Palette chưa mở thì thông báo vẫn vào sổ, mở palette lúc còn hạn thì thấy.
    /// </summary>
    public static class Toasts
    {
        /// <summary>Nút của thông báo gọi thẳng một việc (Hoàn tác), không gửi lệnh AutoCAD.</summary>
        private const string Callback = "*";

        private static readonly ToastBook Book = new ToastBook();
        private static readonly Dictionary<long, Action> Undos = new Dictionary<long, Action>();
        private static DispatcherTimer? _timer;

        /// <summary>Danh sách đang hiện (khung palette bind vào đây).</summary>
        public static ObservableCollection<ToastItem> Items { get; } = new ObservableCollection<ToastItem>();

        /// <summary>Gửi lệnh khi bấm nút hành động của thông báo (khung palette gán khi tạo).</summary>
        public static ICommandSender? Commands { get; set; }

        public static void Success(string text, string? group = null) => Show(NoticeKind.Success, text, group);

        public static void Info(string text, string? group = null) => Show(NoticeKind.Info, text, group);

        public static void Warning(string text, string? group = null) => Show(NoticeKind.Warning, text, group);

        public static void Error(string text, string? group = null) => Show(NoticeKind.Error, text, group);

        /// <summary>Xóa thứ không nằm trong bản vẽ (mẫu, kiểu trên máy…) thì không hỏi lại: xóa luôn, kèm nút Hoàn tác.</summary>
        public static void Undoable(string text, Action undo)
        {
            if (undo is null)
            {
                throw new ArgumentNullException(nameof(undo));
            }

            try
            {
                if (Book.Post(NoticeKind.Success, text, DateTime.UtcNow, null, "Hoàn tác", Callback) is Notice notice)
                {
                    Undos[notice.Id] = undo;
                    Sync();
                }
            }
            catch (Exception)
            {
                // như Show: thông báo hỏng không được làm hỏng việc vừa làm
            }
        }

        /// <param name="actionLabel">Chữ trên nút (1–2 chữ, vd. "Xem").</param>
        /// <param name="actionCommand">Lệnh TPA_* gửi khi bấm.</param>
        public static void Show(NoticeKind kind, string text, string? group = null, string? actionLabel = null, string? actionCommand = null)
        {
            try
            {
                if (Book.Post(kind, text, DateTime.UtcNow, group, actionLabel, actionCommand) != null)
                {
                    Sync();
                }
            }
            catch (Exception)
            {
                // Thông báo chỉ là kênh phụ — lỗi giao diện không được làm hỏng lệnh.
            }
        }

        public static void Dismiss(long id)
        {
            if (Book.Dismiss(id))
            {
                Sync();
            }
        }

        /// <summary>Rê chuột vào vùng thông báo: dừng đếm giờ để đọc kịp.</summary>
        public static void Pause()
        {
            Book.Pause(DateTime.UtcNow);
            _timer?.Stop();
        }

        public static void Resume()
        {
            Book.Resume(DateTime.UtcNow);
            Schedule();
        }

        internal static void Act(ToastItem item)
        {
            Undos.TryGetValue(item.Id, out Action? undo);
            Dismiss(item.Id);
            if (undo != null)
            {
                undo();
            }
            else if (!string.IsNullOrEmpty(item.ActionCommand) && item.ActionCommand != Callback)
            {
                Commands?.Send(item.ActionCommand!);
            }
        }

        private static void Sync()
        {
            var visible = Book.Visible.ToList();
            foreach (long gone in Undos.Keys.Where(id => visible.All(n => n.Id != id)).ToList())
            {
                Undos.Remove(gone);
            }

            for (int i = Items.Count - 1; i >= 0; i--)
            {
                if (visible.All(n => n.Id != Items[i].Id))
                {
                    Items.RemoveAt(i);
                }
            }

            for (int i = 0; i < visible.Count; i++)
            {
                Notice notice = visible[i];
                int at = IndexOf(notice.Id);
                if (at < 0)
                {
                    Items.Insert(Math.Min(i, Items.Count), new ToastItem(notice));
                }
                else if (at != i)
                {
                    Items.Move(at, Math.Min(i, Items.Count - 1));
                }
            }

            Schedule();
        }

        private static int IndexOf(long id)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        private static void Schedule()
        {
            DateTime? next = Book.NextExpiry();
            if (next is null)
            {
                _timer?.Stop();
                return;
            }

            if (_timer is null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.Background);
                _timer.Tick += (sender, args) =>
                {
                    _timer!.Stop();
                    if (Book.Expire(DateTime.UtcNow))
                    {
                        Sync();
                    }
                    else
                    {
                        Schedule();
                    }
                };
            }

            TimeSpan wait = next.Value - DateTime.UtcNow;
            _timer.Interval = wait < TimeSpan.FromMilliseconds(50) ? TimeSpan.FromMilliseconds(50) : wait;
            _timer.Start();
        }
    }

    /// <summary>Một thông báo đang hiện (bind trong khung palette).</summary>
    public sealed class ToastItem : ObservableObject
    {
        public ToastItem(Notice notice)
        {
            Id = notice.Id;
            Kind = notice.Kind;
            Text = notice.Text;
            ActionLabel = notice.ActionLabel ?? string.Empty;
            ActionCommand = notice.ActionCommand;
            DismissCommand = new RelayCommand(() => Toasts.Dismiss(Id));
            ActCommand = new RelayCommand(() => Toasts.Act(this));
        }

        public long Id { get; }

        public NoticeKind Kind { get; }

        public string Text { get; }

        public string ActionLabel { get; }

        public string? ActionCommand { get; }

        public bool HasAction => !string.IsNullOrEmpty(ActionCommand);

        public ICommand DismissCommand { get; }

        public ICommand ActCommand { get; }
    }
}
