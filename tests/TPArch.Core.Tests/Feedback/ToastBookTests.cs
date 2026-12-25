using System;
using System.Linq;
using TPArch.Core.Feedback;
using Xunit;

namespace TPArch.Core.Tests.Feedback
{
    public class ToastBookTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 11, 6, 9, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Lifetimes_Follow_Kind()
        {
            Assert.Equal(TimeSpan.FromSeconds(4), ToastBook.Lifetime(NoticeKind.Success));
            Assert.Equal(TimeSpan.FromSeconds(4), ToastBook.Lifetime(NoticeKind.Info));
            Assert.Equal(TimeSpan.FromSeconds(6), ToastBook.Lifetime(NoticeKind.Warning));
            Assert.Null(ToastBook.Lifetime(NoticeKind.Error));
        }

        [Fact]
        public void With_A_Button_Stays_Long_Enough_To_Reach_It()
        {
            var book = new ToastBook();
            book.Post(NoticeKind.Success, "Đã xóa mẫu", T0, null, "Hoàn tác", "TPA_X");

            Assert.False(book.Expire(T0.AddSeconds(7.9)));
            Assert.True(book.Expire(T0.AddSeconds(8)));
            Assert.Null(ToastBook.Lifetime(NoticeKind.Error, withAction: true));
        }

        [Fact]
        public void Success_Expires_After_Four_Seconds_Error_Stays()
        {
            var book = new ToastBook();
            book.Post(NoticeKind.Success, "Đã vẽ 4 tường", T0);
            book.Post(NoticeKind.Error, "Không đọc được file", T0);

            Assert.False(book.Expire(T0.AddSeconds(3.9)));
            Assert.True(book.Expire(T0.AddSeconds(4)));
            Assert.Single(book.Visible);
            Assert.Equal(NoticeKind.Error, book.Visible[0].Kind);
            Assert.False(book.Expire(T0.AddHours(1)));
        }

        [Fact]
        public void Empty_Text_Is_Ignored()
        {
            var book = new ToastBook();

            Assert.Null(book.Post(NoticeKind.Info, "  ", T0));
            Assert.Empty(book.Visible);
        }

        [Fact]
        public void Same_Text_Refreshes_Instead_Of_Duplicating()
        {
            var book = new ToastBook();
            Notice? first = book.Post(NoticeKind.Success, "Đã lưu", T0);
            Notice? again = book.Post(NoticeKind.Success, "Đã lưu", T0.AddSeconds(3));

            Assert.Same(first, again);
            Assert.Single(book.Visible);
            Assert.False(book.Expire(T0.AddSeconds(5)));
        }

        [Fact]
        public void Group_Replaces_Lighter_Or_Equal_Keeps_Heavier()
        {
            var book = new ToastBook();
            book.Post(NoticeKind.Success, "Đã cập nhật tường", T0, "refresh");
            book.Post(NoticeKind.Warning, "2 tường sửa tay — giữ nguyên", T0, "refresh");
            book.Post(NoticeKind.Success, "Đã cập nhật tất cả", T0, "refresh");

            Assert.Equal(2, book.Visible.Count);
            Assert.Contains(book.Visible, n => n.Kind == NoticeKind.Warning);
            Assert.Equal("Đã cập nhật tất cả", book.Visible.Last().Text);
            Assert.DoesNotContain(book.Visible, n => n.Text == "Đã cập nhật tường");
        }

        [Fact]
        public void At_Most_Three_Drop_Oldest_Non_Error()
        {
            var book = new ToastBook();
            book.Post(NoticeKind.Error, "Lỗi A", T0);
            book.Post(NoticeKind.Success, "Một", T0);
            book.Post(NoticeKind.Success, "Hai", T0);
            book.Post(NoticeKind.Success, "Ba", T0);

            Assert.Equal(ToastBook.MaxVisible, book.Visible.Count);
            Assert.Equal(new[] { "Lỗi A", "Hai", "Ba" }, book.Visible.Select(n => n.Text));
        }

        [Fact]
        public void Dismiss_Removes_By_Id()
        {
            var book = new ToastBook();
            Notice? notice = book.Post(NoticeKind.Error, "Lỗi", T0);

            Assert.True(book.Dismiss(notice!.Id));
            Assert.False(book.Dismiss(notice.Id));
            Assert.Empty(book.Visible);
        }

        [Fact]
        public void Pause_Stops_The_Clock_And_Resume_Adds_Paused_Time()
        {
            var book = new ToastBook();
            book.Post(NoticeKind.Success, "Đã vẽ", T0);

            book.Pause(T0.AddSeconds(1));
            Assert.False(book.Expire(T0.AddSeconds(10)));
            Assert.Null(book.NextExpiry());
            book.Resume(T0.AddSeconds(11));

            Assert.False(book.Expire(T0.AddSeconds(13.9)));
            Assert.True(book.Expire(T0.AddSeconds(14)));
        }

        [Fact]
        public void Action_Needs_Both_Label_And_Command()
        {
            var book = new ToastBook();
            Notice? withAction = book.Post(NoticeKind.Info, "Có bản 0.2.8", T0, null, "Xem", "TPA_UPDATE");
            Notice? labelOnly = book.Post(NoticeKind.Info, "Khác", T0, null, "Xem", null);

            Assert.Equal("TPA_UPDATE", withAction!.ActionCommand);
            Assert.Null(labelOnly!.ActionLabel);
            Assert.Null(labelOnly.ActionCommand);
        }

        [Fact]
        public void Next_Expiry_Is_The_Earliest()
        {
            var book = new ToastBook();
            book.Post(NoticeKind.Warning, "Cảnh báo", T0);
            book.Post(NoticeKind.Success, "Xong", T0);
            book.Post(NoticeKind.Error, "Lỗi", T0);

            Assert.Equal(T0.AddSeconds(4), book.NextExpiry());
        }
    }
}
