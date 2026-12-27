using System;
using System.Collections.Generic;
using System.Linq;

namespace TPArch.Core.Feedback
{
    /// <summary>Mức thông báo nhỏ trên palette (Quy chuẩn UI v2, ADR-0017). Số lớn = nặng hơn.</summary>
    public enum NoticeKind
    {
        Info = 0,
        Success = 1,
        Warning = 2,
        Error = 3,
    }

    /// <summary>Một thông báo nhỏ. <see cref="ExpiresAt"/> null = đứng yên tới khi người dùng đóng (lỗi).</summary>
    public sealed class Notice
    {
        public Notice(long id, NoticeKind kind, string text, string? group, string? actionLabel, string? actionCommand, DateTime postedAt, DateTime? expiresAt)
        {
            Id = id;
            Kind = kind;
            Text = text;
            Group = group;
            ActionLabel = actionLabel;
            ActionCommand = actionCommand;
            PostedAt = postedAt;
            ExpiresAt = expiresAt;
        }

        public long Id { get; }

        public NoticeKind Kind { get; }

        public string Text { get; }

        /// <summary>Thông báo cùng nhóm thay nhau (vd. "refresh" — chuỗi lệnh ⟳ chỉ để lại một dòng).</summary>
        public string? Group { get; }

        public string? ActionLabel { get; }

        /// <summary>Lệnh TPA_* gửi khi bấm nút hành động (null = không có nút).</summary>
        public string? ActionCommand { get; }

        public DateTime PostedAt { get; }

        public DateTime? ExpiresAt { get; internal set; }
    }

    /// <summary>
    /// Sổ thông báo nhỏ (thuần, không WPF): thêm, đóng, hết hạn, tạm dừng khi rê chuột. Giao diện (TPArch.UI.Feedback.Toasts) chỉ hiển thị
    /// <see cref="Visible"/>. Quy tắc: Xong / Gợi ý 4 s, Cảnh báo 6 s, Lỗi đứng yên; tối đa <see cref="MaxVisible"/>; cùng nhóm thì thay bản
    /// nhẹ hơn hoặc bằng (bản nặng hơn ở lại); cùng chữ + cùng mức thì gia hạn, không lặp dòng. Test <c>ToastBookTests</c>.
    /// </summary>
    public sealed class ToastBook
    {
        public const int MaxVisible = 3;

        private readonly List<Notice> _items = new List<Notice>();
        private long _nextId = 1;
        private DateTime? _pausedAt;

        public IReadOnlyList<Notice> Visible => _items;

        public bool IsPaused => _pausedAt.HasValue;

        /// <summary>Thời gian hiện; null = đứng yên. Có nút bấm (Hoàn tác, Mở…) thì 8 giây — kịp đọc rồi đưa chuột tới.</summary>
        public static TimeSpan? Lifetime(NoticeKind kind, bool withAction = false)
        {
            switch (kind)
            {
                case NoticeKind.Error:
                    return null;
                case var _ when withAction:
                    return TimeSpan.FromSeconds(8);
                case NoticeKind.Warning:
                    return TimeSpan.FromSeconds(6);
                default:
                    return TimeSpan.FromSeconds(4);
            }
        }

        public Notice? Post(NoticeKind kind, string text, DateTime now, string? group = null, string? actionLabel = null, string? actionCommand = null)
        {
            string body = (text ?? string.Empty).Trim();
            if (body.Length == 0)
            {
                return null;
            }

            bool hasAction = !string.IsNullOrWhiteSpace(actionCommand) && !string.IsNullOrWhiteSpace(actionLabel);
            TimeSpan? life = Lifetime(kind, hasAction);
            DateTime? expires = life.HasValue ? now + life.Value : (DateTime?)null;

            Notice? same = _items.FirstOrDefault(n => n.Kind == kind && n.Text == body && n.Group == group);
            if (same != null)
            {
                same.ExpiresAt = expires;
                _items.Remove(same);
                _items.Add(same);
                return same;
            }

            if (!string.IsNullOrEmpty(group))
            {
                _items.RemoveAll(n => n.Group == group && n.Kind <= kind);
            }

            var notice = new Notice(_nextId++, kind, body, group, hasAction ? actionLabel : null, hasAction ? actionCommand : null, now, expires);
            _items.Add(notice);

            while (_items.Count > MaxVisible)
            {
                Notice drop = _items.FirstOrDefault(n => n.Kind != NoticeKind.Error) ?? _items[0];
                _items.Remove(drop);
            }

            return notice;
        }

        public bool Dismiss(long id) => _items.RemoveAll(n => n.Id == id) > 0;

        public void Clear() => _items.Clear();

        /// <summary>Bỏ thông báo hết hạn; trả về true nếu có thay đổi. Đang tạm dừng thì không bỏ gì.</summary>
        public bool Expire(DateTime now)
        {
            if (_pausedAt.HasValue)
            {
                return false;
            }

            return _items.RemoveAll(n => n.ExpiresAt.HasValue && n.ExpiresAt.Value <= now) > 0;
        }

        /// <summary>Rê chuột vào vùng thông báo: dừng đếm giờ.</summary>
        public void Pause(DateTime now)
        {
            if (!_pausedAt.HasValue)
            {
                _pausedAt = now;
            }
        }

        /// <summary>Rời chuột: đếm tiếp phần thời gian còn lại.</summary>
        public void Resume(DateTime now)
        {
            if (!_pausedAt.HasValue)
            {
                return;
            }

            TimeSpan paused = now - _pausedAt.Value;
            _pausedAt = null;
            if (paused <= TimeSpan.Zero)
            {
                return;
            }

            foreach (Notice notice in _items)
            {
                if (notice.ExpiresAt.HasValue)
                {
                    notice.ExpiresAt = notice.ExpiresAt.Value + paused;
                }
            }
        }

        /// <summary>Thời điểm gần nhất cần kiểm tra hết hạn (null = không có gì sắp hết hạn) — để bộ đếm giờ giao diện chỉ chạy khi cần.</summary>
        public DateTime? NextExpiry() =>
            _pausedAt.HasValue ? null : _items.Where(n => n.ExpiresAt.HasValue).Select(n => (DateTime?)n.ExpiresAt!.Value).OrderBy(t => t).FirstOrDefault();
    }
}
