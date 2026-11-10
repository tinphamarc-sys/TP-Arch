using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Interop
{
    /// <summary>Ctrl+Z / Ctrl+Y lùi / làm lại cả thao tác: lệnh người dùng + lệnh tool tự chạy sau nó (10/11).</summary>
    public class UndoGroupsTests
    {
        [Fact]
        public void Undo_After_Follow_Up_Chains_One_More_U()
        {
            var groups = new UndoGroups();
            groups.Step(false, true); // ERASE nét tim
            groups.Step(true, true);  // TPA_OPENING_SYNC_AUTO

            Assert.Equal(1, groups.Undo(true)); // Ctrl+Z lùi bước đồng bộ → gửi thêm 1 U
            Assert.Equal(0, groups.Undo(true)); // U do sổ gửi
            Assert.Equal(0, groups.Count);
        }

        [Fact]
        public void Undo_Plain_Command_Sends_Nothing()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(false, false); // ZOOM: bước không sửa đối tượng

            Assert.Equal(0, groups.Undo(false));
            Assert.Equal(0, groups.Undo(true));
        }

        [Fact]
        public void Several_Follow_Ups_Join_The_Same_Action()
        {
            var groups = new UndoGroups();
            groups.Step(false, true); // vẽ tường
            groups.Step(true, false); // cập nhật bảng (không đổi gì)
            groups.Step(true, true);  // cập nhật phòng

            Assert.Equal(2, groups.Undo(true));
        }

        [Fact]
        public void Undo_Of_Unchanged_Last_Step_Does_Not_Chain()
        {
            // Bước tự chạy cuối không sửa gì: U không sửa gì cũng có thể là lần cuộn chuột về đúng chỗ cũ (sổ không thấy) → không lùi thêm.
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, false);

            Assert.Equal(0, groups.Undo(false));
            Assert.Equal(0, groups.Count);
        }

        [Fact]
        public void Lost_Chained_Undo_Is_Not_Taken_For_The_Next_User_Undo()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            Assert.Equal(1, groups.Undo(true)); // gửi U nhưng U đó không chạy
            groups.Step(false, true);           // lệnh mới
            groups.Step(true, true);

            Assert.Equal(1, groups.Undo(true)); // Ctrl+Z thật vẫn được nối thêm
        }

        [Fact]
        public void Older_Actions_Chain_Too()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            groups.Step(false, true);
            groups.Step(true, true);

            Assert.Equal(1, groups.Undo(true));
            Assert.Equal(0, groups.Undo(true));
            Assert.Equal(1, groups.Undo(true)); // Ctrl+Z lần hai: thao tác trước cũng lùi trọn
            Assert.Equal(0, groups.Undo(true));
        }

        [Fact]
        public void Follow_Up_Without_Known_Action_Is_Its_Own_Step()
        {
            var groups = new UndoGroups();
            groups.Step(true, true);

            Assert.Equal(0, groups.Undo(true));
        }

        [Fact]
        public void Wheel_Zoom_Is_Undone_First_Then_The_Whole_Action()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            groups.View();
            groups.View(); // cuộn nhiều nấc liền nhau = một bước (AutoCAD gộp)

            Assert.Equal(0, groups.Undo(false)); // Ctrl+Z lùi lần cuộn
            Assert.Equal(1, groups.Undo(true));  // Ctrl+Z nữa: cả thao tác
        }

        [Fact]
        public void Unexpected_Undo_Forgets_Instead_Of_Undoing_Too_Much()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(false, true);
            groups.Step(true, true);

            Assert.Equal(0, groups.Undo(false)); // U lùi một bước sổ không biết (không sửa đối tượng) → không lùi thêm
            Assert.Equal(0, groups.Count);
            Assert.Equal(0, groups.Undo(true)); // từ đây như AutoCAD thường
        }

        [Fact]
        public void Redo_After_Chained_Undo_Redoes_The_Rest()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            groups.Undo(true);
            groups.Undo(true);

            Assert.Equal(1, groups.Redo(true, 1)); // Ctrl+Y (MREDO 1) làm lại lệnh người dùng → MREDO 1 thêm cho bước đồng bộ
            Assert.Equal(0, groups.Redo(true, 1)); // MREDO do sổ gửi
            Assert.Equal(1, groups.Undo(true)); // lùi lại được cả thao tác lần nữa
        }

        [Fact]
        public void Nothing_To_Redo_Forgets()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            groups.Undo(true);
            groups.Undo(true);

            Assert.Equal(0, groups.Redo(false, 1)); // AutoCAD: "Nothing to redo"
            Assert.Equal(0, groups.Count);
            Assert.Equal(0, groups.Undo(true));
        }

        [Fact]
        public void Redo_Of_Several_Steps_Forgets()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            groups.Undo(true);
            groups.Undo(true);

            Assert.Equal(0, groups.Redo(true, 2)); // MREDO 2 / All: không biết làm lại mấy bước → không gửi thêm
            Assert.Equal(0, groups.Count);
        }

        [Fact]
        public void Redo_Of_Plain_Step_Sends_Nothing()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Undo(true);

            Assert.Equal(0, groups.Redo(true, 1));
            Assert.Equal(1, groups.Count);
        }

        [Fact]
        public void New_Command_Clears_Redo()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            groups.Undo(true);
            groups.Undo(true);
            groups.Step(false, true);

            Assert.Equal(0, groups.Redo(true, 1)); // không còn gì làm lại → quên, không gửi
            Assert.Equal(0, groups.Count);
        }

        [Fact]
        public void Forget_Falls_Back_To_Plain_Undo_But_Keeps_Sent_Commands()
        {
            var groups = new UndoGroups();
            groups.Step(false, true);
            groups.Step(true, true);
            Assert.Equal(1, groups.Undo(true));
            groups.Forget();

            Assert.Equal(0, groups.Undo(true)); // U đã gửi vẫn nhận ra, không lùi thêm
            Assert.Equal(0, groups.Undo(true)); // ngoài sổ → như AutoCAD thường
        }

        [Fact]
        public void Undo_Beyond_Memory_Is_Plain()
        {
            var groups = new UndoGroups();
            for (int i = 0; i < UndoGroups.Capacity + 5; i++)
            {
                groups.Step(false, true);
                groups.Step(true, true);
            }

            Assert.Equal(UndoGroups.Capacity, groups.Count);
            for (int i = 0; i < UndoGroups.Capacity; i++)
            {
                Assert.Equal(1, groups.Undo(true));
                Assert.Equal(0, groups.Undo(true));
            }

            Assert.Equal(0, groups.Undo(true));
        }
    }
}
